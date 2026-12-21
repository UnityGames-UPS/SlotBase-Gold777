using UnityEngine;
using System.Collections;

public class AudioManager : MonoBehaviour
{
    internal static AudioManager Instance ;

    private void Awake()
    {
        Instance = this;

        _musicEnabled = PlayerPrefs.GetInt(PrefKeyMusic, 1) == 1;
        _sfxEnabled   = PlayerPrefs.GetInt(PrefKeysfx,   1) == 1;
        _musicVolume  = PlayerPrefs.GetFloat(PrefKeyMusicVol, 0.5f);
        _sfxVolume    = PlayerPrefs.GetFloat(PrefKeySfxVol,   1.0f);

        ApplyMusicVolume();
        ApplySfxVolume();
    }

    private const string PrefKeyMusic    = "audio_music_enabled";
    private const string PrefKeysfx      = "audio_sfx_enabled";
    private const string PrefKeyMusicVol = "audio_music_volume";
    private const string PrefKeySfxVol   = "audio_sfx_volume";

    [Header("Audio Sources")]
    [SerializeField] private AudioSource bgMusicSource;
    [SerializeField] private AudioSource uiSource;
    [SerializeField] private AudioSource reserveSource;
    [SerializeField] private AudioSource primaryButtonSource;

    [Header("Audio Clips")]
    [SerializeField] private AudioClip clipGameMainBg;
    [SerializeField] private AudioClip clipBetPlusMinus;
    [SerializeField] private AudioClip clipMaxBetReached;
    [SerializeField] private AudioClip clipPrimaryActionButton;
    [SerializeField] private AudioClip clipGeneralButtonClick;
    [SerializeField] private AudioClip clipPopupOpenClose;
    [SerializeField] private AudioClip clipResultPopupOpen;
    [SerializeField] private AudioClip clipAutoplayPanelOpen;
    [SerializeField] private AudioClip clipReelSpin;
    [SerializeField] private AudioClip clipReelStop;
    [SerializeField] private AudioClip clipTurboButtonClick;
    [SerializeField] private AudioClip clipTreasureChestOpen;
    [SerializeField] private AudioClip clipBigWin;
    [SerializeField] private AudioClip clipWinResult;
    [SerializeField] private AudioClip clipNoWinResult;
    [SerializeField] private AudioClip clipPaylineHighlight;

    private bool _musicEnabled = true;
    private bool _sfxEnabled   = true;
    private float _musicVolume = 0.5f;
    private float _sfxVolume   = 1.0f;
    private Coroutine pendingPaylineHighlightRoutine;
    private int paylineHighlightRequestVersion;
    private int treasureChestOpenPlaybackVersion;
    private float treasureChestOpenPlaybackEndTime;
    private bool treasureChestOpeningAnimationCompleted;
    private int reelSpinPlaybackGeneration;
    private bool reelSpinLoopActive;
    private AudioSource reelSpinSource;

    internal bool MusicEnabled => _musicEnabled;
    internal bool SfxEnabled   => _sfxEnabled;
    internal float MusicVolume => _musicVolume;
    internal float SfxVolume   => _sfxVolume;
    internal bool IsTreasureChestOpeningComplete =>
        treasureChestOpenPlaybackVersion > 0 &&
        treasureChestOpeningAnimationCompleted &&
        Time.realtimeSinceStartup >= treasureChestOpenPlaybackEndTime;

    internal AudioClip ClipTurboButtonClick => clipTurboButtonClick;
    internal AudioClip ClipResultPopupOpen => clipResultPopupOpen;

    internal void SetMusicEnabled(bool on)
    {
        _musicEnabled = on;
        PlayerPrefs.SetInt(PrefKeyMusic, on ? 1 : 0);
        PlayerPrefs.Save();
        ApplyMusicVolume();
    }

    internal void SetSfxEnabled(bool on)
    {
        _sfxEnabled = on;
        PlayerPrefs.SetInt(PrefKeysfx, on ? 1 : 0);
        PlayerPrefs.Save();
        ApplySfxVolume();
    }

    internal void SetMusicVolume(float volume)
    {
        _musicVolume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(PrefKeyMusicVol, _musicVolume);
        PlayerPrefs.Save();
        ApplyMusicVolume();
    }

    internal void SetSfxVolume(float volume)
    {
        _sfxVolume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(PrefKeySfxVol, _sfxVolume);
        PlayerPrefs.Save();
        ApplySfxVolume();
    }

