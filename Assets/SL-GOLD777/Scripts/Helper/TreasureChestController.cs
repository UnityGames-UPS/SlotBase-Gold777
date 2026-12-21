
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public class TreasureChestController : MonoBehaviour
{
    private enum ChestState
    {
        IdleClosed,
        Spinning,
        WinVibration,
        Opening,
        OpenWaitingForNextSpin,
        Closing
    }

    [Header("Animation Frames")]
    [SerializeField] private Sprite[] normalShakeFrames;
    [SerializeField] private Sprite[] strongVibrationFrames;
    [SerializeField] private Sprite[] openingWithJumpFrames;
    [SerializeField] private Sprite[] lidMotionFrames;
    [SerializeField] private Sprite[] closingFrames;

    [Header("Settings")]
    [SerializeField, Min(1f)] private float normalShakeFrameRate = 24f;
    [SerializeField, Min(1f)] private float strongVibrationFrameRate = 30f;
    [SerializeField, Min(1f)] private float openingWithJumpFrameRate = 48f;
    [SerializeField, Min(1f)] private float lidMotionFrameRate = 24f;
    [SerializeField, Min(1f)] private float closingFrameRate = 24f;
    [SerializeField, Min(0f)] private float idleShakeDelay = 3f;

    [Header("Sequence Position Offsets")]
    [SerializeField] private Vector2 normalShakePositionOffset = Vector2.zero;
    [SerializeField] private Vector2 strongVibrationPositionOffset = Vector2.zero;
    [SerializeField] private Vector2 openingPositionOffset = Vector2.zero;

    private Image targetImage;
    private RectTransform targetRectTransform;
    private Vector2 originalAnchoredPosition;
    private Coroutine animationRoutine;
    private ChestState currentState = ChestState.IdleClosed;
    private int playbackVersion;

    private void Awake()
    {
        targetImage = GetComponent<Image>();
        targetRectTransform = targetImage != null ? targetImage.rectTransform : null;
        if (targetRectTransform != null)
            originalAnchoredPosition = targetRectTransform.anchoredPosition;
    }

    private void OnDisable()
    {
        StopCurrentAnimation();
    }

    private void OnDestroy()
    {
        StopCurrentAnimation();
    }

    /// <summary>
    /// Starts occasional closed-chest shake cycles. Repeated initialization is safe:
    /// it never closes an open chest or interrupts active gameplay playback.
    /// </summary>
    internal void InitializeIdleClosed()
    {
        if (currentState == ChestState.OpenWaitingForNextSpin || currentState == ChestState.Closing ||
            currentState == ChestState.Spinning ||
            currentState == ChestState.WinVibration || currentState == ChestState.Opening)
            return;

        if (currentState == ChestState.IdleClosed && animationRoutine != null)
            return;

        ApplySequenceOffset(normalShakePositionOffset);
        SetClosedSprite();
        currentState = ChestState.IdleClosed;
        StartSequence(IdleShakeRoutine);
    }

    /// <summary>Called only after the real spin lifecycle has accepted and started the reels.</summary>
    internal void OnAcceptedSpin()
    {
        if (currentState == ChestState.OpenWaitingForNextSpin)
        {
            currentState = ChestState.Closing;
            ApplySequenceOffset(openingPositionOffset);
            StartSequence(ClosingThenNormalShake);
            return;
        }

        StopCurrentAnimation();
        ApplySequenceOffset(normalShakePositionOffset);
        SetClosedSprite();
        currentState = ChestState.Spinning;
        StartSequence(NormalShakeLoop);
    }

    /// <summary>Called after all reels have stopped and backend-confirmed paylines are available.</summary>
    internal void OnReelsStopped(bool hasConfirmedWinningPayline)
    {
        if (hasConfirmedWinningPayline)
        {
            if (currentState == ChestState.WinVibration || currentState == ChestState.Opening ||
                currentState == ChestState.OpenWaitingForNextSpin)
                return;

            StartSequence(WinSequence);
            return;
        }

        CancelAndReturnToIdle();
    }

    /// <summary>Safely cancels a rejected or interrupted gameplay round and resumes closed idle behavior.</summary>
    internal void CancelAndReturnToIdle()
    {
        StopCurrentAnimation();
        ApplySequenceOffset(normalShakePositionOffset);
        SetClosedSprite();
        currentState = ChestState.IdleClosed;
        StartSequence(IdleShakeRoutine);
    }

    private void SetClosedSprite()
    {
        if (targetImage == null) targetImage = GetComponent<Image>();

        if (normalShakeFrames != null &&
            normalShakeFrames.Length > 0 && targetImage != null)
        {
            targetImage.sprite = normalShakeFrames[0];
        }
    }

    private void ApplySequenceOffset(Vector2 sequenceOffset)
    {
        if (targetRectTransform == null && targetImage != null)
            targetRectTransform = targetImage.rectTransform;

        if (targetRectTransform != null)
            targetRectTransform.anchoredPosition = originalAnchoredPosition + sequenceOffset;
    }

    private void StartSequence(System.Func<int, IEnumerator> sequenceFactory)
    {
        StopCurrentAnimation();
        int version = ++playbackVersion;
        animationRoutine = StartCoroutine(sequenceFactory(version));
    }

    private void StopCurrentAnimation()
    {
        playbackVersion++;
        if (animationRoutine != null)
        {
            StopCoroutine(animationRoutine);
            animationRoutine = null;
        }
    }

    private IEnumerator IdleShakeRoutine(int version)
    {
        while (IsCurrent(version) && currentState == ChestState.IdleClosed)
        {
            yield return PlayFrames(normalShakeFrames, normalShakeFrameRate, version);
            if (!IsCurrent(version) || currentState != ChestState.IdleClosed) yield break;

            if (idleShakeDelay > 0f)
                yield return WaitForDelay(idleShakeDelay, version);
        }
    }

    private IEnumerator NormalShakeLoop(int version)
    {
        if (normalShakeFrames == null ||
            normalShakeFrames.Length == 0)
            yield break;

        while (IsCurrent(version) && currentState == ChestState.Spinning)
        {
            yield return PlayFrames(normalShakeFrames, normalShakeFrameRate, version);
        }
    }

    private IEnumerator WinSequence(int version)
    {
        currentState = ChestState.WinVibration;
        ApplySequenceOffset(strongVibrationPositionOffset);
        yield return PlayFrames(strongVibrationFrames, strongVibrationFrameRate, version);
        if (!IsCurrent(version)) yield break;

        currentState = ChestState.Opening;
        AudioManager.Instance?.PlayTreasureChestOpen();
        ApplySequenceOffset(openingPositionOffset);
        yield return PlayFrames(openingWithJumpFrames, openingWithJumpFrameRate, version);
        if (!IsCurrent(version)) yield break;

        AudioManager.Instance?.NotifyTreasureChestOpeningAnimationComplete();
        currentState = ChestState.OpenWaitingForNextSpin;
        yield return LidMotionLoop(version);
    }

    private IEnumerator LidMotionLoop(int version)
    {
        if (lidMotionFrames == null || lidMotionFrames.Length == 0)
            yield break;

        while (IsCurrent(version) && currentState == ChestState.OpenWaitingForNextSpin)
        {
            yield return PlayFrames(lidMotionFrames, lidMotionFrameRate, version);
        }
    }

    private IEnumerator ClosingThenNormalShake(int version)
    {
        yield return PlayFrames(closingFrames, closingFrameRate, version);
        if (!IsCurrent(version)) yield break;

        ApplySequenceOffset(normalShakePositionOffset);
        SetClosedSprite();
        currentState = ChestState.Spinning;
        yield return NormalShakeLoop(version);
    }

    private IEnumerator WaitForDelay(float duration, int version)
    {
        float elapsed = 0f;
        while (elapsed < duration && IsCurrent(version))
        {
            elapsed += Time.deltaTime;
            yield return null;
        }
    }

    private IEnumerator PlayFrames(Sprite[] frames, float framesPerSecond, int version)
    {
        if (frames == null || frames.Length == 0 || targetImage == null || !IsCurrent(version))
            yield break;

        float frameDuration = 1f / framesPerSecond;
        float elapsedFrameTime = 0f;
        int frameIndex = 0;

        targetImage.sprite = frames[frameIndex];

        while (frameIndex < frames.Length && IsCurrent(version))
        {
            yield return null;
            elapsedFrameTime += Time.deltaTime;

            int framesToAdvance = Mathf.FloorToInt(elapsedFrameTime / frameDuration);
            if (framesToAdvance <= 0)
                continue;

            elapsedFrameTime -= framesToAdvance * frameDuration;
            frameIndex += framesToAdvance;

            if (frameIndex < frames.Length && IsCurrent(version))
                targetImage.sprite = frames[frameIndex];
        }
    }

    private bool IsCurrent(int version)
    {
        return version == playbackVersion;
    }
}
