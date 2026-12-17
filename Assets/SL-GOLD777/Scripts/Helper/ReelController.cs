using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Gold 777 reel presentation for the existing masked UI strips.
/// It intentionally has no dependency on balance or payout calculation.
/// Final results use the column-major convention produced by the existing backend converter:
/// resultMatrix[reelIndex][rowIndex], with rows ordered top-to-bottom.
/// </summary>
public class ReelController : MonoBehaviour
{
    private const int BlankSymbolId = 0;
    private const int Gold777PaylineCount = 3;
    private const float PaylineAmountBlinkFadeDuration = 0.35f;
    private const float PaylineAmountBlinkDurationMultiplier = 1.5f;

    [Serializable]
    private class ReelBinding
    {
        [Tooltip("The ReelStrip RectTransform containing the seven existing symbol objects.")]
        public RectTransform reelStrip;

        [Tooltip("The RectMask2D RectTransform that defines this reel's three visible rows.")]
        public RectTransform viewport;

        [NonSerialized] public readonly List<RuntimeCell> cells = new List<RuntimeCell>();
        [NonSerialized] public readonly Dictionary<int, GameObject> templatesById = new Dictionary<int, GameObject>();
        [NonSerialized] public VerticalLayoutGroup layoutGroup;
        [NonSerialized] public float cellHeight;
        [NonSerialized] public bool spinning;
        [NonSerialized] public Sequence stopSequence;
    }

    private class RuntimeCell
    {
        public RectTransform rectTransform;
        public RectMask2D rectMask;
        public Mask stencilMask;
        public Image clippingGraphic;
        public Color originalClippingGraphicColor;
        public readonly Dictionary<int, GameObject> visualsById = new Dictionary<int, GameObject>();
        public readonly Dictionary<int, Vector3> originalVisualScalesById = new Dictionary<int, Vector3>();
        public int symbolId;
    }

    private class WinningRowPresentation
    {
        public int rowIndex;
        public readonly List<WinLine> winningLines = new List<WinLine>();
    }

    private class GlowTarget
    {
        public Image sourceImage;
        public Outline outline;
        public Color originalColor;
        public Vector2 originalDistance;
        public bool originalEnabled;
        public bool originalUseGraphicAlpha;
        public bool originalUseSpriteMesh;
        public bool createdByController;
        public bool usesSevenAlphaHalo;
        public Image sevenInnerHalo;
        public Image sevenOuterHalo;
        public Material sevenInnerMaterial;
        public Material sevenOuterMaterial;
        public float currentAlpha;

        public bool isSeven;
    }

    private class CompositeScaleTarget
    {
        public Transform root;
        public Vector3 originalScale;
        public bool skipScale;  
        public Image sevenSource;
        public readonly List<GlowTarget> sevenGlowTargets = new List<GlowTarget>();
    }

    [Serializable]
    private class WinningSymbolAnimationDefinition
    {
        [Tooltip("Official Gold 777 backend symbol ID.")]
        public int symbolId;
        public string symbolName;
        public Sprite[] frames;
        [Min(1f)] public float framesPerSecond = 30f;
    }

    [Header("Gold 777 Reel References")]
    [SerializeField] private ReelBinding[] reels = new ReelBinding[Gold777PaylineCount];

    [Header("Animation Settings")]
    [SerializeField, Min(1f)] private float spinSpeed = 1200f;
    [SerializeField, Min(0f)] private float initialSpinDuration = 2f;
    [SerializeField, Min(0f)] private float reelStopInterval = 1f;
    [SerializeField, Min(0.01f)] private float decelerationDuration = 0.25f;
    [Header("Turbo Spin Settings")]
    [SerializeField, Min(1f)] private float turboSpinSpeedMultiplier = 1.75f;
    [SerializeField, Min(1f)] private float quickSpinSpeedMultiplier = 2.5f;
    [SerializeField, Min(0.01f)] private float turboDecelerationDuration = 0.18f;
    [SerializeField, Min(0f)] private float turboReelStopInterval = 0.25f;
    [SerializeField, Min(0.01f)] private float quickSpinDecelerationDuration = 0.12f;
    [SerializeField, Min(5)] private int pooledCellsPerReel = 9;
    [SerializeField, Tooltip("Zero derives the cell height from one third of the assigned viewport height.")]
    private float symbolCellHeight = 0f;

    [Header("Winning Symbol Frame Animations")]
    [SerializeField, Tooltip("Assign frames in numeric order. Empty frame arrays preserve the current static symbol presentation.")]
    private WinningSymbolAnimationDefinition[] winningSymbolAnimations =
    {
        new WinningSymbolAnimationDefinition { symbolId = 1, symbolName = "Pink Seven" },
        new WinningSymbolAnimationDefinition { symbolId = 2, symbolName = "Green Seven" },
        new WinningSymbolAnimationDefinition { symbolId = 3, symbolName = "Blue Seven" },
        new WinningSymbolAnimationDefinition { symbolId = 6, symbolName = "Single BAR" },
        new WinningSymbolAnimationDefinition { symbolId = 5, symbolName = "Double BAR" },
        new WinningSymbolAnimationDefinition { symbolId = 4, symbolName = "Triple BAR" }
    };

    [Header("Winning Presentation")]
    [SerializeField, Tooltip("Existing horizontal strike-line Image. Keep it behind the reel artwork in the Canvas hierarchy.")]
    private Image winningStrikeLine;
    [SerializeField, Tooltip("Assign SlotHolder (or another layer above reel backgrounds and below reel symbols). The strike line is made its first child at runtime.")]
    private RectTransform strikeLineLayerParent;
    [SerializeField, Tooltip("Top, middle, and bottom payline bet amount texts, in that order.")]
    private TMP_Text[] paylineBetAmountTexts = new TMP_Text[Gold777PaylineCount];
    [SerializeField, Tooltip("Optional sprite-based replacements for the top, middle, and bottom payline amount texts, in that order.")]
    private PayBoxDigitDisplay[] paylineBetAmountDisplays = new PayBoxDigitDisplay[Gold777PaylineCount];
    [SerializeField, Min(1f)] private float winningScale = 1.15f;
    [SerializeField, Min(0.05f)] private float winningPulseDuration = 0.5f;
    [SerializeField, Min(0f), Tooltip("Static simultaneous display time used when two or more distinct horizontal paylines win.")]
    private float initialSimultaneousWinLinesDuration = 2f;
    [SerializeField, Min(0f), Tooltip("Static interval between complete cycles when exactly one horizontal winning row is active.")]
    private float singleWinningRowCyclePause = 0.5f;
    [SerializeField, Range(0f, 1f)] private float glowIntensity = 0.85f;
    [SerializeField] private Color glowColor = new Color(1f, 0.8431373f, 0f, 1f);
    [SerializeField, Range(0.25f, 6f), Tooltip("UI-outline distance in local canvas units.")]
private float glowOutlineDistance = 1.25f;

    [SerializeField, Range(0.25f, 12f), Tooltip("Outline thickness for the Seven symbols only.")]
private float sevenGlowOutlineDistance = 4f;

    [SerializeField, Range(1.02f, 1.3f), Tooltip("How much larger the gold glow copy is than the Seven. Only the rim peeking out is visible.")]
private float sevenGlowScale = 1.12f;

    [SerializeField, Range(1.001f, 1.1f), Tooltip("Seven-only inner alpha-silhouette halo scale.")]
    private float sevenInnerHaloScale = 1.03f;
    [SerializeField, Range(1.001f, 1.15f), Tooltip("Seven-only outer alpha-silhouette halo scale.")]
    private float sevenOuterHaloScale = 1.07f;
    [SerializeField, Tooltip("Temporary Editor diagnostics for source Image, Outline state, scale and alpha.")]
    private bool logGlowDiagnostics = true;
    [SerializeField, Range(0f, 1f)] private float paylineTextDimAlpha = 0.3f;
    [SerializeField, Min(1f)] private float barLetterScale = 1.2f;

        [SerializeField, Min(1), Tooltip("Pulses played when only ONE payline wins.")]
        private int singleLinePulseCount = 2;
        [SerializeField, Min(0f), Tooltip("Delay between B, A and R starting, in seconds. 0.04-0.08 looks synchronized.")]
        private float letterStaggerDelay = 0.05f;
        [SerializeField, Min(0f), Tooltip("Extra horizontal room (canvas units) so glow isn't clipped by the reel viewport.")]
        private float winningViewportHorizontalPadding = 20f;

        private readonly Dictionary<RectMask2D, Vector4> originalViewportPadding = new Dictionary<RectMask2D, Vector4>();
    
    
    private readonly Dictionary<string, int> symbolIdsByObjectName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
    {
        { "empty", 0 },
        { "pink_seven", 1 },
        { "green_seven", 2 },
        { "blue_seven", 3 },
        { "triple_bar", 4 },
        { "double_bar", 5 },
        { "Single_bar", 6 }
    };

    private readonly List<Tween> activeTweens = new List<Tween>();
    private readonly List<GlowTarget> glowTargets = new List<GlowTarget>();
    private readonly Dictionary<TMP_Text, Color> originalPaylineTextColors = new Dictionary<TMP_Text, Color>();
    private readonly Dictionary<Transform, Vector3> originalLetterScales = new Dictionary<Transform, Vector3>();
    private readonly Dictionary<Image, Image> sevenGlowImages = new Dictionary<Image, Image>();
    private readonly Dictionary<Behaviour, bool> originalWinningMaskStates = new Dictionary<Behaviour, bool>();
    private readonly HashSet<RuntimeCell> winningCellsWithDisabledMasks = new HashSet<RuntimeCell>();
    private readonly Dictionary<int, Image> strikeLinesByRow = new Dictionary<int, Image>();
    private readonly HashSet<Image> runtimeStrikeLineClones = new HashSet<Image>();
    private readonly Dictionary<GameObject, WinningSymbolSpriteAnimator> winningSymbolAnimators = new Dictionary<GameObject, WinningSymbolSpriteAnimator>();
    private readonly HashSet<WinningSymbolSpriteAnimator> activeWinningSymbolAnimators = new HashSet<WinningSymbolSpriteAnimator>();
    private readonly List<RaycastResult> pointerRaycastResults = new List<RaycastResult>();
    private readonly List<PayBoxDigitDisplay> blinkingPaylineAmountDisplays = new List<PayBoxDigitDisplay>();
    private Coroutine stopRoutine;
    private Coroutine winningAnimationRoutine;
    private Sequence winningLineSequence;
    private Sequence paylineAmountBlinkSequence;
    private float paylineAmountBlinkAlpha = 1f;
    private int winningPresentationGeneration;
    private bool initialized;
    private SpinSpeed activeSpinSpeed = SpinSpeed.Normal;
    private bool firstWinningLinePresentationRaised;
    private bool portraitStencilClipping;