    private void ApplyMusicVolume()
    {
        if (bgMusicSource == null) return;
        bgMusicSource.volume = _musicEnabled ? _musicVolume : 0f;
    }

    private void ApplySfxVolume()
    {
        float v = _sfxEnabled ? _sfxVolume : 0f;
        if (uiSource            != null) uiSource.volume            = v;
        if (reserveSource       != null) reserveSource.volume       = v;
        if (primaryButtonSource != null) primaryButtonSource.volume = v;
    }

    private void PlayUISound(AudioClip clip)
    {
        if (!_sfxEnabled || clip == null) return;

        if (uiSource != null && !uiSource.isPlaying)
        {
            uiSource.PlayOneShot(clip);
        }
        else if (reserveSource != null)
        {
            reserveSource.PlayOneShot(clip);
        }
        else if (uiSource != null)
        {
            uiSource.PlayOneShot(clip);
        }
    }

    private void PlayLoop(AudioSource source, AudioClip clip)
    {
        if (source == null || clip == null) return;
        source.clip   = clip;
        source.loop   = true;
        source.volume = (source == bgMusicSource) ? (_musicEnabled ? _musicVolume : 0f) : (_sfxEnabled ? _sfxVolume : 0f);
        source.Play();
    }

    private void StopSource(AudioSource source)
    {
        if (source == null) return;
        source.Stop();
        source.loop = false;
    }

    internal void PlayBgMusic()
    {
        if (bgMusicSource == null || clipGameMainBg == null) return;
        if (bgMusicSource.isPlaying && bgMusicSource.clip == clipGameMainBg) return;

        bgMusicSource.clip   = clipGameMainBg;
        bgMusicSource.loop   = true;
        bgMusicSource.volume = _musicEnabled ? _musicVolume : 0f;
        bgMusicSource.Play();
    }

    internal void StopBgMusic()
    {
        StopSource(bgMusicSource);
    }

    internal void PlayBetPlusMinus()
    {
        PlayUISound(clipBetPlusMinus);
    }

    internal void PlayBetPlus()  => PlayBetPlusMinus();

    internal void PlayMaxBetReached()
    {
        PlayUISound(clipMaxBetReached);
    }

    internal void PlayResultPopupOpen()
    {
        PlayUISound(clipResultPopupOpen != null ? clipResultPopupOpen : clipPopupOpenClose);
    }

    internal void PlayPrimaryActionButton()
    {
        if (!_sfxEnabled) return;
        AudioClip clip = clipPrimaryActionButton != null ? clipPrimaryActionButton : clipGeneralButtonClick;
        if (clip == null) return;

        if (primaryButtonSource != null)
        {
            primaryButtonSource.PlayOneShot(clip);
        }
        else
        {
            PlayUISound(clip);
        }
    }

    internal void PlaySpinStart()    => PlayPrimaryActionButton();
    internal void PlaySpinStop()     => PlayPrimaryActionButton();
    internal void PlayTakeButton()   => PlayPrimaryActionButton();
    internal void PlayAutoplayStop() => PlayPrimaryActionButton();

    internal void PlayButton()
    {
        PlayUISound(clipGeneralButtonClick);
    }

    internal void PlayPopupOpenClose()
    {
        PlayUISound(clipPopupOpenClose != null ? clipPopupOpenClose : clipGeneralButtonClick);
    }

    internal void PlayPopupClose() => PlayPopupOpenClose();
    internal void PlayPopupOpen()  => PlayPopupOpenClose();

    internal void PlayAutoplayPanelOpen()
    {
        PlayUISound(clipAutoplayPanelOpen != null ? clipAutoplayPanelOpen : clipPopupOpenClose);
    }

    internal void PlayReelStop()
    {
        PlayUISound(clipReelStop);
    }

    internal int PlayReelSpin()
    {
        reelSpinPlaybackGeneration++;

        if (reelSpinLoopActive && reelSpinSource != null && reelSpinSource.clip == clipReelSpin)
        {
            StopSource(reelSpinSource);
        }

        reelSpinLoopActive = false;
        reelSpinSource = null;

        if (!_sfxEnabled || clipReelSpin == null) return reelSpinPlaybackGeneration;

        AudioSource targetSource = uiSource != null ? uiSource : reserveSource;
        if (targetSource == null) return reelSpinPlaybackGeneration;

        PlayLoop(targetSource, clipReelSpin);
        reelSpinSource = targetSource;
        reelSpinLoopActive = true;
        return reelSpinPlaybackGeneration;
    }

