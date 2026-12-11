using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Runtime-only, looping sprite playback for one winning symbol. One animator owns
/// one clock, so all blocks in a composite BAR always display the same frame.
/// </summary>
public sealed class Gold777WinningSymbolSpriteAnimator : MonoBehaviour
{
    private sealed class TargetBinding
    {
        public GameObject staticVisual;
        public Image overlayImage;
        public bool staticVisualWasActive;
        public bool hasCapturedState;
    }

    private readonly Dictionary<GameObject, TargetBinding> bindings = new Dictionary<GameObject, TargetBinding>();
    private Coroutine playbackRoutine;

    public bool IsPlaying => playbackRoutine != null;

    private void OnDisable()
    {
        StopAndRestore();
    }

    private void OnDestroy()
    {
        StopAndRestore();
        foreach (TargetBinding binding in bindings.Values)
        {
            if (binding.overlayImage != null)
                Destroy(binding.overlayImage.gameObject);
        }

        bindings.Clear();
    }

    /// <summary>
    /// Loops frames over every supplied static visual using a shared timer and index.
    /// Runtime overlays are siblings of the source visuals so hiding a source cannot hide an overlay.
    /// </summary>
    public bool PlayLoop(Sprite[] frames, float framesPerSecond, IReadOnlyList<GameObject> staticVisuals)
    {
        return BeginPlayback(frames, framesPerSecond, staticVisuals, true);
    }

    /// <summary>
    /// Plays every assigned frame exactly once, then restores every original static visual.
    /// All targets in a composite BAR still share one frame timer and index.
    /// </summary>
    public bool PlayOnce(Sprite[] frames, float framesPerSecond, IReadOnlyList<GameObject> staticVisuals)
    {
        return BeginPlayback(frames, framesPerSecond, staticVisuals, false);
    }

    private bool BeginPlayback(Sprite[] frames, float framesPerSecond, IReadOnlyList<GameObject> staticVisuals, bool loop)
    {
        if (frames == null || frames.Length == 0 || staticVisuals == null || staticVisuals.Count == 0)
            return false;

        StopAndRestore();

        int validTargetCount = 0;
        for (int index = 0; index < staticVisuals.Count; index++)
        {
            GameObject staticVisual = staticVisuals[index];
            if (staticVisual == null) continue;

            TargetBinding binding = GetOrCreateBinding(staticVisual);
            if (binding == null || binding.overlayImage == null) continue;

            binding.staticVisualWasActive = staticVisual.activeSelf;
            binding.hasCapturedState = true;
            staticVisual.SetActive(false);
            binding.overlayImage.sprite = frames[0];
            binding.overlayImage.gameObject.SetActive(true);
            validTargetCount++;
        }

        if (validTargetCount == 0)
            return false;

        float safeFramesPerSecond = Mathf.Max(1f, framesPerSecond);
        playbackRoutine = StartCoroutine(loop
            ? PlayFramesLoop(frames, safeFramesPerSecond)
            : PlayFramesOnce(frames, safeFramesPerSecond));
        return true;
    }

    public void StopAndRestore()
    {
        if (playbackRoutine != null)
        {
            StopCoroutine(playbackRoutine);
            playbackRoutine = null;
        }

        RestoreStaticVisuals();
    }

    private IEnumerator PlayFramesLoop(Sprite[] frames, float framesPerSecond)
    {
        float frameDuration = 1f / framesPerSecond;
        float elapsedFrameTime = 0f;
        int frameIndex = 0;

        while (true)
        {
            yield return null;
            elapsedFrameTime += Time.deltaTime;

            int framesToAdvance = Mathf.FloorToInt(elapsedFrameTime / frameDuration);
            if (framesToAdvance <= 0)
                continue;

            elapsedFrameTime -= framesToAdvance * frameDuration;
            frameIndex = (frameIndex + framesToAdvance) % frames.Length;
            ApplyFrame(frames[frameIndex]);
        }
    }