    /// <summary>
    /// Raised once per winning presentation when the first valid horizontal
    /// payline is visibly activated. It is intentionally presentation-only.
    /// </summary>
    public event Action FirstWinningLinePresented;
    /// <summary>Raised for one primary click/tap on a fully visible, stopped pooled cell.</summary>
    public event Action<int, RectTransform> VisibleSymbolSelected;
    /// <summary>Raised before a pooled cell changes its represented symbol.</summary>
    public event Action VisibleSymbolsInvalidated;
    /// <summary>Raised when accepted reel motion begins.</summary>
    public event Action ReelsStarted;

    /// <summary>The configured minimum time all reels should spin before a normal landing sequence begins.</summary>
    public float MinimumSpinDuration => initialSpinDuration;

    /// <summary>
    /// Normal spins retain the configured reel minimum. Turbo and QuickSpin
    /// are governed by GameManager's mode-specific spin targets instead.
    /// </summary>
    internal float GetMinimumSpinDuration(SpinSpeed spinSpeed)
    {
        return spinSpeed == SpinSpeed.Normal ? initialSpinDuration : 0f;
    }

    private void OnEnable()
    {
        OrientationChange.OnOrientationChanged += HandleOrientationChanged;
        SetPortraitStencilClipping(Screen.height > Screen.width);
    }

    private void HandleOrientationChanged(OrientationChange.OrientationMode _, int width, int height)
    {
        SetPortraitStencilClipping(height > width);
    }

    private void SetPortraitStencilClipping(bool portrait)
    {
        portraitStencilClipping = portrait;
        RestoreViewportMaskPadding();

        if (reels == null) return;

        for (int reelIndex = 0; reelIndex < reels.Length; reelIndex++)
        {
            ReelBinding reel = reels[reelIndex];
            if (reel?.viewport == null) continue;

            RectMask2D rectMask = reel.viewport.GetComponent<RectMask2D>();
            Mask stencilMask = reel.viewport.GetComponent<Mask>();
            Image stencilGraphic = reel.viewport.GetComponent<Image>();

            // Never enable both clipping systems on a viewport. The stencil Graphic
            // is opaque only while the Mask owns it, and Mask hides its color output.
            if (portrait)
            {
                if (rectMask != null) rectMask.enabled = false;
                if (stencilGraphic != null) stencilGraphic.enabled = true;
                if (stencilMask != null) stencilMask.enabled = true;
            }
            else
            {
                if (stencilMask != null) stencilMask.enabled = false;
                if (stencilGraphic != null) stencilGraphic.enabled = false;
                if (rectMask != null) rectMask.enabled = true;
            }

            for (int cellIndex = 0; cellIndex < reel.cells.Count; cellIndex++)
                ConfigureRuntimeCellClipping(reel.cells[cellIndex], portrait);
        }
    }

    private void ConfigureRuntimeCellClipping(RuntimeCell cell, bool portrait)
    {
        if (cell == null) return;

        bool keepDisabledForWinningPresentation = winningCellsWithDisabledMasks.Contains(cell);
        if (portrait)
        {
            if (cell.rectMask != null) cell.rectMask.enabled = false;
            if (cell.clippingGraphic != null)
            {
                cell.clippingGraphic.color = keepDisabledForWinningPresentation
                    ? cell.originalClippingGraphicColor
                    : Color.white;
            }
            if (cell.stencilMask != null) cell.stencilMask.enabled = !keepDisabledForWinningPresentation;
        }
        else
        {
            if (cell.stencilMask != null) cell.stencilMask.enabled = false;
            if (cell.clippingGraphic != null) cell.clippingGraphic.color = cell.originalClippingGraphicColor;
            if (cell.rectMask != null) cell.rectMask.enabled = !keepDisabledForWinningPresentation;
        }
    }

    private void Update()
    {
        if (!initialized) return;

        HandleVisibleSymbolSelectionInput();

        float distance = GetSpinMovementSpeed(activeSpinSpeed) * Time.deltaTime;
        for (int reelIndex = 0; reelIndex < reels.Length; reelIndex++)
        {
            ReelBinding reel = reels[reelIndex];
            if (reel == null || !reel.spinning) continue;

            MoveAndRecycle(reel, distance);
        }
    }

    /// <summary>Initializes the reusable visual cells without starting a spin.</summary>
    internal bool InitializeReels()
    {
        return EnsureInitialized();
    }

    /// <summary>Starts all three reels simultaneously.</summary>
    internal bool StartReels(SpinSpeed spinSpeedMode)
    {
        if (!EnsureInitialized() || stopRoutine != null || AnyReelSpinning() || activeTweens.Count > 0) return false;

        StopWinningAnimations();
        ReelsStarted?.Invoke();
        activeSpinSpeed = spinSpeedMode;

        for (int reelIndex = 0; reelIndex < reels.Length; reelIndex++)
        {
            ReelBinding reel = reels[reelIndex];
            if (reel == null) continue;
            reel.spinning = true;
        }

        return true;
    }

    /// <summary>Plays backend-confirmed horizontal win lines without moving reel cells.</summary>
    internal void PlayWinningAnimations(List<WinLine> winningLines)
    {
        StopWinningAnimations();
        firstWinningLinePresentationRaised = false;
        if (winningLines == null || winningLines.Count == 0)
        {
            Debug.Log("[Gold777 WinAnimation] Skipped: backend result contains no winning paylines.", this);
            return;
        }

        var horizontalWins = new List<WinLine>();
        for (int index = 0; index < winningLines.Count; index++)
        {
            if (TryGetWinningRow(winningLines[index], out int rowIndex))
            {
                horizontalWins.Add(winningLines[index]);
                ValidateWinningRowPresentation(rowIndex);
            }
            else
            {
                Debug.LogWarning($"[Gold777 WinAnimation] Skipped win line {winningLines[index].lineId}: it is not a supported horizontal Gold 777 payline.", this);
            }
        }

        if (horizontalWins.Count > 0)
        {
            Debug.Log($"[Gold777 WinAnimation] Triggered after reel stop: paylines={horizontalWins.Count}, strikeLineAssigned={winningStrikeLine != null}.", this);
            winningAnimationRoutine = StartCoroutine(PlayWinningLinesLoop(horizontalWins));
        }
        else
        {
            Debug.LogWarning("[Gold777 WinAnimation] Skipped: no backend winning paylines mapped to Gold 777's three horizontal rows.", this);
        }
    }

    /// <summary>
    /// Plays one complete backend-confirmed win presentation pass for Auto Spin.
    /// The callback is invoked only when the active pass reaches its natural end.
    /// </summary>
    internal void PlayWinningAnimationsOnce(List<WinLine> winningLines, Action onCompleted)
    {
        StopWinningAnimations();
        firstWinningLinePresentationRaised = false;
        int presentationGeneration = winningPresentationGeneration;

        if (winningLines == null || winningLines.Count == 0)
        {
            onCompleted?.Invoke();
            return;
        }

        var horizontalWins = new List<WinLine>();
        for (int index = 0; index < winningLines.Count; index++)
        {
            if (TryGetWinningRow(winningLines[index], out int rowIndex))
            {
                horizontalWins.Add(winningLines[index]);
                ValidateWinningRowPresentation(rowIndex);
            }
        }

        if (horizontalWins.Count == 0)
        {
            onCompleted?.Invoke();
            return;
        }

        winningAnimationRoutine = StartCoroutine(
            PlayWinningLinesOnce(horizontalWins, presentationGeneration, onCompleted));
    }

    /// <summary>Immediately restores presentation state before the next spin or an aborted round.</summary>
    private void StopWinningAnimations()
    {
        winningPresentationGeneration++;
        if (winningAnimationRoutine != null)
        {
            StopCoroutine(winningAnimationRoutine);
            winningAnimationRoutine = null;
        }

        winningLineSequence?.Kill();
        winningLineSequence = null;
        StopPaylineAmountBlink();

        RestoreAllRuntimeVisualScales();
        RestoreLetterScales();
        RestoreWinningCellMasks();
        RestoreGlowTargets();
        RestorePaylineTextOpacity();
        RestorePaylineAmountSprites();
        StopWinningSymbolFrameAnimations();
        HideAllStrikeLines();
    }
    private IEnumerator PlayWinningLinesLoop(List<WinLine> winningLines)
{
    List<WinningRowPresentation> rowPresentations = BuildWinningRowPresentations(winningLines);
    if (rowPresentations.Count == 0)
        yield break;

    int pulseCount = rowPresentations.Count == 1 ? singleLinePulseCount : 1;
    float rowPresentationDuration = GetSharedWinningRowPresentationDuration(rowPresentations, pulseCount);
    StartPaylineAmountBlink(rowPresentations);

    if (rowPresentations.Count > 1)
    {
        // The initial display is deliberately static. Symbol frame playback and
        // row DOTween effects begin only once alternating presentation starts.
        for (int index = 0; index < rowPresentations.Count; index++)
            ShowStrikeLineStatic(rowPresentations[index].rowIndex);

        RaiseFirstWinningLinePresented();

        if (initialSimultaneousWinLinesDuration > 0f)
            yield return new WaitForSeconds(initialSimultaneousWinLinesDuration);
    }

    while (true)
    {
        for (int index = 0; index < rowPresentations.Count; index++)
        {
            yield return PlayWinningLine(rowPresentations[index], pulseCount, rowPresentationDuration);

            // Only a single repeating row receives a deliberate static interval.
            // Multi-row presentation advances immediately after the active row ends.
            if (rowPresentations.Count == 1 && singleWinningRowCyclePause > 0f)
                yield return new WaitForSeconds(singleWinningRowCyclePause);
        }
    }
}