    internal void StopReelSpin(int playbackGeneration)
    {
        if (playbackGeneration != reelSpinPlaybackGeneration || !reelSpinLoopActive) return;

        if (reelSpinSource != null && reelSpinSource.clip == clipReelSpin)
        {
            StopSource(reelSpinSource);
        }

        reelSpinLoopActive = false;
        reelSpinSource = null;
    }

    internal void PlayTurboButtonClick()
    {
        PlayUISound(clipTurboButtonClick != null ? clipTurboButtonClick : clipGeneralButtonClick);
    }

    internal void PlayTurboBtnClick() => PlayTurboButtonClick();

    internal void PlayTreasureChestOpen()
    {
        treasureChestOpenPlaybackVersion++;

        AudioSource targetSource = uiSource != null && !uiSource.isPlaying
            ? uiSource
            : reserveSource != null
                ? reserveSource
                : uiSource;
        float sourcePitch = targetSource != null ? Mathf.Abs(targetSource.pitch) : 1f;
        treasureChestOpenPlaybackEndTime = _sfxEnabled && clipTreasureChestOpen != null
            ? Time.realtimeSinceStartup + (clipTreasureChestOpen.length / Mathf.Max(0.01f, sourcePitch))
            : Time.realtimeSinceStartup;

        PlayUISound(clipTreasureChestOpen);
    }

    internal void QueuePaylineHighlightAfterTreasureChestOpen()
    {
        CancelPendingPaylineHighlight();

        int requestVersion = paylineHighlightRequestVersion;
        int requiredChestOpenPlaybackVersion = treasureChestOpenPlaybackVersion > 0
            ? treasureChestOpenPlaybackVersion
            : 1;
        pendingPaylineHighlightRoutine = StartCoroutine(
            PlayPaylineHighlightAfterTreasureChestOpen(requestVersion, requiredChestOpenPlaybackVersion));
    }

    internal void BeginPaylineHighlightCycle()
    {
        CancelPendingPaylineHighlight();
        treasureChestOpenPlaybackVersion = 0;
        treasureChestOpenPlaybackEndTime = Time.realtimeSinceStartup;
        treasureChestOpeningAnimationCompleted = false;
    }

    internal void NotifyTreasureChestOpeningAnimationComplete()
    {
        treasureChestOpeningAnimationCompleted = true;
    }

    internal void CancelPendingPaylineHighlight()
    {
        paylineHighlightRequestVersion++;
        if (pendingPaylineHighlightRoutine != null)
        {
            StopCoroutine(pendingPaylineHighlightRoutine);
            pendingPaylineHighlightRoutine = null;
        }
    }

    private IEnumerator PlayPaylineHighlightAfterTreasureChestOpen(int requestVersion, int requiredChestOpenPlaybackVersion)
    {
        while (requestVersion == paylineHighlightRequestVersion &&
               (treasureChestOpenPlaybackVersion < requiredChestOpenPlaybackVersion ||
                !treasureChestOpeningAnimationCompleted))
        {
            yield return null;
        }

        while (requestVersion == paylineHighlightRequestVersion &&
               Time.realtimeSinceStartup < treasureChestOpenPlaybackEndTime)
        {
            yield return null;
        }

        if (requestVersion != paylineHighlightRequestVersion)
            yield break;

        pendingPaylineHighlightRoutine = null;
        PlayPaylineHighlight();
    }

    internal void PlayBigWin()
    {
        PlayUISound(clipBigWin);
    }

    internal void PlayWinResult()
    {
        PlayUISound(clipWinResult);
    }

    internal void PlayNoWinResult()
    {
        PlayUISound(clipNoWinResult);
    }

    internal bool PlayPaylineHighlight()
    {
        if (!_sfxEnabled || clipPaylineHighlight == null) return false;
        if (uiSource == null && reserveSource == null) return false;

        PlayUISound(clipPaylineHighlight);
        return true;
    }

    private bool isForceMuted = false;

    internal void SetMuteAll(bool forceMute)
    {
        if (forceMute == isForceMuted) return;
        isForceMuted = forceMute;

        AudioListener.volume = forceMute ? 0f : 1f;
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        SetMuteAll(!hasFocus);
    }

    private void OnApplicationPause(bool isPaused)
    {
        SetMuteAll(isPaused);
    }
}
