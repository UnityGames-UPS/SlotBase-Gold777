using Spine;
using Spine.Unity;
using UnityEngine;

/// <summary>
/// Owns the Gold 777 Lady's presentation-only Spine animation state.
/// Gameplay informs this component when an accepted spin starts and when the
/// first backend-confirmed winning line becomes visible; it does not calculate
/// outcomes or inspect backend data.
/// </summary>
[DisallowMultipleComponent]
public sealed class Gold777LadyAnimationController : MonoBehaviour
{
    private const string IdleAnimationName = "idle";
    private const string HairActionAnimationName = "hair_action";

    [Header("Gold 777 Lady Spine")]
    [SerializeField] private SkeletonGraphic skeletonGraphic;

    private void Awake()
    {
        if (skeletonGraphic == null)
        {
            skeletonGraphic = GetComponent<SkeletonGraphic>();
        }
    }

    private void Start()
    {
        PlayIdle();
    }

    /// <summary>Plays the Lady idle animation continuously, without restarting it when already active.</summary>
    internal void PlayIdle()
    {
        PlayLoopingAnimation(IdleAnimationName);
    }

    /// <summary>Plays the Lady hair action continuously, without restarting an active hair-action loop.</summary>
    internal void PlayHairAction()
    {
        PlayLoopingAnimation(HairActionAnimationName);
    }

    private void PlayLoopingAnimation(string animationName)
    {
        if (skeletonGraphic == null)
        {
            Debug.LogWarning("[Gold777 Lady] SkeletonGraphic is not assigned; animation request was ignored.", this);
            return;
        }

        Spine.AnimationState animationState = skeletonGraphic.AnimationState;
        if (animationState == null || skeletonGraphic.SkeletonDataAsset == null)
        {
            Debug.LogWarning("[Gold777 Lady] Spine animation state is unavailable; animation request was ignored.", this);
            return;
        }

        Spine.Animation animation = skeletonGraphic.SkeletonDataAsset.GetSkeletonData(false)?.FindAnimation(animationName);
        if (animation == null)
        {
            Debug.LogWarning($"[Gold777 Lady] Required Spine animation '{animationName}' was not found.", this);
            return;
        }

        TrackEntry currentEntry = animationState.GetCurrent(0);
        if (currentEntry?.Animation != null &&
            string.Equals(currentEntry.Animation.Name, animationName, System.StringComparison.Ordinal) &&
            currentEntry.Loop)
        {
            return;
        }

        // SetAnimation uses the SkeletonDataAsset's existing default mix. Do not queue idle
        // after hair_action: the next accepted spin explicitly restores the idle loop.
        animationState.SetAnimation(0, animation, true);
    }
}
