using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Displays a fixed two-decimal payline amount with existing UI Image slots.
/// The component owns no layout and never creates, moves, or resizes those slots.
/// </summary>
public class PayBoxDigitDisplay : MonoBehaviour
{
    private const int DigitCount = 10;
    private const string DefaultAmount = "0.00";

    [Header("Existing Digit Slots (left to right)")]
    [SerializeField] private Image[] digitSlots = new Image[4];

    [Header("Normal Purple Sprites")]
    [SerializeField] private Sprite[] purpleDigits = new Sprite[DigitCount];
    [SerializeField] private Sprite purpleDecimal;

    [Header("Winning Yellow Sprites")]
    [SerializeField] private Sprite[] yellowDigits = new Sprite[DigitCount];
    [SerializeField] private Sprite yellowDecimal;

    [Header("Optional TMP Sprite Display")]
    [Tooltip("Enable only after assigning the TMP display and both Payline Digit Sprite Assets.")]
    [SerializeField] private bool useTmpSpriteDisplay;
    [SerializeField] private TextMeshProUGUI tmpAmountDisplay;
    [SerializeField] private TMP_SpriteAsset purpleTmpSpriteAsset;
    [SerializeField] private TMP_SpriteAsset yellowTmpSpriteAsset;

    private string amountText = DefaultAmount;
    private bool isWinningPresentation;
    private float yellowBlinkAlpha = 1f;
    private readonly Dictionary<Image, Color> originalSlotColors = new Dictionary<Image, Color>();
    private Color originalTmpDisplayColor;
    private bool hasOriginalTmpDisplayColor;

    public void SetAmount(double amount)
    {
        string formattedAmount = amount.ToString("0.00", CultureInfo.InvariantCulture);
        if (amountText == formattedAmount) return;

        amountText = formattedAmount;
        RefreshSprites();
    }

    /// <summary>Enters the active-row state: purple is suppressed and yellow is visible.</summary>
    internal void BeginWinningPresentation()
    {
        isWinningPresentation = true;
        yellowBlinkAlpha = 1f;
        RefreshSprites();
    }

    /// <summary>Fades yellow digits without ever revealing purple during a win.</summary>
    internal void SetYellowBlinkAlpha(float alpha)
    {
        if (!isWinningPresentation) return;

        yellowBlinkAlpha = Mathf.Clamp01(alpha);
        ApplySlotAlpha();
    }

    /// <summary>Leaves the active-row state and restores the normal purple amount.</summary>
    internal void EndWinningPresentation()
    {
        if (!isWinningPresentation && Mathf.Approximately(yellowBlinkAlpha, 1f)) return;

        isWinningPresentation = false;
        yellowBlinkAlpha = 1f;
        RefreshSprites();
    }

    private void OnEnable()
    {
        RefreshSprites();
    }

    private void RefreshSprites()
    {
        if (CanUseTmpSpriteDisplay())
        {
            RefreshTmpSprites();
            return;
        }

        if (tmpAmountDisplay != null)
            tmpAmountDisplay.enabled = false;

        RefreshLegacySprites();
    }

    private void RefreshLegacySprites()
    {
        if (digitSlots == null) return;

        for (int slotIndex = 0; slotIndex < digitSlots.Length; slotIndex++)
        {
            Image slot = digitSlots[slotIndex];
            if (slot == null) continue;

            if (slotIndex >= amountText.Length)
            {
                slot.enabled = false;
                continue;
            }

            Sprite sprite = GetSprite(amountText[slotIndex]);
            slot.sprite = sprite;
            slot.enabled = sprite != null;
        }

        ApplySlotAlpha();
    }

    private void ApplySlotAlpha()
    {
        if (CanUseTmpSpriteDisplay())
        {
            ApplyTmpAlpha();
            return;
        }

        if (digitSlots == null) return;

        float alphaMultiplier = isWinningPresentation ? yellowBlinkAlpha : 1f;
        for (int slotIndex = 0; slotIndex < digitSlots.Length; slotIndex++)
        {
            Image slot = digitSlots[slotIndex];
            if (slot == null) continue;

            if (!originalSlotColors.TryGetValue(slot, out Color originalColor))
            {
                originalColor = slot.color;
                originalSlotColors.Add(slot, originalColor);
            }

            Color color = originalColor;
            color.a *= alphaMultiplier;
            slot.color = color;
        }
    }

    private bool CanUseTmpSpriteDisplay()
    {
        return useTmpSpriteDisplay &&
               tmpAmountDisplay != null &&
               purpleTmpSpriteAsset != null &&
               yellowTmpSpriteAsset != null;
    }

    private void RefreshTmpSprites()
    {
        TMP_SpriteAsset activeSpriteAsset = isWinningPresentation ? yellowTmpSpriteAsset : purpleTmpSpriteAsset;
        tmpAmountDisplay.spriteAsset = activeSpriteAsset;
        tmpAmountDisplay.text = BuildTmpSpriteText(activeSpriteAsset, amountText);
        tmpAmountDisplay.enabled = true;
        ApplyTmpAlpha();
    }

    private void ApplyTmpAlpha()
    {
        if (tmpAmountDisplay == null) return;

        if (!hasOriginalTmpDisplayColor)
        {
            originalTmpDisplayColor = tmpAmountDisplay.color;
            hasOriginalTmpDisplayColor = true;
        }

        Color color = originalTmpDisplayColor;
        color.a *= isWinningPresentation ? yellowBlinkAlpha : 1f;
        tmpAmountDisplay.color = color;
    }

    private static string BuildTmpSpriteText(TMP_SpriteAsset spriteAsset, string formattedAmount)
    {
        if (spriteAsset == null || string.IsNullOrEmpty(formattedAmount)) return string.Empty;

        var builder = new StringBuilder(formattedAmount.Length * 40);
        foreach (char character in formattedAmount)
        {
            if (!spriteAsset.spriteCharacterLookupTable.TryGetValue((uint)character, out TMP_SpriteCharacter spriteCharacter))
                return string.Empty;

            // Name lookup uses the verified character mapping instead of an assumed glyph index.
            builder.Append("<sprite name=\"");
            builder.Append(spriteCharacter.name);
            builder.Append("\" tint=1>");
        }

        return builder.ToString();
    }

    private Sprite GetSprite(char character)
    {
        if (character == '.') return isWinningPresentation ? yellowDecimal : purpleDecimal;
        if (character < '0' || character > '9') return null;

        Sprite[] digits = isWinningPresentation ? yellowDigits : purpleDigits;
        int digitIndex = character - '0';
        return digits != null && digitIndex < digits.Length ? digits[digitIndex] : null;
    }
}