    private IEnumerator PlayWinningLinesOnce(List<WinLine> winningLines, int presentationGeneration, Action onCompleted)
    {
        List<WinningRowPresentation> rowPresentations = BuildWinningRowPresentations(winningLines);
        if (rowPresentations.Count == 0 || presentationGeneration != winningPresentationGeneration)
            yield break;

        int pulseCount = rowPresentations.Count == 1 ? singleLinePulseCount : 1;
        float rowPresentationDuration = GetSharedWinningRowPresentationDuration(rowPresentations, pulseCount);
    StartPaylineAmountBlink(rowPresentations);

        if (rowPresentations.Count > 1)
        {
            for (int index = 0; index < rowPresentations.Count; index++)
                ShowStrikeLineStatic(rowPresentations[index].rowIndex);

            RaiseFirstWinningLinePresented();

            if (initialSimultaneousWinLinesDuration > 0f)
                yield return new WaitForSeconds(initialSimultaneousWinLinesDuration);
        }

        for (int index = 0; index < rowPresentations.Count; index++)
        {
            if (presentationGeneration != winningPresentationGeneration)
                yield break;

            yield return PlayWinningLine(rowPresentations[index], pulseCount, rowPresentationDuration);
        }

        if (presentationGeneration != winningPresentationGeneration)
            yield break;

        CompletePaylineAmountBlink();
        winningAnimationRoutine = null;
        onCompleted?.Invoke();
    }
    
private void ExpandViewportMasks()
{
    if (portraitStencilClipping) return;

    for (int i = 0; i < reels.Length; i++)
    {
        if (reels[i]?.viewport == null) continue;
        RectMask2D mask = reels[i].viewport.GetComponent<RectMask2D>();
        if (mask == null) continue;
        if (!originalViewportPadding.ContainsKey(mask)) originalViewportPadding.Add(mask, mask.padding);
        // Negative padding grows the clip rect. Horizontal only, so pooled cells above/below stay hidden.
        mask.padding = new Vector4(-winningViewportHorizontalPadding, 0f, -winningViewportHorizontalPadding, 0f);
    }
}
private IEnumerator PlayWinningLine(WinningRowPresentation rowPresentation, int pulseCount, float presentationDuration)
{
    float presentationStartTime = Time.time;
    int rowIndex = rowPresentation.rowIndex;
    ShowStrikeLine(rowIndex);
    RaiseFirstWinningLinePresented();
    TMP_Text paylineText = GetPaylineText(rowIndex);
    var winningCells = new List<RuntimeCell>();
    for (int reelIndex = 0; reelIndex < reels.Length; reelIndex++)
    {
        RuntimeCell cell = GetVisibleCell(reels[reelIndex], rowIndex);
        if (cell != null) winningCells.Add(cell);
    }

    PrepareWinningCellMasks(winningCells);
    ExpandViewportMasks();
    List<WinningSymbolSpriteAnimator> symbolFrameAnimations =
        StartWinningSymbolFrameAnimations(rowPresentation.winningLines, rowIndex);

    float halfDuration = winningPulseDuration * 0.5f;
    for (int pulse = 0; pulse < pulseCount; pulse++)
    {
        winningLineSequence = DOTween.Sequence();
        if (!InsertWinningCompositePulse(winningLineSequence, winningCells, halfDuration))
            winningLineSequence.AppendInterval(winningPulseDuration);

        InsertPaylineTextPulse(winningLineSequence, paylineText, halfDuration);
        InsertBarLetterPulses(winningLineSequence, winningCells);

        yield return winningLineSequence.WaitForCompletion();
        winningLineSequence = null;

        RestoreCells(winningCells);
        RestoreGlowTargets();
    }

    while (AreAnySymbolFrameAnimationsPlaying(symbolFrameAnimations))
        yield return null;

    float remainingPresentationTime = presentationDuration - (Time.time - presentationStartTime);
    if (remainingPresentationTime > 0f)
        yield return new WaitForSeconds(remainingPresentationTime);

    RestoreWinningCellMasks();
    RestorePaylineTextOpacity(paylineText);
}

    private List<WinningRowPresentation> BuildWinningRowPresentations(List<WinLine> winningLines)
    {
        var presentations = new List<WinningRowPresentation>();
        var rows = new Dictionary<int, WinningRowPresentation>();
        if (winningLines == null) return presentations;

        for (int index = 0; index < winningLines.Count; index++)
        {
            WinLine winningLine = winningLines[index];
            if (!TryGetWinningRow(winningLine, out int rowIndex)) continue;

            if (!rows.TryGetValue(rowIndex, out WinningRowPresentation presentation))
            {
                presentation = new WinningRowPresentation { rowIndex = rowIndex };
                rows.Add(rowIndex, presentation);
                presentations.Add(presentation);
            }

            presentation.winningLines.Add(winningLine);
        }

        return presentations;
    }

    private void RaiseFirstWinningLinePresented()
    {
        if (firstWinningLinePresentationRaised) return;

        firstWinningLinePresentationRaised = true;
        FirstWinningLinePresented?.Invoke();
    }

    private static bool IsFrameName(string lowerName)
{
    return lowerName.Contains("background") || lowerName.Contains("base")
        || lowerName.Contains("border") || lowerName.Contains("frame");
}

private List<Image> GetBarFrameImages(GameObject visual)
{
    var images = new List<Image>();
    Image root = visual.GetComponent<Image>();
    if (root != null) images.Add(root);

    foreach (Image image in visual.GetComponentsInChildren<Image>(true))
    {
        if (image.gameObject == visual) continue;
        string n = image.gameObject.name.ToLowerInvariant();
        if (n.Contains("__gold777")) continue;
        if (IsFrameName(n)) images.Add(image);
    }
    return images;
}

private bool InsertWinningCompositePulse(Sequence sequence, List<RuntimeCell> winningCells, float halfDuration)
{
    var compositeRoots = new List<CompositeScaleTarget>();
    for (int index = 0; index < winningCells.Count; index++)
    {
        RuntimeCell cell = winningCells[index];
        if (HasAssignedWinningSymbolAnimation(cell.symbolId)) continue;
        if (!TryGetActiveVisual(cell, out GameObject visual, out Vector3 originalScale)) continue;
        var compositeTarget = new CompositeScaleTarget
        {
            root = visual.transform,
            originalScale = originalScale,
        };

        // NEW: triple bar (backend ID 4) keeps its frame still; only its letters pulse.

        if (cell.symbolId >= 4)
{
    Debug.Log($"[Gold777 Bar] id={cell.symbolId} object={visual.name} skipScale={compositeTarget.skipScale} frames={GetBarFrameImages(visual).Count} letters={GetGlowImages(visual, cell.symbolId).Count}", this);
    for (Transform p = visual.transform.parent; p != null; p = p.parent)
    {
        if (p.GetComponent<RectMask2D>() != null || p.GetComponent<Mask>() != null)
            Debug.Log($"[Gold777 Bar] masked by ancestor: {p.name}", p);
    }
}

        if (cell.symbolId >= 1 && cell.symbolId <= 3)
        {
            // The seven gets one flat gold copy behind it. No Outline is used on sevens.
            List<Image> glowImages = GetGlowImages(visual, cell.symbolId);
            if (glowImages.Count > 0 && GetOrCreateSevenGlowImage(glowImages[0]) != null)
            {
                compositeTarget.sevenSource = glowImages[0];
            }
        }
        else if (cell.symbolId >= 4 && cell.symbolId <= 6)
        {
            // Every bar block's boundary glows on the same tween as the root scale.
            // BAR letters are handled separately in InsertBarLetterPulses (B -> A -> R).
            List<Image> frames = GetBarFrameImages(visual);
            for (int imageIndex = 0; imageIndex < frames.Count; imageIndex++)
            {
                GlowTarget target = GetOrCreateGlowTarget(frames[imageIndex]);
                if (target != null) compositeTarget.sevenGlowTargets.Add(target);
            }
        }
        compositeRoots.Add(compositeTarget);
    }

    if (compositeRoots.Count == 0) return false;

    // Target every visible artwork root directly. This keeps the Seven and every BAR
    // composite on the same timeline without relying on the glow update callback to
    // apply their transform scale.
    for (int index = 0; index < compositeRoots.Count; index++)
    {
        CompositeScaleTarget target = compositeRoots[index];
        if (target.root == null) continue;

        sequence.Insert(0f, target.root.DOScale(target.originalScale * winningScale, halfDuration).SetEase(Ease.OutQuad));
        sequence.Insert(halfDuration, target.root.DOScale(target.originalScale, halfDuration).SetEase(Ease.InQuad));
    }

    // Preserve the existing glow alpha lifecycle on the same normalized grow/shrink
    // progress, but do not let it own the artwork transforms.
    sequence.Insert(0f, DOTween.To(
        () => 0f,
        progress => ApplyCompositeGlowProgress(compositeRoots, progress),
        1f,
        halfDuration).SetEase(Ease.OutQuad));
    sequence.InsertCallback(0f, () => LogSevenGlowDiagnostics("start", compositeRoots));
    sequence.InsertCallback(halfDuration, () => LogSevenGlowDiagnostics("peak", compositeRoots));
    sequence.Insert(halfDuration, DOTween.To(
        () => 1f,
        progress => ApplyCompositeGlowProgress(compositeRoots, progress),
        0f,
        halfDuration).SetEase(Ease.InQuad));
    sequence.InsertCallback(winningPulseDuration, () => LogSevenGlowDiagnostics("end", compositeRoots));
    return true;
}

    private void ApplyCompositeGlowProgress(List<CompositeScaleTarget> compositeRoots, float progress)
{
    float clampedProgress = Mathf.Clamp01(progress);
    for (int index = 0; index < compositeRoots.Count; index++)
    {
        CompositeScaleTarget compositeTarget = compositeRoots[index];
        // NEW: drive the single gold glow copy behind a seven.
        if (compositeTarget.sevenSource != null
            && sevenGlowImages.TryGetValue(compositeTarget.sevenSource, out Image sevenGlow)
            && sevenGlow != null)
        {
            sevenGlow.rectTransform.localScale = compositeTarget.sevenSource.rectTransform.localScale * sevenGlowScale;
            sevenGlow.color = new Color(glowColor.r, glowColor.g, glowColor.b, Mathf.Clamp01(clampedProgress * 4f));
        }

        // Bar frames keep their Outline glow, driven by the same progress.
        for (int glowIndex = 0; glowIndex < compositeTarget.sevenGlowTargets.Count; glowIndex++)
        {
            ApplyConfiguredGlow(compositeTarget.sevenGlowTargets[glowIndex], clampedProgress * glowIntensity);
        }
    }
}

    private void LogSevenGlowDiagnostics(string phase, List<CompositeScaleTarget> compositeRoots)
    {
#if UNITY_EDITOR
        for (int targetIndex = 0; targetIndex < compositeRoots.Count; targetIndex++)
        {
            List<GlowTarget> glows = compositeRoots[targetIndex].sevenGlowTargets;
            for (int glowIndex = 0; glowIndex < glows.Count; glowIndex++) LogGlowDiagnostic("seven-" + phase, glows[glowIndex]);
        }
#endif
    }

    private List<Image> GetGlowImages(GameObject visual, int symbolId)
    {
        var images = new List<Image>();
        if (symbolId >= 1 && symbolId <= 3)
        {
            Image rootImage = visual.GetComponent<Image>();
            if (rootImage != null) images.Add(rootImage);
            return images;
        }

        Image[] childImages = visual.GetComponentsInChildren<Image>(true);
        for (int index = 0; index < childImages.Length; index++)
        {
            Image image = childImages[index];
            if (image.gameObject == visual) continue;

            string name = image.gameObject.name.ToLowerInvariant();
            // Runtime-only halo copies are siblings of the source letters. Never treat
            // them as source artwork on a later winning-animation cycle.
            if (name.Contains("__gold777")) continue;
            // if (name.Contains("background") || name.Contains("base") || name.Contains("border")) continue;
            if (IsFrameName(name)) continue;
            images.Add(image);
        }
        return images;
    }


