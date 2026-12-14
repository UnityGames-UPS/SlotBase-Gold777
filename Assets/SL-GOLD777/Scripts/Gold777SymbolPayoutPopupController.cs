using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;

/// <summary>
/// One reusable, informational payout popup. It reads backend configuration and
/// never participates in authoritative result, settlement, or balance logic.
/// </summary>
public sealed class Gold777SymbolPayoutPopupController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Gold777ReelController reelController;
    [SerializeField] private GameManager gameManager;
    [SerializeField] private GameObject popupVisualRoot;
    [SerializeField] private RectTransform popupRectTransform;
    [SerializeField] private RectTransform canvasRectTransform;
    [SerializeField] private TMP_Text multiplierText;
    [SerializeField] private TMP_Text payoutAmountText;

    [Header("Interaction Guards")]
    [Tooltip("Active modal or input-blocking roots that suppress the informational payout popup. Do not include this popup.")]
    [SerializeField] private GameObject[] blockingOverlayRoots = Array.Empty<GameObject>();

    [Header("Presentation")]
    [SerializeField, Min(0.1f)] private float visibilityDuration = 2f;
    [SerializeField, Min(0f)] private float horizontalGap = 12f;
    [SerializeField] private Vector2 popupPositionOffset;

    private readonly HashSet<int> reportedInvalidSymbolIds = new HashSet<int>();
    private Coroutine hideRoutine;
    private RectTransform selectedCell;
    private int selectedSymbolId = -1;
    private double displayedTotalBet = double.NaN;
    private readonly Vector3[] worldCorners = new Vector3[4];

    private void Awake()
    {
        if (popupRectTransform == null && popupVisualRoot != null)
            popupRectTransform = popupVisualRoot.GetComponent<RectTransform>();
        HideImmediate();
    }

    private void OnEnable()
    {
        if (reelController == null) return;
        reelController.VisibleSymbolSelected += ShowForSymbol;
        reelController.VisibleSymbolsInvalidated += HideImmediate;
        reelController.ReelsStarted += HideImmediate;
    }

    private void OnDisable()
    {
        if (reelController != null)
        {
            reelController.VisibleSymbolSelected -= ShowForSymbol;
            reelController.VisibleSymbolsInvalidated -= HideImmediate;
            reelController.ReelsStarted -= HideImmediate;
        }
        HideImmediate();
    }

    private void Update()
    {
        if (IsBlockingOverlayOpen())
        {
            if (IsVisible) HideImmediate();
            return;
        }

        if (!IsVisible || gameManager == null) return;
        double currentTotalBet = gameManager.GetTotalPay();
        if (Math.Abs(currentTotalBet - displayedTotalBet) > 0.0000001d)
            RefreshDisplayedAmount();
    }

    private bool IsVisible => popupVisualRoot != null && popupVisualRoot.activeSelf;

    private void ShowForSymbol(int symbolId, RectTransform cell)
    {
        if (IsBlockingOverlayOpen())
        {
            HideImmediate();
            return;
        }

        if (cell == null || !TryResolvePayoutFactor(symbolId, out decimal factor))
        {
            HideImmediate();
            return;
        }

        selectedCell = cell;
        selectedSymbolId = symbolId;
        SetText(factor);
        PositionNear(cell);
        if (popupVisualRoot != null) popupVisualRoot.SetActive(true);
        RestartHideTimer();
    }

    private bool IsBlockingOverlayOpen()
    {
        if (blockingOverlayRoots == null) return false;

        for (int index = 0; index < blockingOverlayRoots.Length; index++)
        {
            GameObject overlayRoot = blockingOverlayRoots[index];
            if (overlayRoot != null && overlayRoot.activeInHierarchy)
                return true;
        }

        return false;
    }

    private void RefreshDisplayedAmount()
    {
        if (!TryResolvePayoutFactor(selectedSymbolId, out decimal factor))
        {
            HideImmediate();
            return;
        }
        SetText(factor);
    }

    private void SetText(decimal factor)
    {
        if (gameManager == null) return;
        decimal totalBet = (decimal)gameManager.GetTotalPay();
        decimal payout = (totalBet / 3m) * factor;
        if (multiplierText != null) multiplierText.text = "X3";
        if (payoutAmountText != null) payoutAmountText.text = payout.ToString("0.00", CultureInfo.InvariantCulture);
        displayedTotalBet = (double)totalBet;
    }

    private bool TryResolvePayoutFactor(int symbolId, out decimal factor)
    {
        factor = 0m;
        if (symbolId <= 0 || !TryGetExpectedFactor(symbolId, out decimal expected) ||
            gameManager == null || gameManager.gameConfig?.symbols == null)
            return false;

        SymbolInfo symbol = gameManager.gameConfig.symbols.Find(item => item != null && item.id == symbolId);
        if (symbol?.multipliers == null || symbol.multipliers.Count == 0 || symbol.multipliers[0] <= 0d)
        {
            ReportInvalidConfigurationOnce(symbolId, "missing or invalid backend payout factor");
            return false;
        }

        factor = (decimal)symbol.multipliers[0];
        if (factor != expected)
        {
            ReportInvalidConfigurationOnce(symbolId, $"backend factor {factor} conflicts with expected Gold 777 factor {expected}");
            return false;
        }
        return true;
    }

    private static bool TryGetExpectedFactor(int symbolId, out decimal factor)
    {
        switch (symbolId)
        {
            case 1: factor = 150m; return true;
            case 2: factor = 1199m; return true;
            case 3: factor = 200m; return true;
            case 4: factor = 40m; return true;
            case 5: factor = 25m; return true;
            case 6: factor = 10m; return true;
            default: factor = 0m; return false;
        }
    }

    private void ReportInvalidConfigurationOnce(int symbolId, string reason)
    {
        if (reportedInvalidSymbolIds.Add(symbolId))
            Debug.LogError($"[Gold777 SymbolPayoutPopup] Symbol ID {symbolId}: {reason}. Popup suppressed.", this);
    }

    private void PositionNear(RectTransform cell)
    {
        if (popupRectTransform == null || canvasRectTransform == null || cell == null) return;
        RectTransform positioningParent = popupRectTransform.parent as RectTransform;
        if (positioningParent == null) return;

        Canvas canvas = canvasRectTransform.GetComponentInParent<Canvas>();
        if (canvas == null || (canvas.renderMode != RenderMode.ScreenSpaceOverlay && canvas.worldCamera == null)) return;
        Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        if (!TryGetBoundsInParentSpace(cell, positioningParent, camera, out Vector2 cellMin, out Vector2 cellMax) ||
            !TryGetBoundsInParentSpace(canvasRectTransform, positioningParent, camera, out Vector2 canvasMin, out Vector2 canvasMax) ||
            !TryGetPopupExtentsInParentSpace(positioningParent, camera, out Vector2 popupMinFromPivot, out Vector2 popupMaxFromPivot))
            return;

        if (cellMax.x <= cellMin.x || cellMax.y <= cellMin.y || canvasMax.x <= canvasMin.x || canvasMax.y <= canvasMin.y ||
            popupMaxFromPivot.x <= popupMinFromPivot.x || popupMaxFromPivot.y <= popupMinFromPivot.y)
            return;

        float verticallyCenteredY = ((cellMin.y + cellMax.y) * 0.5f) - ((popupMinFromPivot.y + popupMaxFromPivot.y) * 0.5f);
        float rightTargetX = cellMax.x + horizontalGap - popupMinFromPivot.x;
        float leftTargetX = cellMin.x - horizontalGap - popupMaxFromPivot.x;

        Vector2 rightTarget = new Vector2(rightTargetX, verticallyCenteredY) + popupPositionOffset;
        Vector2 leftTarget = new Vector2(leftTargetX, verticallyCenteredY) + popupPositionOffset;
        bool fitsRight = FitsWithinCanvas(rightTarget, popupMinFromPivot, popupMaxFromPivot, canvasMin, canvasMax);
        bool fitsLeft = FitsWithinCanvas(leftTarget, popupMinFromPivot, popupMaxFromPivot, canvasMin, canvasMax);

        Vector2 target;
        if (fitsRight)
        {
            target = rightTarget;
        }
        else if (fitsLeft)
        {
            target = leftTarget;
        }
        else
        {
            float rightSpace = canvasMax.x - cellMax.x - horizontalGap;
            float leftSpace = cellMin.x - canvasMin.x - horizontalGap;
            target = rightSpace >= leftSpace ? rightTarget : leftTarget;
        }

        target = ClampPopupPivotToCanvas(target, popupMinFromPivot, popupMaxFromPivot, canvasMin, canvasMax);
        Vector3 localPosition = popupRectTransform.localPosition;
        popupRectTransform.localPosition = new Vector3(target.x, target.y, localPosition.z);
    }

    private bool TryGetBoundsInParentSpace(RectTransform rectTransform, RectTransform positioningParent, Camera camera, out Vector2 minimum, out Vector2 maximum)
    {
        minimum = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        maximum = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        if (rectTransform == null || positioningParent == null) return false;

        rectTransform.GetWorldCorners(worldCorners);
        for (int index = 0; index < worldCorners.Length; index++)
        {
            Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(camera, worldCorners[index]);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(positioningParent, screenPoint, camera, out Vector2 localPoint)) return false;
            minimum = Vector2.Min(minimum, localPoint);
            maximum = Vector2.Max(maximum, localPoint);
        }

        return true;
    }

    private bool TryGetPopupExtentsInParentSpace(RectTransform positioningParent, Camera camera, out Vector2 minimum, out Vector2 maximum)
    {
        minimum = default;
        maximum = default;
        if (!TryGetBoundsInParentSpace(popupRectTransform, positioningParent, camera, out Vector2 popupMinimum, out Vector2 popupMaximum)) return false;

        Vector2 pivotScreenPoint = RectTransformUtility.WorldToScreenPoint(camera, popupRectTransform.position);
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(positioningParent, pivotScreenPoint, camera, out Vector2 pivotLocalPoint)) return false;

        minimum = popupMinimum - pivotLocalPoint;
        maximum = popupMaximum - pivotLocalPoint;
        return true;
    }

    private static bool FitsWithinCanvas(Vector2 pivotPosition, Vector2 popupMinimum, Vector2 popupMaximum, Vector2 canvasMinimum, Vector2 canvasMaximum)
    {
        return pivotPosition.x + popupMinimum.x >= canvasMinimum.x && pivotPosition.x + popupMaximum.x <= canvasMaximum.x &&
               pivotPosition.y + popupMinimum.y >= canvasMinimum.y && pivotPosition.y + popupMaximum.y <= canvasMaximum.y;
    }

    private static Vector2 ClampPopupPivotToCanvas(Vector2 target, Vector2 popupMinimum, Vector2 popupMaximum, Vector2 canvasMinimum, Vector2 canvasMaximum)
    {
        float minX = canvasMinimum.x - popupMinimum.x;
        float maxX = canvasMaximum.x - popupMaximum.x;
        float minY = canvasMinimum.y - popupMinimum.y;
        float maxY = canvasMaximum.y - popupMaximum.y;

        target.x = minX <= maxX ? Mathf.Clamp(target.x, minX, maxX) : (minX + maxX) * 0.5f;
        target.y = minY <= maxY ? Mathf.Clamp(target.y, minY, maxY) : (minY + maxY) * 0.5f;
        return target;
    }

    private void RestartHideTimer()
    {
        if (hideRoutine != null) StopCoroutine(hideRoutine);
        hideRoutine = StartCoroutine(HideAfterDelay());
    }

    private IEnumerator HideAfterDelay()
    {
        yield return new WaitForSeconds(visibilityDuration);
        hideRoutine = null;
        HideImmediate();
    }

    private void HideImmediate()
    {
        if (hideRoutine != null)
        {
            StopCoroutine(hideRoutine);
            hideRoutine = null;
        }
        selectedCell = null;
        selectedSymbolId = -1;
        displayedTotalBet = double.NaN;
        if (popupVisualRoot != null) popupVisualRoot.SetActive(false);
    }
}