    private IEnumerator PlayFramesOnce(Sprite[] frames, float framesPerSecond)
    {
        float frameDuration = 1f / framesPerSecond;
        float elapsedFrameTime = 0f;
        int frameIndex = 0;

        // Frame zero is applied before this coroutine starts. Advancing beyond the
        // final index only happens after that final frame has had its own duration.
        while (frameIndex < frames.Length)
        {
            yield return null;
            elapsedFrameTime += Time.deltaTime;

            while (elapsedFrameTime >= frameDuration && frameIndex < frames.Length)
            {
                elapsedFrameTime -= frameDuration;
                frameIndex++;
                if (frameIndex < frames.Length)
                    ApplyFrame(frames[frameIndex]);
            }
        }

        playbackRoutine = null;
        RestoreStaticVisuals();
    }

    private void RestoreStaticVisuals()
    {
        foreach (TargetBinding binding in bindings.Values)
        {
            if (binding.hasCapturedState && binding.staticVisual != null)
                binding.staticVisual.SetActive(binding.staticVisualWasActive);

            if (binding.overlayImage != null)
            {
                binding.overlayImage.sprite = null;
                binding.overlayImage.gameObject.SetActive(false);
            }

            binding.staticVisualWasActive = false;
            binding.hasCapturedState = false;
        }
    }

    private TargetBinding GetOrCreateBinding(GameObject staticVisual)
    {
        if (bindings.TryGetValue(staticVisual, out TargetBinding existing) && existing != null)
            return existing;

        RectTransform sourceRect = staticVisual.GetComponent<RectTransform>();
        if (sourceRect == null || sourceRect.parent == null)
            return null;

        GameObject overlayObject = new GameObject(
            staticVisual.name + "__Gold777WinningFrames",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        RectTransform overlayRect = overlayObject.GetComponent<RectTransform>();
        overlayRect.SetParent(sourceRect.parent, false);
        overlayRect.anchorMin = sourceRect.anchorMin;
        overlayRect.anchorMax = sourceRect.anchorMax;
        overlayRect.pivot = sourceRect.pivot;
        overlayRect.sizeDelta = sourceRect.sizeDelta;
        overlayRect.anchoredPosition = sourceRect.anchoredPosition;
        overlayRect.localRotation = sourceRect.localRotation;
        overlayRect.localScale = sourceRect.localScale;
        overlayRect.SetSiblingIndex(Mathf.Min(sourceRect.GetSiblingIndex() + 1, overlayRect.parent.childCount - 1));

        Image overlayImage = overlayObject.GetComponent<Image>();
        CopyImageSettings(GetSourceImage(staticVisual), overlayImage);
        overlayImage.raycastTarget = false;
        overlayImage.color = Color.white;
        overlayObject.SetActive(false);

        var binding = new TargetBinding
        {
            staticVisual = staticVisual,
            overlayImage = overlayImage
        };
        bindings.Add(staticVisual, binding);
        return binding;
    }

    private static Image GetSourceImage(GameObject staticVisual)
    {
        Image rootImage = staticVisual.GetComponent<Image>();
        if (rootImage != null && rootImage.sprite != null)
            return rootImage;

        Image[] childImages = staticVisual.GetComponentsInChildren<Image>(true);
        return childImages.Length > 0 ? childImages[0] : rootImage;
    }

    private static void CopyImageSettings(Image source, Image destination)
    {
        if (source == null || destination == null) return;

        destination.type = source.type;
        destination.preserveAspect = source.preserveAspect;
        destination.fillCenter = source.fillCenter;
        destination.fillMethod = source.fillMethod;
        destination.fillAmount = source.fillAmount;
        destination.fillClockwise = source.fillClockwise;
        destination.fillOrigin = source.fillOrigin;
        destination.pixelsPerUnitMultiplier = source.pixelsPerUnitMultiplier;
        destination.maskable = source.maskable;
    }

    private void ApplyFrame(Sprite frame)
    {
        foreach (TargetBinding binding in bindings.Values)
        {
            if (binding.overlayImage != null && binding.overlayImage.gameObject.activeSelf)
                binding.overlayImage.sprite = frame;
        }
    }
}