    private void PrepareWinningCellMasks(List<RuntimeCell> winningCells)
{
    for (int index = 0; index < winningCells.Count; index++)
    {
        RuntimeCell cell = winningCells[index];
        if (cell == null) continue;               // sevens AND bars now
        Behaviour mask = portraitStencilClipping ? cell.stencilMask : cell.rectMask;
        if (mask == null) continue;
        if (!originalWinningMaskStates.ContainsKey(mask)) originalWinningMaskStates.Add(mask, mask.enabled);

        // In portrait this Image is the stencil Graphic. Once its Mask is disabled
        // for a winning presentation, it would otherwise render as an opaque white
        // rectangle. Clear it before disabling the stencil; restoration below puts
        // it back to opaque only after the Mask is active again.
        if (portraitStencilClipping && cell.clippingGraphic != null)
            cell.clippingGraphic.color = cell.originalClippingGraphicColor;

        mask.enabled = false;
        winningCellsWithDisabledMasks.Add(cell);
    }
}



private void RestoreWinningCellMasks()
{
    foreach (KeyValuePair<Behaviour, bool> s in originalWinningMaskStates)
        if (s.Key != null) s.Key.enabled = s.Value;
    originalWinningMaskStates.Clear();
    winningCellsWithDisabledMasks.Clear();

    RestoreViewportMaskPadding();

    if (reels != null)
    {
        for (int reelIndex = 0; reelIndex < reels.Length; reelIndex++)
        {
            ReelBinding reel = reels[reelIndex];
            if (reel == null) continue;
            for (int cellIndex = 0; cellIndex < reel.cells.Count; cellIndex++)
                ConfigureRuntimeCellClipping(reel.cells[cellIndex], portraitStencilClipping);
        }
    }
}

private void RestoreViewportMaskPadding()
{
    foreach (KeyValuePair<RectMask2D, Vector4> p in originalViewportPadding)
        if (p.Key != null) p.Key.padding = p.Value;
    originalViewportPadding.Clear();
}
    private void InsertBarLetterPulses(Sequence sequence, List<RuntimeCell> winningCells)
{
    var letterGroups = new List<Image>[] { new List<Image>(), new List<Image>(), new List<Image>() };
    for (int cellIndex = 0; cellIndex < winningCells.Count; cellIndex++)
    {
        RuntimeCell cell = winningCells[cellIndex];
        if (cell.symbolId < 4 || cell.symbolId > 6 || HasAssignedWinningSymbolAnimation(cell.symbolId)) continue;
        if (!TryGetActiveVisual(cell, out GameObject visual, out _)) continue;

        List<Image> letters = GetGlowImages(visual, cell.symbolId);
        RectTransform cellRect = cell.rectTransform;
        letters.Sort((a, b) => cellRect.InverseTransformPoint(a.transform.position).x
            .CompareTo(cellRect.InverseTransformPoint(b.transform.position).x));

        // Single bar: B,A,R. Double: B,B,A,A,R,R. Triple: three of each.
        for (int i = 0; i < letters.Count; i++)
            letterGroups[Mathf.Min(2, i * 3 / letters.Count)].Add(letters[i]);
    }

    float letterHalf = Mathf.Max(0.02f, (winningPulseDuration - 2f * letterStaggerDelay) * 0.5f);
    for (int g = 0; g < letterGroups.Length; g++)
    {
        float startTime = g * letterStaggerDelay;
        for (int i = 0; i < letterGroups[g].Count; i++)
        {
            Image letter = letterGroups[g][i];
            Transform t = letter.transform;
            if (!originalLetterScales.ContainsKey(t)) originalLetterScales.Add(t, t.localScale);
            Vector3 original = originalLetterScales[t];
            GlowTarget glow = GetOrCreateGlowTarget(letter);

            sequence.Insert(startTime, t.DOScale(original * barLetterScale, letterHalf).SetEase(Ease.OutQuad));
            InsertGlow(sequence, glow, glowIntensity, startTime, letterHalf);          // glow peaks at max scale
            sequence.Insert(startTime + letterHalf, t.DOScale(original, letterHalf).SetEase(Ease.InQuad));
            InsertGlow(sequence, glow, 0f, startTime + letterHalf, letterHalf);
        }
    }
}

    private void InsertGlow(Sequence sequence, GlowTarget target, float targetAlpha, float startTime, float duration)
    {
        if (target == null || target.outline == null) return;

        sequence.InsertCallback(startTime, () => LogGlowDiagnostic("start", target));
        sequence.Insert(startTime, DOTween.To(
            () => GetGlowAlpha(target),
            alpha => ApplyConfiguredGlow(target, alpha),
            targetAlpha,
            duration).SetEase(Ease.InOutSine));
        sequence.InsertCallback(startTime + duration, () => LogGlowDiagnostic(targetAlpha > 0f ? "peak" : "end", target));
    }

