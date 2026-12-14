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
    private readonly Vector3[] layoutWorldCorners = new Vector3[4];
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
    internal bool PlayLoop(Sprite[] frames, float framesPerSecond, IReadOnlyList<GameObject> staticVisuals)
    {
        return BeginPlayback(frames, framesPerSecond, staticVisuals, true);
    }

    /// <summary>
    /// Plays every assigned frame exactly once, then restores every original static visual.
    /// All targets in a composite BAR still share one frame timer and index.
    /// </summary>
    internal bool PlayOnce(
        Sprite[] frames,
        float framesPerSecond,
        IReadOnlyList<GameObject> staticVisuals,
        bool useBackgroundBarBounds = false)
    {
        return BeginPlayback(frames, framesPerSecond, staticVisuals, false, useBackgroundBarBounds);
    }

    private bool BeginPlayback(
        Sprite[] frames,
        float framesPerSecond,
        IReadOnlyList<GameObject> staticVisuals,
        bool loop,
        bool useBackgroundBarBounds = false)
    {
        if (frames == null || frames.Length == 0 || staticVisuals == null || staticVisuals.Count == 0)
            return false;

        StopAndRestore();

        int validTargetCount = 0;
        for (int index = 0; index < staticVisuals.Count; index++)
        {
            GameObject staticVisual = staticVisuals[index];
            if (staticVisual == null) continue;

            TargetBinding binding = GetOrCreateBinding(staticVisual, useBackgroundBarBounds);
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

    internal void StopAndRestore()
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

    private TargetBinding GetOrCreateBinding(GameObject staticVisual, bool useBackgroundBarBounds)
    {
        if (bindings.TryGetValue(staticVisual, out TargetBinding existing) && existing != null)
        {
            ConfigureOverlayLayout(staticVisual, existing.overlayImage != null ? existing.overlayImage.rectTransform : null, useBackgroundBarBounds);
            return existing;
        }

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
        ConfigureOverlayLayout(staticVisual, overlayRect, useBackgroundBarBounds);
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

    private void ConfigureOverlayLayout(GameObject staticVisual, RectTransform overlayRect, bool useBackgroundBarBounds)
    {
        if (staticVisual == null || overlayRect == null) return;

        RectTransform sourceRect = staticVisual.GetComponent<RectTransform>();
        if (sourceRect == null || overlayRect.parent == null) return;

        RectTransform backgroundRect = null;
        if (useBackgroundBarBounds)
        {
            Transform background = staticVisual.transform.Find("Background_bar");
            backgroundRect = background as RectTransform;
        }

        if (backgroundRect == null)
        {
            CopyRootLayout(sourceRect, overlayRect);
            return;
        }

        RectTransform overlayParent = overlayRect.parent as RectTransform;
        if (overlayParent == null)
        {
            CopyRootLayout(sourceRect, overlayRect);
            return;
        }

        backgroundRect.GetWorldCorners(layoutWorldCorners);
        Vector3 bottomLeft = overlayParent.InverseTransformPoint(layoutWorldCorners[0]);
        Vector3 topLeft = overlayParent.InverseTransformPoint(layoutWorldCorners[1]);
        Vector3 topRight = overlayParent.InverseTransformPoint(layoutWorldCorners[2]);
        Vector3 bottomRight = overlayParent.InverseTransformPoint(layoutWorldCorners[3]);

        Vector3 center = (bottomLeft + topLeft + topRight + bottomRight) * 0.25f;
        Vector2 size = new Vector2(
            Vector3.Distance(bottomLeft, bottomRight),
            Vector3.Distance(bottomLeft, topLeft));

        // This layout path is requested only for the Triple BAR composite. Grow the
        // runtime frame overlay around the Background_bar centre without changing
        // any static BAR layout or other symbol animation path.
        if (useBackgroundBarBounds)
            size *= 1.20f;

        if (size.x <= 0f || size.y <= 0f)
        {
            CopyRootLayout(sourceRect, overlayRect);
            return;
        }

        overlayRect.anchorMin = new Vector2(0.5f, 0.5f);
        overlayRect.anchorMax = new Vector2(0.5f, 0.5f);
        overlayRect.pivot = new Vector2(0.5f, 0.5f);
        overlayRect.sizeDelta = size;
        overlayRect.anchoredPosition = (Vector2)center - overlayParent.rect.center;
        overlayRect.localRotation = Quaternion.Inverse(overlayParent.rotation) * backgroundRect.rotation;
        overlayRect.localScale = Vector3.one;
    }

    private static void CopyRootLayout(RectTransform sourceRect, RectTransform overlayRect)
    {
        overlayRect.anchorMin = sourceRect.anchorMin;
        overlayRect.anchorMax = sourceRect.anchorMax;
        overlayRect.pivot = sourceRect.pivot;
        overlayRect.sizeDelta = sourceRect.sizeDelta;
        overlayRect.anchoredPosition = sourceRect.anchoredPosition;
        overlayRect.localRotation = sourceRect.localRotation;
        overlayRect.localScale = sourceRect.localScale;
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