    private GlowTarget GetOrCreateGlowTarget(Image image, bool useSevenAlphaHalo = false)
    {
        if (image == null) return null;
        for (int index = 0; index < glowTargets.Count; index++)
        {
            GlowTarget existing = glowTargets[index];
            if (existing.sourceImage == image)
            {
                image.useSpriteMesh = true;
                if (useSevenAlphaHalo && !existing.usesSevenAlphaHalo) CreateSevenAlphaHalo(existing);
                ApplyConfiguredGlow(existing, 0f);
                return existing;
            }
        }

        Outline outline = image.GetComponent<Outline>();
        var target = new GlowTarget
        {
            sourceImage = image,
            outline = outline != null ? outline : image.gameObject.AddComponent<Outline>(),
            createdByController = outline == null,
        };
        target.originalColor = target.outline.effectColor;
        target.originalDistance = target.outline.effectDistance;
        target.originalEnabled = target.outline.enabled;
        target.originalUseGraphicAlpha = target.outline.useGraphicAlpha;
        target.originalUseSpriteMesh = image.useSpriteMesh;
        target.outline.useGraphicAlpha = false;
        // Gold 777 Seven textures are imported as Tight meshes. Using that mesh makes
        // the Outline follow the actual character rather than the full reel-cell quad.
        image.useSpriteMesh = true;
        if (useSevenAlphaHalo) CreateSevenAlphaHalo(target);
        ApplyConfiguredGlow(target, 0f);
        glowTargets.Add(target);
        return target;
    }
    private Image GetOrCreateSevenGlowImage(Image source)
{
    if (source == null || source.sprite == null) return null;
    if (sevenGlowImages.TryGetValue(source, out Image existing) && existing != null) return existing;

    Shader shader = Resources.Load<Shader>("Gold777SevenFlatGlow");
    if (shader == null)
    {
        Debug.LogError("[Gold777 Glow] Seven glow shader was not found in Resources.", this);
        return null;
    }

    var go = new GameObject(source.name + "__Gold777SevenGlow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
    go.hideFlags = HideFlags.DontSave;
    go.layer = source.gameObject.layer;

    RectTransform sr = source.rectTransform;
    RectTransform hr = go.GetComponent<RectTransform>();
    hr.SetParent(sr.parent, false);
    hr.anchorMin = sr.anchorMin;
    hr.anchorMax = sr.anchorMax;
    hr.pivot = sr.pivot;
    hr.anchoredPosition = sr.anchoredPosition;
    hr.sizeDelta = sr.sizeDelta;
    hr.localRotation = sr.localRotation;
    hr.localScale = sr.localScale;
    hr.SetSiblingIndex(sr.GetSiblingIndex()); // takes the seven's slot, so it draws BEHIND it

    Image glow = go.GetComponent<Image>();
    glow.sprite = source.sprite;
    glow.type = source.type;
    glow.preserveAspect = source.preserveAspect;
    glow.raycastTarget = false;
    glow.maskable = source.maskable;
    // Flat gold copy of the seven. Alpha 0 = hidden; it is faded in during the pulse.
    glow.color = new Color(glowColor.r, glowColor.g, glowColor.b, 0f);

    var mat = new Material(shader) { hideFlags = HideFlags.DontSave };
    mat.SetTexture("_MainTex", source.sprite.texture);
    glow.material = mat;

    sevenGlowImages[source] = glow;
    return glow;
}
    private void CreateSevenAlphaHalo(GlowTarget target)
    {
        if (target == null || target.sourceImage == null || target.usesSevenAlphaHalo) return;

        Shader shader = Resources.Load<Shader>("Gold777SevenAlphaGlow");
        if (shader == null)
        {
            Debug.LogError("[Gold777 Glow] Seven alpha glow shader was not found in Resources.", this);
            return;
        }

        target.sevenOuterHalo = CreateSevenHaloImage(target.sourceImage, shader, "__Gold777SevenOuterHalo", 0.045f, out target.sevenOuterMaterial);
target.sevenInnerHalo = CreateSevenHaloImage(target.sourceImage, shader, "__Gold777SevenInnerHalo", 0.018f, out target.sevenInnerMaterial);
        target.usesSevenAlphaHalo = target.sevenInnerHalo != null && target.sevenOuterHalo != null;
    }

    private Image CreateSevenHaloImage(Image source, Shader shader, string suffix, float edgeWidth, out Material material)
{
    material = null;
    if (source == null || source.sprite == null || shader == null) return null;

    var haloObject = new GameObject(source.name + suffix, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
    haloObject.hideFlags = HideFlags.DontSave;
    haloObject.layer = source.gameObject.layer;

    RectTransform sourceRect = source.rectTransform;
    RectTransform haloRect = haloObject.GetComponent<RectTransform>();
    haloRect.SetParent(sourceRect.parent, false);
    haloRect.anchorMin = sourceRect.anchorMin;
    haloRect.anchorMax = sourceRect.anchorMax;
    haloRect.pivot = sourceRect.pivot;
    haloRect.anchoredPosition = sourceRect.anchoredPosition;
    haloRect.sizeDelta = sourceRect.sizeDelta;
    haloRect.localRotation = sourceRect.localRotation;
    haloRect.localScale = sourceRect.localScale;           // same size as the seven
    haloRect.SetSiblingIndex(sourceRect.GetSiblingIndex() + 1); // IN FRONT of the seven

    Image halo = haloObject.GetComponent<Image>();
    halo.sprite = source.sprite;
    halo.type = source.type;
    halo.preserveAspect = source.preserveAspect;
    halo.fillCenter = source.fillCenter;
    halo.fillMethod = source.fillMethod;
    halo.fillAmount = source.fillAmount;
    halo.fillClockwise = source.fillClockwise;
    halo.fillOrigin = source.fillOrigin;
    halo.pixelsPerUnitMultiplier = source.pixelsPerUnitMultiplier;
    halo.raycastTarget = false;
    halo.maskable = source.maskable;
    halo.color = Color.white;

    material = new Material(shader) { hideFlags = HideFlags.DontSave };
    material.SetTexture("_MainTex", source.sprite.texture);
    material.SetFloat("_EdgeWidth", edgeWidth);
    halo.material = material;
    return halo;
}

    private float GetGlowAlpha(GlowTarget target)
    {
        if (target == null) return 0f;
        if (target.usesSevenAlphaHalo) return target.currentAlpha;
        return target.outline != null ? target.outline.effectColor.a : 0f;
    }
    private void ApplyConfiguredGlow(GlowTarget target, float alpha)
{
    if (target == null) return;

    float clampedAlpha = Mathf.Clamp01(alpha);
    if (target.usesSevenAlphaHalo)
    {
        target.currentAlpha = clampedAlpha;
        if (target.outline != null)
        {
            // The alpha-only halo replaces colour-multiplying UI Outline for Sevens.
            target.outline.effectColor = new Color(glowColor.r, glowColor.g, glowColor.b, 0f);
            target.outline.enabled = false;
        }

        // SyncSevenHalo(target.sevenInnerHalo, target.sourceImage, sevenInnerHaloScale);
        // SyncSevenHalo(target.sevenOuterHalo, target.sourceImage, sevenOuterHaloScale);
        SyncSevenHalo(target.sevenInnerHalo, target.sourceImage, 1f);
SyncSevenHalo(target.sevenOuterHalo, target.sourceImage, 1f);
        if (target.sevenInnerMaterial != null)
{
    target.sevenInnerMaterial.SetColor("_GlowColor", new Color(glowColor.r, glowColor.g, glowColor.b, clampedAlpha));
}
if (target.sevenOuterMaterial != null)
{
    target.sevenOuterMaterial.SetColor("_GlowColor", new Color(glowColor.r, glowColor.g, glowColor.b, clampedAlpha));
}
        return;
    }

    if (target.outline == null) return;
    target.outline.enabled = true;
    target.outline.effectColor = new Color(glowColor.r, glowColor.g, glowColor.b, clampedAlpha);
    // Outline draws offset copies of the source mesh. A deliberately small distance
    // gives a precise boundary edge without producing recognizable duplicate letters.
    float edgeDistance = Mathf.Clamp(target.isSeven ? sevenGlowOutlineDistance : glowOutlineDistance, 0.25f, 12f);
    target.outline.effectDistance = new Vector2(edgeDistance, -edgeDistance);
    target.sourceImage?.SetVerticesDirty();
}

    private static void SyncSevenHalo(Image halo, Image source, float haloScale)
    {
        if (halo == null || source == null) return;
        RectTransform sourceRect = source.rectTransform;
        RectTransform haloRect = halo.rectTransform;
        haloRect.anchoredPosition = sourceRect.anchoredPosition;
        haloRect.localRotation = sourceRect.localRotation;
        haloRect.localScale = sourceRect.localScale * haloScale;
    }

    private void LogGlowDiagnostic(string phase, GlowTarget target)
    {
#if UNITY_EDITOR
        if (!logGlowDiagnostics || target == null || target.sourceImage == null || target.outline == null) return;
        string spriteName = target.sourceImage.sprite != null ? target.sourceImage.sprite.name : "none";
        Debug.Log($"[Gold777 Glow] {phase} | target={target.sourceImage.name} | sprite={spriteName} | enabled={target.outline.enabled} | scale={target.sourceImage.transform.localScale} | alpha={GetGlowAlpha(target):F2} | distance={target.outline.effectDistance}", target.sourceImage);
#endif
    }

    [ContextMenu("Debug Force Static Gold Outline On Active Symbols")]
    private void DebugForceStaticGoldOutline()
    {
        if (!EnsureInitialized()) return;

        int targetCount = 0;
        for (int reelIndex = 0; reelIndex < reels.Length; reelIndex++)
        {
            ReelBinding reel = reels[reelIndex];
            if (reel == null) continue;
            for (int cellIndex = 0; cellIndex < reel.cells.Count; cellIndex++)
            {
                RuntimeCell cell = reel.cells[cellIndex];
                if (!TryGetActiveVisual(cell, out GameObject visual, out _)) continue;
                List<Image> images = GetGlowImages(visual, cell.symbolId);
                for (int imageIndex = 0; imageIndex < images.Count; imageIndex++)
                {
                    GlowTarget target = GetOrCreateGlowTarget(images[imageIndex]);
                    ApplyConfiguredGlow(target, 1f);
                    LogGlowDiagnostic("static-test", target);
                    targetCount++;
                }
            }
        }
        Debug.Log($"[Gold777 Glow] Static Outline test applied to {targetCount} active source Images.", this);
    }

    private bool TryGetWinningRow(WinLine winLine, out int rowIndex)
    {
        rowIndex = -1;
        if (winLine == null) return false;

        if (winLine.positions != null && winLine.positions.Count > 0)
        {
            int candidate = winLine.positions[0] / Gold777PaylineCount;
            bool horizontal = candidate >= 0 && candidate < Gold777PaylineCount;
            for (int index = 1; index < winLine.positions.Count && horizontal; index++)
            {
                horizontal = winLine.positions[index] / Gold777PaylineCount == candidate;
            }
            if (horizontal)
            {
                rowIndex = candidate;
                return true;
            }
        }

        if (winLine.lineId >= 0 && winLine.lineId < Gold777PaylineCount)
        {
            rowIndex = winLine.lineId;
            return true;
        }

        return false;
    }

    private RuntimeCell GetVisibleCell(ReelBinding reel, int rowIndex)
    {
        if (reel == null || reel.cells.Count == 0) return null;
        List<RuntimeCell> orderedCells = GetCellsTopToBottom(reel);
        int closestIndex = FindClosestCellIndex(orderedCells, GetTopAnchoredCellCenterY(rowIndex, reel.cellHeight));
        return orderedCells[closestIndex];
    }

    private void ValidateWinningRowPresentation(int rowIndex)
    {
        for (int reelIndex = 0; reelIndex < reels.Length; reelIndex++)
        {
            RuntimeCell cell = GetVisibleCell(reels[reelIndex], rowIndex);
            if (!TryGetActiveVisual(cell, out _, out _))
            {
                Debug.LogWarning($"[Gold777 WinAnimation] Reel {reelIndex + 1}, row {rowIndex + 1} has no active pooled symbol visual.", this);
            }
        }
    }

    private bool TryGetActiveVisual(RuntimeCell cell, out GameObject visual, out Vector3 originalScale)
    {
        visual = null;
        originalScale = Vector3.one;
        if (cell == null || cell.symbolId == BlankSymbolId || !cell.visualsById.TryGetValue(cell.symbolId, out visual)) return false;
        if (!cell.originalVisualScalesById.TryGetValue(cell.symbolId, out originalScale)) originalScale = visual.transform.localScale;
        return visual.activeSelf;
    }

    private TMP_Text GetPaylineText(int rowIndex)
    {
        return paylineBetAmountTexts != null && rowIndex >= 0 && rowIndex < paylineBetAmountTexts.Length
            ? paylineBetAmountTexts[rowIndex]
            : null;
    }

    private PayBoxDigitDisplay GetPaylineAmountDisplay(int rowIndex)
    {
        return paylineBetAmountDisplays != null && rowIndex >= 0 && rowIndex < paylineBetAmountDisplays.Length
            ? paylineBetAmountDisplays[rowIndex]
            : null;
    }

    private void InsertPaylineTextPulse(Sequence sequence, TMP_Text text, float halfDuration)
    {
        if (text == null) return;
        if (!originalPaylineTextColors.ContainsKey(text)) originalPaylineTextColors.Add(text, text.color);
        Color original = originalPaylineTextColors[text];
        sequence.Insert(0f, text.DOFade(original.a * paylineTextDimAlpha, halfDuration).SetEase(Ease.InOutSine));
        sequence.Insert(halfDuration, text.DOFade(original.a, halfDuration).SetEase(Ease.InOutSine));
    }

    private float GetSharedWinningRowPresentationDuration(
        List<WinningRowPresentation> rowPresentations,
        int pulseCount)
    {
        float longestDuration = winningPulseDuration * pulseCount;
        if (rowPresentations == null) return longestDuration;

        for (int presentationIndex = 0; presentationIndex < rowPresentations.Count; presentationIndex++)
        {
            WinningRowPresentation presentation = rowPresentations[presentationIndex];
            if (presentation == null || presentation.winningLines == null) continue;

            var processedPositions = new HashSet<int>();
            for (int lineIndex = 0; lineIndex < presentation.winningLines.Count; lineIndex++)
            {
                WinLine winningLine = presentation.winningLines[lineIndex];
                if (winningLine?.positions == null) continue;

                for (int positionIndex = 0; positionIndex < winningLine.positions.Count; positionIndex++)
                {
                    int flatPosition = winningLine.positions[positionIndex];
                    int rowIndex = flatPosition / Gold777PaylineCount;
                    int reelIndex = flatPosition % Gold777PaylineCount;
                    if (rowIndex != presentation.rowIndex || !processedPositions.Add(flatPosition)) continue;
                    if (reelIndex < 0 || reelIndex >= reels.Length) continue;

                    RuntimeCell cell = GetVisibleCell(reels[reelIndex], rowIndex);
                    if (cell == null || !TryGetActiveVisual(cell, out _, out _)) continue;
                    if (!TryGetWinningSymbolAnimation(cell.symbolId, out WinningSymbolAnimationDefinition definition)) continue;

                    float frameDuration = definition.frames.Length / Mathf.Max(1f, definition.framesPerSecond);
                    longestDuration = Mathf.Max(longestDuration, frameDuration);
                }
            }
        }

        return longestDuration;
    }

    private void StartPaylineAmountBlink(List<WinningRowPresentation> rowPresentations)
    {
        StopPaylineAmountBlink();
        blinkingPaylineAmountDisplays.Clear();
        if (rowPresentations == null) return;

        for (int rowIndex = 0; rowIndex < rowPresentations.Count; rowIndex++)
        {
            PayBoxDigitDisplay display = GetPaylineAmountDisplay(rowPresentations[rowIndex].rowIndex);
            if (display == null || blinkingPaylineAmountDisplays.Contains(display)) continue;

            blinkingPaylineAmountDisplays.Add(display);
            display.BeginWinningPresentation();
        }

        if (blinkingPaylineAmountDisplays.Count == 0) return;

        paylineAmountBlinkAlpha = 1f;

        float halfCycleDuration = winningPulseDuration * 0.5f * PaylineAmountBlinkDurationMultiplier;
        float fadeDuration = Mathf.Min(
            PaylineAmountBlinkFadeDuration * PaylineAmountBlinkDurationMultiplier,
            halfCycleDuration);
        float holdDuration = halfCycleDuration - fadeDuration;
        paylineAmountBlinkSequence = DOTween.Sequence()
            .Append(DOTween.To(
                () => paylineAmountBlinkAlpha,
                SetPaylineAmountBlinkAlpha,
                0f,
                fadeDuration))
            .AppendInterval(holdDuration)
            .Append(DOTween.To(
                () => paylineAmountBlinkAlpha,
                SetPaylineAmountBlinkAlpha,
                1f,
                fadeDuration))
            .AppendInterval(holdDuration)
            .SetLoops(-1, LoopType.Restart);
    }

    private void SetPaylineAmountBlinkAlpha(float alpha)
    {
        paylineAmountBlinkAlpha = alpha;
        for (int index = 0; index < blinkingPaylineAmountDisplays.Count; index++)
            blinkingPaylineAmountDisplays[index]?.SetYellowBlinkAlpha(alpha);
    }

    private void StopPaylineAmountBlink()
    {
        paylineAmountBlinkSequence?.Kill();
        paylineAmountBlinkSequence = null;
        blinkingPaylineAmountDisplays.Clear();
    }

    private void CompletePaylineAmountBlink()
    {
        paylineAmountBlinkSequence?.Kill();
        paylineAmountBlinkSequence = null;
        SetPaylineAmountBlinkAlpha(1f);
        blinkingPaylineAmountDisplays.Clear();
    }

    private void ShowStrikeLine(int rowIndex)
    {
        HideStrikeLinesExcept(rowIndex);
        ShowStrikeLineStatic(rowIndex);
    }

    private void ShowStrikeLineStatic(int rowIndex)
    {
        Image strikeLine = GetOrCreateStrikeLine(rowIndex);
        if (strikeLine == null) return;

        ConfigureStrikeLineLayer(strikeLine);

        RuntimeCell rowCell = GetVisibleCell(reels[0], rowIndex);
        RectTransform strikeLineParent = strikeLine.rectTransform.parent as RectTransform;
        if (rowCell != null && strikeLineParent != null)
        {
            Vector3 cellPositionInStrikeParent = strikeLineParent.InverseTransformPoint(rowCell.rectTransform.position);
            Vector3 strikeLinePositionInParent = strikeLineParent.InverseTransformPoint(strikeLine.rectTransform.position);
            strikeLinePositionInParent.y = cellPositionInStrikeParent.y;
            strikeLine.rectTransform.position = strikeLineParent.TransformPoint(strikeLinePositionInParent);
        }
        strikeLine.gameObject.SetActive(true);
    }

    private Image GetOrCreateStrikeLine(int rowIndex)
    {
        if (winningStrikeLine == null) return null;
        if (strikeLinesByRow.TryGetValue(rowIndex, out Image cached) && cached != null)
            return cached;

        Image strikeLine;
        if (strikeLinesByRow.Count == 0)
        {
            strikeLine = winningStrikeLine;
        }
        else
        {
            ConfigureStrikeLineLayer(winningStrikeLine);
            strikeLine = Instantiate(winningStrikeLine, winningStrikeLine.transform.parent);
            strikeLine.name = winningStrikeLine.name + "__Gold777WinningRow" + rowIndex;
            strikeLine.gameObject.SetActive(false);
            runtimeStrikeLineClones.Add(strikeLine);
        }

        strikeLinesByRow[rowIndex] = strikeLine;
        return strikeLine;
    }

    private void HideStrikeLinesExcept(int rowIndex)
    {
        foreach (KeyValuePair<int, Image> pair in strikeLinesByRow)
        {
            if (pair.Key != rowIndex && pair.Value != null)
                pair.Value.gameObject.SetActive(false);
        }
    }

    private void HideAllStrikeLines()
    {
        if (winningStrikeLine != null)
            winningStrikeLine.gameObject.SetActive(false);

        foreach (Image strikeLine in strikeLinesByRow.Values)
        {
            if (strikeLine != null)
                strikeLine.gameObject.SetActive(false);
        }
    }

    private void ConfigureStrikeLineLayer(Image strikeLine)
    {
        if (strikeLine == null) return;

        RectTransform strikeRect = strikeLine.rectTransform;
        RectTransform layerParent = strikeLineLayerParent;
        if (layerParent == null && reels != null && reels.Length > 0 && reels[0]?.viewport != null)
        {
            // The common parent of the three Reel_1 viewports is SlotHolder. It has
            // no mask, so the line remains visible in the gaps between reel columns.
            layerParent = reels[0].viewport.parent as RectTransform;
        }

        if (layerParent != null && strikeRect.parent != layerParent)
        {
            strikeRect.SetParent(layerParent, true);
        }

        // Keep strike lines in their existing configured reel layer. Visibility is
        // controlled by the winning-row coroutine, not by sibling ordering.
        strikeRect.SetAsFirstSibling();
    }

    private void RestoreCells(List<RuntimeCell> cells)
    {
        for (int index = 0; index < cells.Count; index++) RestoreCellScale(cells[index]);
    }

    private void RestoreAllRuntimeVisualScales()
    {
        if (reels == null) return;
        for (int reelIndex = 0; reelIndex < reels.Length; reelIndex++)
        {
            ReelBinding reel = reels[reelIndex];
            if (reel == null) continue;
            for (int cellIndex = 0; cellIndex < reel.cells.Count; cellIndex++) RestoreCellScale(reel.cells[cellIndex]);
        }
    }

    private void RestoreCellScale(RuntimeCell cell)
    {
        if (cell == null) return;
        foreach (KeyValuePair<int, GameObject> visual in cell.visualsById)
        {
            if (visual.Value != null && cell.originalVisualScalesById.TryGetValue(visual.Key, out Vector3 originalScale))
            {
                DOTween.Kill(visual.Value.transform);
                visual.Value.transform.localScale = originalScale;
            }
        }
    }
    private void ResetSevenGlowImages()
{
    foreach (KeyValuePair<Image, Image> pair in sevenGlowImages)
    {
        if (pair.Value == null) continue;
        pair.Value.color = new Color(glowColor.r, glowColor.g, glowColor.b, 0f);
        if (pair.Key != null) pair.Value.rectTransform.localScale = pair.Key.rectTransform.localScale;
    }
}
    private void RestoreGlowTargets()
    {
        ResetSevenGlowImages(); 
        for (int index = 0; index < glowTargets.Count; index++)
        {
            GlowTarget target = glowTargets[index];
            if (target.outline == null) continue;

            if (target.usesSevenAlphaHalo)
            {
                target.currentAlpha = 0f;
                if (target.sevenInnerMaterial != null) target.sevenInnerMaterial.SetColor("_GlowColor", new Color(1f, 0.98f, 0.72f, 0f));
                if (target.sevenOuterMaterial != null) target.sevenOuterMaterial.SetColor("_GlowColor", new Color(1f, 0.8431373f, 0f, 0f));
                target.outline.effectColor = target.originalColor;
                target.outline.effectDistance = target.originalDistance;
                target.outline.enabled = target.originalEnabled;
                target.outline.useGraphicAlpha = target.originalUseGraphicAlpha;
                target.sourceImage.useSpriteMesh = target.originalUseSpriteMesh;
                continue;
            }

            if (target.createdByController)
            {
                target.outline.effectColor = new Color(glowColor.r, glowColor.g, glowColor.b, 0f);
                target.outline.effectDistance = new Vector2(glowOutlineDistance, -glowOutlineDistance);
                target.outline.enabled = false;
                target.sourceImage.useSpriteMesh = target.originalUseSpriteMesh;
            }
            else
            {
                target.outline.effectColor = target.originalColor;
                target.outline.effectDistance = target.originalDistance;
                target.outline.enabled = target.originalEnabled;
                target.outline.useGraphicAlpha = target.originalUseGraphicAlpha;
                target.sourceImage.useSpriteMesh = target.originalUseSpriteMesh;
            }
        }
    }

    private void RestoreLetterScales()
    {
        foreach (KeyValuePair<Transform, Vector3> letterScale in originalLetterScales)
        {
            if (letterScale.Key == null) continue;
            DOTween.Kill(letterScale.Key);
            letterScale.Key.localScale = letterScale.Value;
        }
    }

    private void RestorePaylineTextOpacity(TMP_Text onlyText = null)
    {
        foreach (KeyValuePair<TMP_Text, Color> textColor in originalPaylineTextColors)
        {
            if (textColor.Key == null || (onlyText != null && textColor.Key != onlyText)) continue;
            DOTween.Kill(textColor.Key);
            textColor.Key.color = textColor.Value;
        }
    }

    private void RestorePaylineAmountSprites(PayBoxDigitDisplay onlyDisplay = null)
    {
        if (paylineBetAmountDisplays == null) return;

        foreach (PayBoxDigitDisplay display in paylineBetAmountDisplays)
        {
            if (display == null || (onlyDisplay != null && display != onlyDisplay)) continue;
            display.EndWinningPresentation();
        }
    }

    /// <summary>
    /// Stops reels left-to-right using resultMatrix[reel][row] where rows are top-to-bottom.
    /// The supplied matrix is expected to already be converted from the backend response.
    /// </summary>
    internal bool StopReels(
        List<List<int>> resultMatrix,
        Action onComplete,
        bool accelerated = false,
        SpinSpeed spinSpeedMode = SpinSpeed.Normal)
    {
        if (!EnsureInitialized() || stopRoutine != null || activeTweens.Count > 0) return false;
        if (!TryValidateResultMatrix(resultMatrix)) return false;

        stopRoutine = StartCoroutine(StopReelsSequentially(resultMatrix, onComplete, accelerated, spinSpeedMode));
        return true;
    }

    private IEnumerator StopReelsSequentially(
        List<List<int>> resultMatrix,
        Action onComplete,
        bool accelerated,
        SpinSpeed spinSpeedMode)
    {
        float landingDuration = GetLandingDuration(spinSpeedMode, accelerated);

        if (!accelerated && spinSpeedMode == SpinSpeed.QuickSpin)
        {
            int completedReels = 0;
            int scheduledReels = 0;
            for (int reelIndex = 0; reelIndex < reels.Length; reelIndex++)
            {
                ReelBinding reel = reels[reelIndex];
                if (reel == null) continue;

                scheduledReels++;
                StopReel(reelIndex, resultMatrix[reelIndex], landingDuration, () => completedReels++);
            }

            yield return new WaitUntil(() => completedReels >= scheduledReels);
            stopRoutine = null;
            onComplete?.Invoke();
            yield break;
        }

        float delayBeforeNextDeceleration = accelerated
            ? 0f
            : Mathf.Max(0f, GetReelStopInterval(spinSpeedMode) - landingDuration);

        for (int reelIndex = 0; reelIndex < reels.Length; reelIndex++)
        {
            ReelBinding reel = reels[reelIndex];
            if (reel == null) continue;

            bool completed = false;
            StopReel(reelIndex, resultMatrix[reelIndex], landingDuration, () => completed = true);
            yield return new WaitUntil(() => completed);

            // The interval is measured between completed reel landings.
            if (reelIndex < reels.Length - 1 && delayBeforeNextDeceleration > 0f)
            {
                yield return new WaitForSeconds(delayBeforeNextDeceleration);
            }
        }

        stopRoutine = null;
        onComplete?.Invoke();
    }

    private float GetSpinMovementSpeed(SpinSpeed spinSpeedMode)
    {
        return spinSpeedMode switch
        {
            SpinSpeed.Turbo => spinSpeed * turboSpinSpeedMultiplier,
            SpinSpeed.QuickSpin => spinSpeed * quickSpinSpeedMultiplier,
            _ => spinSpeed
        };
    }

    private float GetLandingDuration(SpinSpeed spinSpeedMode, bool accelerated)
    {
        if (accelerated)
            return Mathf.Min(decelerationDuration, 0.1f);

        return spinSpeedMode switch
        {
            SpinSpeed.Turbo => turboDecelerationDuration,
            SpinSpeed.QuickSpin => quickSpinDecelerationDuration,
            _ => decelerationDuration
        };
    }

    private float GetReelStopInterval(SpinSpeed spinSpeedMode)
    {
        return spinSpeedMode == SpinSpeed.Turbo ? turboReelStopInterval : reelStopInterval;
    }

    private void StopReel(int reelIndex, List<int> finalSymbols, float landingDuration, Action onComplete)
    {
        ReelBinding reel = reels[reelIndex];
        reel.spinning = false;
        reel.stopSequence?.Kill();

        List<RuntimeCell> orderedCells = GetCellsTopToBottom(reel);
        // Runtime cells are viewport children with top anchors, so the viewport's
        // middle row center is row index 1 on the same coordinate grid used to land.
        float middleRowCenterY = GetTopAnchoredCellCenterY(1, reel.cellHeight);
        int middleIndex = Mathf.Clamp(FindClosestCellIndex(orderedCells, middleRowCenterY), 1, orderedCells.Count - 2);

        SetCellSymbol(orderedCells[middleIndex - 1], finalSymbols[0]);
        SetCellSymbol(orderedCells[middleIndex], finalSymbols[1]);
        SetCellSymbol(orderedCells[middleIndex + 1], finalSymbols[2]);

        Sequence sequence = DOTween.Sequence();
        for (int index = 0; index < orderedCells.Count; index++)
        {
            float targetY = GetTopAnchoredCellCenterY(index - middleIndex + 1, reel.cellHeight);
            Tween tween = orderedCells[index].rectTransform
                .DOAnchorPosY(targetY, landingDuration)
                .SetEase(Ease.OutCubic);
            sequence.Join(tween);
        }

        reel.stopSequence = sequence;
        activeTweens.Add(sequence);
        sequence.OnComplete(() =>
        {
            activeTweens.Remove(sequence);
            reel.stopSequence = null;
            onComplete?.Invoke();
        });
    }

    private void MoveAndRecycle(ReelBinding reel, float distance)
    {
        float recycleThresholdY = -reel.viewport.rect.height - (reel.cellHeight * 0.5f);

        for (int index = 0; index < reel.cells.Count; index++)
        {
            RuntimeCell cell = reel.cells[index];
            Vector2 position = cell.rectTransform.anchoredPosition;
            position.y -= distance;

            if (position.y < recycleThresholdY)
            {
                position.y = GetHighestCellY(reel) + reel.cellHeight;
                SetCellSymbol(cell, UnityEngine.Random.Range(BlankSymbolId, 7));
            }

            cell.rectTransform.anchoredPosition = position;
        }
    }

    private bool EnsureInitialized()
    {
        if (initialized) return true;
        if (reels == null || reels.Length != Gold777PaylineCount)
        {
            Debug.LogError("[Gold777 Reel] Assign exactly three reel bindings.", this);
            return false;
        }

        Canvas.ForceUpdateCanvases();
        for (int reelIndex = 0; reelIndex < reels.Length; reelIndex++)
        {
            if (!InitializeReel(reels[reelIndex], reelIndex))
            {
                CleanupRuntimeState();
                return false;
            }
        }

        initialized = true;
        ConfigureStrikeLineLayer(winningStrikeLine);
        HideAllStrikeLines();
        return true;
    }

    private bool InitializeReel(ReelBinding reel, int reelIndex)
    {
        if (reel == null || reel.reelStrip == null || reel.viewport == null)
        {
            Debug.LogError($"[Gold777 Reel] Reel {reelIndex + 1} needs both Reel Strip and Viewport references.", this);
            return false;
        }

        reel.layoutGroup = reel.reelStrip.GetComponent<VerticalLayoutGroup>();
        if (reel.layoutGroup != null) reel.layoutGroup.enabled = false;

        for (int childIndex = 0; childIndex < reel.reelStrip.childCount; childIndex++)
        {
            Transform child = reel.reelStrip.GetChild(childIndex);
            if (!symbolIdsByObjectName.TryGetValue(child.name, out int symbolId)) continue;

            if (reel.templatesById.ContainsKey(symbolId))
            {
                Debug.LogError($"[Gold777 Reel] Reel {reelIndex + 1} has duplicate symbol object '{child.name}'.", this);
                return false;
            }

            reel.templatesById.Add(symbolId, child.gameObject);
        }

        for (int symbolId = 0; symbolId <= 6; symbolId++)
        {
            if (!reel.templatesById.ContainsKey(symbolId))
            {
                Debug.LogError($"[Gold777 Reel] Reel {reelIndex + 1} is missing the object for backend symbol ID {symbolId}.", this);
                return false;
            }
        }

        // Runtime cells are parented directly to the viewport, so the viewport's local
        // height is the authoritative row measurement with no ReelStrip pivot offset.
        float viewportRowHeight = reel.viewport.rect.height / Gold777PaylineCount;
        reel.cellHeight = symbolCellHeight > 0f ? symbolCellHeight : viewportRowHeight;
        if (reel.cellHeight <= 0f)
        {
            Debug.LogError($"[Gold777 Reel] Reel {reelIndex + 1} calculated an invalid cell height.", this);
            return false;
        }

        foreach (KeyValuePair<int, GameObject> template in reel.templatesById)
        {
            template.Value.SetActive(false);
        }

        for (int cellIndex = 0; cellIndex < pooledCellsPerReel; cellIndex++)
        {
            RuntimeCell cell = CreateRuntimeCell(reel, reelIndex, cellIndex);
            // Cell index 2 is the first fully visible cell. With top anchors and
            // center pivots its center is -0.5h; indices 3 and 4 are -1.5h and -2.5h.
            const int bufferedCellsAboveViewport = 2;
            float y = GetTopAnchoredCellCenterY(cellIndex - bufferedCellsAboveViewport, reel.cellHeight);
            cell.rectTransform.anchoredPosition = new Vector2(0f, y);
            SetCellSymbol(cell, UnityEngine.Random.Range(BlankSymbolId, 7));
            reel.cells.Add(cell);
        }

        return true;
    }

    private RuntimeCell CreateRuntimeCell(ReelBinding reel, int reelIndex, int cellIndex)
    {
        // Landscape retains RectMask2D. Portrait switches to this cell's stencil
        // mask because RectMask2D cannot clip a hierarchy rotated by -90 degrees.
        GameObject cellObject = new GameObject(
            $"RuntimeCell_{reelIndex + 1}_{cellIndex + 1}",
            typeof(RectTransform));
        RectTransform cellRect = cellObject.GetComponent<RectTransform>();
        cellRect.SetParent(reel.viewport, false);
        cellRect.anchorMin = new Vector2(0.5f, 1f);
        cellRect.anchorMax = new Vector2(0.5f, 1f);
        cellRect.pivot = new Vector2(0.5f, 0.5f);
        cellRect.sizeDelta = new Vector2(reel.viewport.rect.width, reel.cellHeight);
        RectMask2D rectMask = cellObject.AddComponent<RectMask2D>();

        // A transparent cell-level Graphic gives the centralized pointer raycast one
        // reliable target without changing the individual Seven/BAR artwork hierarchy.
        Image clickSurface = cellObject.AddComponent<Image>();
        clickSurface.color = Color.clear;
        clickSurface.raycastTarget = true;
        clickSurface.maskable = true;
        Mask stencilMask = cellObject.AddComponent<Mask>();
        stencilMask.showMaskGraphic = false;
        stencilMask.enabled = false;

        RuntimeCell cell = new RuntimeCell
        {
            rectTransform = cellRect,
            rectMask = rectMask,
            stencilMask = stencilMask,
            clippingGraphic = clickSurface,
            originalClippingGraphicColor = clickSurface.color,
            symbolId = BlankSymbolId
        };
        foreach (KeyValuePair<int, GameObject> template in reel.templatesById)
        {
            GameObject visual = Instantiate(template.Value, cellRect);
            visual.name = template.Value.name;

            RectTransform visualRect = visual.GetComponent<RectTransform>();
            visualRect.anchorMin = new Vector2(0.5f, 0.5f);
            visualRect.anchorMax = new Vector2(0.5f, 0.5f);
            visualRect.pivot = new Vector2(0.5f, 0.5f);
            visualRect.anchoredPosition = Vector2.zero;
            visual.SetActive(false);
            cell.visualsById.Add(template.Key, visual);
            cell.originalVisualScalesById.Add(template.Key, visual.transform.localScale);
        }

        ConfigureRuntimeCellClipping(cell, portraitStencilClipping);

        return cell;
    }

    private List<WinningSymbolSpriteAnimator> StartWinningSymbolFrameAnimations(IReadOnlyList<WinLine> winningLines, int activeRowIndex)
    {
        var startedAnimations = new List<WinningSymbolSpriteAnimator>();
        if (winningLines == null || winningLines.Count == 0)
            return startedAnimations;

        var processedPositions = new HashSet<int>();
        for (int lineIndex = 0; lineIndex < winningLines.Count; lineIndex++)
        {
            WinLine winningLine = winningLines[lineIndex];
            if (winningLine == null || winningLine.positions == null) continue;

            for (int index = 0; index < winningLine.positions.Count; index++)
            {
                int flatPosition = winningLine.positions[index];
                int rowIndex = flatPosition / Gold777PaylineCount;
                if (rowIndex != activeRowIndex || !processedPositions.Add(flatPosition)) continue;

                int reelIndex = flatPosition % Gold777PaylineCount;
                if (rowIndex < 0 || rowIndex >= Gold777PaylineCount || reelIndex < 0 || reelIndex >= reels.Length)
                {
                    Debug.LogWarning($"[Gold777 SymbolAnimation] Ignored invalid backend winning position {flatPosition}.", this);
                    continue;
                }

                RuntimeCell cell = GetVisibleCell(reels[reelIndex], rowIndex);
                if (cell == null || !TryGetWinningSymbolAnimation(cell.symbolId, out WinningSymbolAnimationDefinition definition))
                    continue;
                if (!TryGetActiveVisual(cell, out GameObject visual, out _))
                    continue;

                WinningSymbolSpriteAnimator animator = GetOrCreateWinningSymbolAnimator(visual);
                if (animator == null || animator.IsPlaying)
                    continue;

                List<GameObject> animationTargets = GetWinningSymbolAnimationTargets(cell.symbolId, visual);
                if (animationTargets.Count == 0)
                {
                    Debug.LogWarning($"[Gold777 SymbolAnimation] No BAR block targets found for symbol ID {cell.symbolId} on {visual.name}.", this);
                    continue;
                }

                bool useBackgroundBarBounds = cell.symbolId == 4;
                if (animator.PlayOnce(
                        definition.frames,
                        definition.framesPerSecond,
                        animationTargets,
                        useBackgroundBarBounds))
                {
                    activeWinningSymbolAnimators.Add(animator);
                    startedAnimations.Add(animator);
                }
            }
        }

        return startedAnimations;
    }

    private bool TryGetWinningSymbolAnimation(int symbolId, out WinningSymbolAnimationDefinition definition)
    {
        definition = null;
        if (winningSymbolAnimations == null) return false;

        for (int index = 0; index < winningSymbolAnimations.Length; index++)
        {
            WinningSymbolAnimationDefinition candidate = winningSymbolAnimations[index];
            if (candidate == null || candidate.symbolId != symbolId) continue;
            if (candidate.frames == null || candidate.frames.Length == 0) return false;

            definition = candidate;
            return true;
        }

        return false;
    }

    private bool HasAssignedWinningSymbolAnimation(int symbolId)
    {
        return TryGetWinningSymbolAnimation(symbolId, out _);
    }

    private static List<GameObject> GetWinningSymbolAnimationTargets(int symbolId, GameObject visual)
    {
        var targets = new List<GameObject>();
        if (visual == null) return targets;

        if (symbolId == 6)
        {
            targets.Add(visual);
            return targets;
        }

        if (symbolId != 4 && symbolId != 5)
        {
            targets.Add(visual);
            return targets;
        }

        int expectedBlockCount = symbolId == 5 ? 2 : 3;
        for (int index = 0; index < visual.transform.childCount; index++)
        {
            Transform child = visual.transform.GetChild(index);
            if (child == null || child.name.IndexOf("__Gold777", StringComparison.OrdinalIgnoreCase) >= 0)
                continue;

            // Double/Triple BAR templates contain direct instances of Single_bar.prefab.
            // Do not descend into Background_bar or the B/A/R letter Images.
            if (!child.name.StartsWith("Single_bar", StringComparison.OrdinalIgnoreCase))
                continue;

            targets.Add(child.gameObject);
        }

        if (targets.Count != expectedBlockCount)
            targets.Clear();

        return targets;
    }

    private WinningSymbolSpriteAnimator GetOrCreateWinningSymbolAnimator(GameObject visual)
    {
        if (visual == null) return null;
        if (winningSymbolAnimators.TryGetValue(visual, out WinningSymbolSpriteAnimator existing) && existing != null)
            return existing;

        if (visual.transform.parent == null) return null;

        GameObject animatorObject = new GameObject(
            visual.name + "__Gold777WinningFramesController",
            typeof(RectTransform),
            typeof(WinningSymbolSpriteAnimator));
        animatorObject.transform.SetParent(visual.transform.parent, false);

        WinningSymbolSpriteAnimator animator = animatorObject.GetComponent<WinningSymbolSpriteAnimator>();
        winningSymbolAnimators[visual] = animator;
        return animator;
    }

    private bool AreAnySymbolFrameAnimationsPlaying(List<WinningSymbolSpriteAnimator> animators)
    {
        bool anyPlaying = false;
        if (animators == null) return false;

        for (int index = animators.Count - 1; index >= 0; index--)
        {
            WinningSymbolSpriteAnimator animator = animators[index];
            if (animator == null || !animator.IsPlaying)
            {
                activeWinningSymbolAnimators.Remove(animator);
                continue;
            }

            anyPlaying = true;
        }

        return anyPlaying;
    }

    private void StopWinningSymbolFrameAnimations()
    {
        foreach (WinningSymbolSpriteAnimator animator in activeWinningSymbolAnimators)
        {
            if (animator != null) animator.StopAndRestore();
        }
        activeWinningSymbolAnimators.Clear();
    }

    private void StopWinningSymbolFrameAnimation(GameObject visual)
    {
        if (visual == null || !winningSymbolAnimators.TryGetValue(visual, out WinningSymbolSpriteAnimator animator)) return;

        if (animator != null) animator.StopAndRestore();
        activeWinningSymbolAnimators.Remove(animator);
    }

    private void SetCellSymbol(RuntimeCell cell, int symbolId)
    {
        if (symbolId < BlankSymbolId || symbolId > 6) symbolId = BlankSymbolId;

        if (cell != null && cell.symbolId != symbolId)
            VisibleSymbolsInvalidated?.Invoke();

        foreach (KeyValuePair<int, GameObject> visual in cell.visualsById)
        {
            StopWinningSymbolFrameAnimation(visual.Value);
            // Blank is a complete cell with no visible artwork.
            visual.Value.SetActive(symbolId != BlankSymbolId && visual.Key == symbolId);
        }

        cell.symbolId = symbolId;
    }

    private void HandleVisibleSymbolSelectionInput()
    {
        if (!CanSelectVisibleSymbols() || EventSystem.current == null) return;

        Vector2 pointerPosition;
        if (Input.touchCount > 0)
        {
            Touch touch = Input.GetTouch(0);
            if (touch.phase != TouchPhase.Began) return;
            pointerPosition = touch.position;
        }
        else
        {
            if (!Input.GetMouseButtonDown(0)) return;
            pointerPosition = Input.mousePosition;
        }

        var eventData = new PointerEventData(EventSystem.current) { position = pointerPosition };
        pointerRaycastResults.Clear();
        EventSystem.current.RaycastAll(eventData, pointerRaycastResults);

        if (pointerRaycastResults.Count == 0) return;

        // Respect the EventSystem's topmost result. Do not search through a foreground
        // button, slider, panel, or blocker to select a reel cell behind it.
        RaycastResult topmostResult = pointerRaycastResults[0];
        if (topmostResult.gameObject == null ||
            !TryGetVisibleCellFromTransform(topmostResult.gameObject.transform, out RuntimeCell cell))
            return;

        if (cell.symbolId != BlankSymbolId)
            VisibleSymbolSelected?.Invoke(cell.symbolId, cell.rectTransform);
    }

    private bool CanSelectVisibleSymbols()
    {
        return initialized && stopRoutine == null && !AnyReelSpinning();
    }

    private bool TryGetVisibleCellFromTransform(Transform transform, out RuntimeCell selectedCell)
    {
        selectedCell = null;
        for (Transform current = transform; current != null; current = current.parent)
        {
            for (int reelIndex = 0; reelIndex < reels.Length; reelIndex++)
            {
                ReelBinding reel = reels[reelIndex];
                if (reel == null) continue;
                for (int cellIndex = 0; cellIndex < reel.cells.Count; cellIndex++)
                {
                    RuntimeCell cell = reel.cells[cellIndex];
                    if (cell.rectTransform != current) continue;
                    if (!IsFullyVisibleCell(reel, cell)) return false;
                    selectedCell = cell;
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsFullyVisibleCell(ReelBinding reel, RuntimeCell cell)
    {
        if (reel == null || reel.viewport == null || cell == null) return false;

        const float alignmentTolerance = 0.5f;
        float topCenterY = -reel.cellHeight * 0.5f;
        float bottomCenterY = -reel.viewport.rect.height + reel.cellHeight * 0.5f;
        float centerY = cell.rectTransform.anchoredPosition.y;
        return centerY <= topCenterY + alignmentTolerance && centerY >= bottomCenterY - alignmentTolerance;
    }

    private List<RuntimeCell> GetCellsTopToBottom(ReelBinding reel)
    {
        List<RuntimeCell> ordered = new List<RuntimeCell>(reel.cells);
        ordered.Sort((left, right) => right.rectTransform.anchoredPosition.y.CompareTo(left.rectTransform.anchoredPosition.y));
        return ordered;
    }

    private int FindClosestCellIndex(List<RuntimeCell> cells, float y)
    {
        int closestIndex = 0;
        float closestDistance = float.MaxValue;
        for (int index = 0; index < cells.Count; index++)
        {
            float distance = Mathf.Abs(cells[index].rectTransform.anchoredPosition.y - y);
            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestIndex = index;
            }
        }
        return closestIndex;
    }

    private float GetHighestCellY(ReelBinding reel)
    {
        float highestY = float.MinValue;
        for (int index = 0; index < reel.cells.Count; index++)
        {
            highestY = Mathf.Max(highestY, reel.cells[index].rectTransform.anchoredPosition.y);
        }
        return highestY;
    }

    private float GetTopAnchoredCellCenterY(int rowIndex, float cellHeight)
    {
        return -(rowIndex + 0.5f) * cellHeight;
    }

    private bool TryValidateResultMatrix(List<List<int>> resultMatrix)
    {
        if (resultMatrix == null || resultMatrix.Count != Gold777PaylineCount)
        {
            Debug.LogError("[Gold777 Reel] Result matrix must contain exactly three reel columns.", this);
            return false;
        }

        for (int reelIndex = 0; reelIndex < Gold777PaylineCount; reelIndex++)
        {
            if (resultMatrix[reelIndex] == null || resultMatrix[reelIndex].Count != Gold777PaylineCount)
            {
                Debug.LogError($"[Gold777 Reel] Reel {reelIndex + 1} must contain exactly three top-to-bottom symbol IDs.", this);
                return false;
            }
        }

        return true;
    }

    private bool AnyReelSpinning()
    {
        if (reels == null) return false;
        for (int reelIndex = 0; reelIndex < reels.Length; reelIndex++)
        {
            if (reels[reelIndex] != null && reels[reelIndex].spinning) return true;
        }
        return false;
    }

    private void CleanupRuntimeState()
    {
        StopWinningAnimations();
        StopAllCoroutines();
        stopRoutine = null;

        foreach (Tween tween in activeTweens)
        {
            tween?.Kill();
        }
        activeTweens.Clear();

        if (reels == null) return;
        for (int reelIndex = 0; reelIndex < reels.Length; reelIndex++)
        {
            ReelBinding reel = reels[reelIndex];
            if (reel == null) continue;
            reel.spinning = false;
            reel.stopSequence?.Kill();
            reel.stopSequence = null;
        }
    }

    /// <summary>Cancels an in-progress presentation when the gameplay request is aborted.</summary>
    internal void CancelSpin()
    {
        CleanupRuntimeState();
    }

    private void OnDisable()
    {
        OrientationChange.OnOrientationChanged -= HandleOrientationChanged;
        CleanupRuntimeState();
    }

    private void OnDestroy()
    {
        CleanupRuntimeState();
        foreach (Image strikeLine in runtimeStrikeLineClones)
        {
            if (strikeLine != null)
                Destroy(strikeLine.gameObject);
        }

        runtimeStrikeLineClones.Clear();
        strikeLinesByRow.Clear();
    }

}
