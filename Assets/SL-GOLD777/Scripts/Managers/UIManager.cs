using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;
using System.Collections;
using System.Globalization;

public class UIManager : MonoBehaviour
{
    private const int Gold777PaylineCount = 3;

    [Header("References")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private PopupManager popupManager;
    [SerializeField] private JSFunctCalls jsFunctCalls;

    [Header("Loading & Intro")]
    [SerializeField] private GameObject gameScreen;

    [Header("Bet Controls")]
    [SerializeField] private TMP_Text betAmountText;
    [SerializeField] private Button betPlusButton;
    [SerializeField] private Button betMinusButton;

    [Header("Gold 777 Betting UI")]
    [Tooltip("Optional sprite-based replacements for the three TMP payline amounts, ordered top, middle, bottom.")]
    [SerializeField] private PayBoxDigitDisplay[] goldBetBoxDigitDisplays = new PayBoxDigitDisplay[Gold777PaylineCount];
    [SerializeField] private TMP_Text goldBetBox1Text;
    [SerializeField] private TMP_Text goldBetBox2Text;
    [SerializeField] private TMP_Text goldBetBox3Text;
    [SerializeField] private Button maximumBetButton;

    [Header("Balance & Win")]
    [SerializeField] private TMP_Text balanceText;
    [SerializeField] private TMP_Text winAmountText;
    [SerializeField] private GameObject winTextObject;
    [SerializeField] private GameObject goodLuckObject;

    [Header("Spin Button")]
    [SerializeField] private Button spinButton;
    [SerializeField] private Button stopButton;

    [Header("Auto Play Stop Control")]
    [SerializeField] private Button autoSpinStopButton;
    [SerializeField] private TMP_Text autoSpinRemainingText;

    [Header("Auto Play Panel")]
    [SerializeField] private GameObject autoPlayPanel;
    [SerializeField] private RectTransform autoPlayPanelRect;
    [SerializeField] private Button autoPlayCloseButton;
    [Header("Auto Play Selection Buttons")]
    [SerializeField] private Button autoPlay10Button;
    [SerializeField] private Button autoPlay50Button;
    [SerializeField] private Button autoPlay100Button;
    [SerializeField] private Button autoPlay200Button;
    [SerializeField] private Button autoPlay500Button;
    [SerializeField] private Button autoPlayInfiniteButton;

    [Header("Settings Panel")]
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private RectTransform settingsPanelRect;
    [SerializeField] private Button settingsOpenButton;
    [SerializeField] private Button settingsCloseButton;
    [SerializeField] private Button settingsBgCloseButton;
    [SerializeField] private Button gameQuitButton;

    [Header("Speed Buttons (Three-Layer Toggle)")]
    [SerializeField] private Button normalSpeedButton;
    [SerializeField] private Button turboSpeedButton;
    [SerializeField] private Button quickSpeedButton;

    [Header("Sound Panel")]
    [SerializeField] private GameObject soundPanel;
    [SerializeField] private RectTransform soundPanelRect;
    [SerializeField] private Slider musicSlider;
    [SerializeField] private Slider sfxSlider;
    [SerializeField] private Button soundPanelCloseButton;
    [SerializeField] private Button soundPanelOpenButton;

    [Header("Game Rules Panel")]
    [SerializeField] private GameObject gameRulesPanel;
    [SerializeField] private RectTransform gameRulesPanelRect;
    [SerializeField] private Button gameRulesOpenButton;
    [SerializeField] private Button gameRulesBackButton;

    [Header("Guide Panel")]
    [SerializeField] private GameObject guidePanel;
    [SerializeField] private RectTransform guidePanelRect;
    [SerializeField] private Button guideOpenButton;
    [SerializeField] private Button guideBackButton;

    [Header("Game Rules Dynamic Texts")]
    [SerializeField] private TMP_Text totalLineCountText;
    [SerializeField] private TextMeshProUGUI infoMixedGreenBluePinkSevensPayoutText;
    [SerializeField] private TextMeshProUGUI infoPinkSevenPayoutText;
    [SerializeField] private TextMeshProUGUI infoBlueSevenPayoutText;
    [SerializeField] private TextMeshProUGUI infoGreenSevenPayoutText;
    [SerializeField] private TextMeshProUGUI infoMixedSevensPayoutText;
    [SerializeField] private TextMeshProUGUI infoDoubleBarPayoutText;
    [SerializeField] private TextMeshProUGUI infoTripleBarPayoutText;
    [SerializeField] private TextMeshProUGUI infoSingleDoubleTripleBarPayoutText;
    [SerializeField] private TextMeshProUGUI infoMixedBarsAndSevensPayoutText;
    [SerializeField] private TextMeshProUGUI infoSingleBarPayoutText;
    [SerializeField] private TextMeshProUGUI infoAnyBarsPayoutText;
    [SerializeField] private TextMeshProUGUI infoSevenDoubleBarPayoutText;
    [SerializeField] private TextMeshProUGUI infoSevenSingleBarPayoutText;
    [SerializeField] private TextMeshProUGUI infoSevenTripleBarPayoutText;
    [SerializeField] private TextMeshProUGUI infoBlankPayoutText;


    [Header("Ping Display")]
    [SerializeField] private TMP_Text pingText;

    [Header("Platform Jackpot")]
    [SerializeField] private TMP_Text grandJackpotText;
    [SerializeField] private TMP_Text majorJackpotText;
    [SerializeField] private TMP_Text minorJackpotText;
    [SerializeField] private TMP_Text miniJackpotText;

    [Header("Expand-Shrink Controls")]
    [SerializeField] private Button expandButton;
    [SerializeField] private Button shrinkButton;

    private bool isExpanded = false;
    private bool isSettingsPanelOpen = false;

    private Tween balanceTween;
    private Tween winTween;

    [SerializeField] private float rapidStopCooldown = 1f;
    private float lastRapidStopTime = -99f;

    [Header("UI State")]
    private double currentWinDisplayValue = 0;



    private void Awake()
    {
        if (jsFunctCalls != null)
        {
            jsFunctCalls.RegisterVisibilityListener(gameObject.name);
        }
    }



    public void OnFocusChanged(string value)
    {
        bool focused = value == "1";
        AudioManager.Instance?.SetMuteAll(!focused);
        if (gameManager != null && gameManager.socketManager != null)
        {
            gameManager.socketManager.HandleFocusChange(focused);
        }
    }

    private void Start()
    {
        SetupButtons();
        SetupAutoPlayPanel();
        SetupSettingsPanel();
        SetupGameRulesPanel();
        SetupGuidePanel();

        InitializeExpandShrink();

        InitializeUI();
        StartCoroutine(WaitForInitialization());
        RegisterFullscreenListener();
    }

    private void InitializeUI()
    {
        if (soundPanel) soundPanel.SetActive(false);
        SetGameObjectActive(autoPlayPanel, false);
        if (autoPlayPanelRect) autoPlayPanelRect.anchoredPosition = new Vector2(autoPlayPanelRect.anchoredPosition.x, -600f);
        SetButtonActive(autoSpinStopButton, false);

        SetSpinStopButtonStates(isSpinningState: false, isInteractable: true);
        UpdateSpeedButtonsVisibility(gameManager.currentSpinSpeed);

        isSettingsPanelOpen = false;
        SetGameObjectActive(settingsPanel, false);
        if (gameRulesPanel) gameRulesPanel.SetActive(false);
        if (guidePanel) guidePanel.SetActive(false);
        UpdatePingDisplay("-- ms");
    }

    #region Loading & Intro Sequence

    private IEnumerator WaitForInitialization()
    {
        float initializationTimeout = 20f;
        float timer = 0f;
        while (!gameManager.isInitialized && !gameManager.initializationFailed && timer < initializationTimeout)
        {
            timer += Time.deltaTime;
            yield return null;
        }

        if (gameManager.initializationFailed || !gameManager.isInitialized)
        {
            if (gameManager.socketManager != null)
            {
                gameManager.socketManager.SetRaycastBlocker(false);
            }

            if (popupManager != null)
            {
                string errorMsg = gameManager.initializationFailed ? "Game failed to initialize." : "Initialization timed out. Please check your connection.";
                popupManager.ShowErrorPopup("Connection Error", errorMsg, true);
            }
        }
        else
        {
            AudioManager.Instance?.PlayBgMusic();
        }
    }

    #endregion

    #region UI Synchronization Helpers

    private void SetTMPText(TMP_Text text, string content)
    {
        if (text) text.text = content;
    }

    private void SetGameObjectActive(GameObject obj, bool active)
    {
        if (obj) obj.SetActive(active);
    }

    private void SetButtonInteractable(Button button, bool interactable)
    {
        if (button) button.interactable = interactable;
    }

    private void SetButtonActive(Button button, bool active)
    {
        if (button) button.gameObject.SetActive(active);
    }

    #endregion

    #region Button Setup

    private void SetupButtons()
    {
        if (betPlusButton) betPlusButton.onClick.AddListener(() => gameManager.IncreaseBet());
        if (betMinusButton) betMinusButton.onClick.AddListener(() => gameManager.DecreaseBet());
        if (maximumBetButton) maximumBetButton.onClick.AddListener(() => gameManager.SetMaximumBet());

        if (spinButton)
        {
            var holdHandler = spinButton.GetComponent<SpinButtonHoldHandler>();
            if (holdHandler != null)
            {
                holdHandler.OnClick.AddListener(OnSpinButtonPressed);
                holdHandler.OnHoldThreeSeconds.AddListener(OnSpinButtonHeld);
            }
            else
            {
                spinButton.onClick.AddListener(OnSpinButtonPressed);
            }
        }
        if (stopButton) stopButton.onClick.AddListener(OnStopButtonPressed);

        if (autoSpinStopButton)
        {
            autoSpinStopButton.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlayAutoplayStop();
                gameManager.StopAutoPlay();
            });
        }
        if (autoPlayCloseButton) autoPlayCloseButton.onClick.AddListener(CloseAutoPlayPanel);

        if (gameQuitButton) gameQuitButton.onClick.AddListener(OnExitButtonPressed);

        if (expandButton) expandButton.onClick.AddListener(() => { AudioManager.Instance?.PlayButton(); OnExpand(); });
        if (shrinkButton) shrinkButton.onClick.AddListener(() => { AudioManager.Instance?.PlayButton(); OnShrink(); });

        if (normalSpeedButton) normalSpeedButton.onClick.AddListener(() => { AudioManager.Instance?.PlayTurboButtonClick(); SetSpeedMode(SpinSpeed.Turbo); });
        if (turboSpeedButton) turboSpeedButton.onClick.AddListener(() => { AudioManager.Instance?.PlayTurboButtonClick(); SetSpeedMode(SpinSpeed.QuickSpin); });
        if (quickSpeedButton) quickSpeedButton.onClick.AddListener(() => { AudioManager.Instance?.PlayTurboButtonClick(); SetSpeedMode(SpinSpeed.Normal); });
    }

    private void SetupAutoPlayPanel()
    {
        if (autoPlay10Button) autoPlay10Button.onClick.AddListener(() => { AudioManager.Instance?.PlayButton(); StartAutoplayWithRounds(10); });
        if (autoPlay50Button) autoPlay50Button.onClick.AddListener(() => { AudioManager.Instance?.PlayButton(); StartAutoplayWithRounds(50); });
        if (autoPlay100Button) autoPlay100Button.onClick.AddListener(() => { AudioManager.Instance?.PlayButton(); StartAutoplayWithRounds(100); });
        if (autoPlay200Button) autoPlay200Button.onClick.AddListener(() => { AudioManager.Instance?.PlayButton(); StartAutoplayWithRounds(200); });
        if (autoPlay500Button) autoPlay500Button.onClick.AddListener(() => { AudioManager.Instance?.PlayButton(); StartAutoplayWithRounds(500); });
        if (autoPlayInfiniteButton) autoPlayInfiniteButton.onClick.AddListener(() => { AudioManager.Instance?.PlayButton(); StartAutoplayWithRounds(-1); });

    }

    private void SetupSettingsPanel()
    {
        if (settingsOpenButton) settingsOpenButton.onClick.AddListener(() =>
        {
            if (isSettingsPanelOpen)
                CloseSettingsPanel();
            else
                OpenSettingsPanel();
        });
        if (settingsCloseButton) settingsCloseButton.onClick.AddListener(CloseSettingsPanel);
        if (settingsBgCloseButton) settingsBgCloseButton.onClick.AddListener(CloseSettingsPanel);

        SetButtonActive(settingsOpenButton, true);
        SetButtonActive(settingsCloseButton, false);
        SetButtonActive(settingsBgCloseButton, false);

        if (soundPanelOpenButton) soundPanelOpenButton.onClick.AddListener(OpenSoundPanel);
        if (soundPanelCloseButton) soundPanelCloseButton.onClick.AddListener(CloseSoundPanel);

        if (musicSlider)
        {
            if (AudioManager.Instance != null) musicSlider.value = AudioManager.Instance.MusicVolume;
            musicSlider.onValueChanged.AddListener(OnMusicSliderChanged);
        }
        if (sfxSlider)
        {
            if (AudioManager.Instance != null) sfxSlider.value = AudioManager.Instance.SfxVolume;
            sfxSlider.onValueChanged.AddListener(OnSfxSliderChanged);
        }
    }

    private void SetupGameRulesPanel()
    {
        if (gameRulesOpenButton) gameRulesOpenButton.onClick.AddListener(OpenGameRulesPanel);

        if (gameRulesBackButton) gameRulesBackButton.onClick.AddListener(CloseGameRulesPanel);
    }

    private void SetupGuidePanel()
    {
        if (guideOpenButton) guideOpenButton.onClick.AddListener(OpenGuidePanel);

        if (guideBackButton) guideBackButton.onClick.AddListener(CloseGuidePanel);
    }

    #endregion

    #region Game Events

    internal void OnGameInitialized()
    {
        currentWinDisplayValue = 0;
        UpdateBetDisplay();
        UpdateBalanceDisplay();
        UpdateWinDisplay(0);
    }

    internal void OnSpinStarted()
    {
        AudioManager.Instance?.PlaySpinStart();

        SetSpinStopButtonStates(isSpinningState: true, isInteractable: true);
        SetBetControlsEnabled(false);
        SetButtonInteractable(settingsOpenButton, true);

        UpdateBalanceDisplay();
        UpdateWinDisplay(0);

        CloseAutoPlayPanelImmediate();
    }

    internal void OnSpinResultReceived()
    {
        SetSpinStopButtonStates(isSpinningState: true, isInteractable: true);
    }

    internal void OnSpinStopping(SpinResult result = null)
    {
        UpdateBalanceDisplay();
        if (result != null)
        {
            UpdateWinDisplay(result.totalWin);
        }
    }

    internal void OnSpinCompleted(SpinResult result = null)
    {
        if (result != null)
        {
            UpdateWinDisplay(result.totalWin);
        }
        UpdateBalanceDisplay();

        if (gameManager.isAutoPlaying)
        {
            SetSpinStopButtonStates(isSpinningState: true, isInteractable: true);
        }
        else
        {
            SetSpinStopButtonStates(isSpinningState: false, isInteractable: true);

            SetBetControlsEnabled(true);
            SetButtonInteractable(settingsOpenButton, true);
        }
    }

    #endregion

    #region Spin Button

    private void OnSpinButtonPressed()
    {
        if (gameManager.isAutoPlaying)
        {
            AudioManager.Instance?.PlayAutoplayStop();
            gameManager.StopAutoPlay();
            return;
        }

        if (!gameManager.IsSpinning())
        {
            gameManager.RequestSpin();
        }
    }

    private void OnStopButtonPressed()
    {
        if (gameManager.isAutoPlaying)
        {
            AudioManager.Instance?.PlayAutoplayStop();
            gameManager.StopAutoPlay();
            return;
        }

        if (gameManager.IsSpinning())
        {
            if (Time.unscaledTime - lastRapidStopTime < rapidStopCooldown)
                return;

            lastRapidStopTime = Time.unscaledTime;
            AudioManager.Instance?.PlaySpinStop();
            gameManager.RequestStop();
        }
    }

    internal void DisableSpinButtonDuringStop()
    {
        if (gameManager.isAutoPlaying)
        {
            SetButtonActive(spinButton, false);
            SetButtonActive(stopButton, false);
            SetButtonActive(autoSpinStopButton, true);
            SetButtonInteractable(autoSpinStopButton, false);
        }
        else
        {
            SetButtonActive(autoSpinStopButton, false);
            SetButtonActive(spinButton, false);
            SetButtonActive(stopButton, true);
            SetButtonInteractable(stopButton, false);
        }
    }

    internal void SetSpinStopButtonStates(bool isSpinningState, bool isInteractable)
    {
        if (gameManager.isAutoPlaying)
        {
            SetButtonActive(spinButton, false);
            SetButtonActive(stopButton, false);
            SetButtonActive(autoSpinStopButton, true);
            SetButtonInteractable(autoSpinStopButton, isInteractable);
        }
        else
        {
            SetButtonActive(autoSpinStopButton, false);

            if (isSpinningState)
            {
                SetButtonActive(spinButton, false);
                SetButtonActive(stopButton, true);
                SetButtonInteractable(stopButton, isInteractable);
            }
            else
            {
                SetButtonActive(stopButton, false);
                SetButtonActive(spinButton, true);
                SetButtonInteractable(spinButton, isInteractable);
            }
        }
    }

    #endregion

    #region Bet Controls

    internal void UpdateBetDisplay()
    {
        if (gameManager.gameConfig == null) return;

        double totalPay = gameManager.GetTotalPay();
        double betPerPayline = totalPay / Gold777PaylineCount;

        if (gameManager.gameConfig.paylineCount != Gold777PaylineCount)
        {
            Debug.LogWarning($"[Gold777 Bet] Expected {Gold777PaylineCount} paylines, but the initialized configuration reports {gameManager.gameConfig.paylineCount}. Gold 777 betting boxes use the confirmed three-payline rule.");
        }

        Debug.Log($"[Gold777 Bet] Display | index={gameManager.currentBetIndex} | total={totalPay:0.00} | configPaylines={gameManager.gameConfig.paylineCount} | perLine={betPerPayline:0.00}");

        if (betAmountText) betAmountText.text = FormatBetAmount(totalPay);
        if (goldBetBox1Text) goldBetBox1Text.text = FormatBetAmount(betPerPayline);
        if (goldBetBox2Text) goldBetBox2Text.text = FormatBetAmount(betPerPayline);
        if (goldBetBox3Text) goldBetBox3Text.text = FormatBetAmount(betPerPayline);

        if (goldBetBoxDigitDisplays != null)
        {
            foreach (PayBoxDigitDisplay display in goldBetBoxDigitDisplays)
            {
                if (display != null) display.SetAmount(betPerPayline);
            }
        }

        UpdateBetButtonStates();
        UpdateGameRulesDynamicTexts();
    }

    private void UpdateBetButtonStates()
    {
        SetButtonInteractable(betMinusButton, true);
        SetButtonInteractable(betPlusButton, true);
        if (maximumBetButton) maximumBetButton.interactable = true;
    }

    #endregion

    #region Auto Play Panel

    private void OnSpinButtonHeld()
    {
        if (gameManager.currentState == GameState.Idle && !gameManager.isAutoPlaying)
        {
            AudioManager.Instance?.PlayButton();
            OpenAutoPlayPanel();
        }
    }

    private void OpenAutoPlayPanel()
    {
        AudioManager.Instance?.PlayAutoplayPanelOpen();
        if (isSettingsPanelOpen)
            CloseSettingsPanelImmediate();

        SetGameObjectActive(autoPlayPanel, true);
        if (autoPlayPanelRect)
        {
            autoPlayPanelRect.anchoredPosition = new Vector2(autoPlayPanelRect.anchoredPosition.x, -600f);
            autoPlayPanelRect.DOAnchorPosY(0f, 0.35f).SetEase(Ease.OutCubic);
        }
    }

    private void CloseAutoPlayPanel()
    {
        AudioManager.Instance?.PlayPopupClose();

        if (autoPlayPanelRect)
        {
            autoPlayPanelRect.DOAnchorPosY(-600f, 0.35f).SetEase(Ease.InCubic).OnComplete(() =>
            {
                if (autoPlayPanel) autoPlayPanel.SetActive(false);
            });
        }
        else
        {
            if (autoPlayPanel) autoPlayPanel.SetActive(false);
        }

    }

    private void StartAutoplayWithRounds(int rounds)
    {
        CloseAutoPlayPanel();
        gameManager.StartAutoPlay(rounds);
    }

    internal void OnAutoPlayStarted()
    {
        UpdateAutoPlayCount();
        SetSpinStopButtonStates(isSpinningState: true, isInteractable: true);
        SetBetControlsEnabled(false);
    }

    internal void OnAutoPlayStopped()
    {
        SetButtonActive(autoSpinStopButton, false);

        bool isRoundActive = gameManager.IsSpinning() || gameManager.lastResult != null;

        if (!isRoundActive)
        {
            SetSpinStopButtonStates(isSpinningState: false, isInteractable: true);
            SetBetControlsEnabled(true);
            SetButtonInteractable(settingsOpenButton, true);
        }
        else if (isRoundActive)
        {
            SetButtonActive(spinButton, false);
            SetButtonActive(stopButton, false);
            SetButtonActive(autoSpinStopButton, true);
            SetButtonInteractable(autoSpinStopButton, false);
        }
    }

    internal void UpdateAutoPlayCount()
    {
        string displayStr = "";
        if (gameManager.autoPlayTotalRounds == -1 || gameManager.autoPlayRemainingRounds < 0)
        {
            displayStr = "∞";
        }
        else
        {
            displayStr = $"{gameManager.autoPlayRemainingRounds}";
        }

        SetTMPText(autoSpinRemainingText, displayStr);
    }

    #endregion

    #region Spin Speed Universal Toggle Logic

    private void SetSpeedMode(SpinSpeed speed)
    {
        gameManager.SetSpinSpeed(speed);
        UpdateSpeedButtonsVisibility(speed);
    }

    private void UpdateSpeedButtonsVisibility(SpinSpeed speed)
    {
        SetButtonActive(normalSpeedButton, speed == SpinSpeed.Normal);
        SetButtonActive(turboSpeedButton, speed == SpinSpeed.Turbo);
        SetButtonActive(quickSpeedButton, speed == SpinSpeed.QuickSpin);
    }

    #endregion

    #region Sound Panel

    private void OpenSoundPanel()
    {
        AudioManager.Instance?.PlayPopupOpen();
        if (soundPanel == null) return;
        soundPanel.SetActive(true);
        if (soundPanelRect != null)
        {
            AnimatePopupOpen(soundPanelRect);
        }
        if (musicSlider && AudioManager.Instance != null)
        {
            musicSlider.value = AudioManager.Instance.MusicVolume;
        }
        if (sfxSlider && AudioManager.Instance != null)
        {
            sfxSlider.value = AudioManager.Instance.SfxVolume;
        }
    }

    private void CloseSoundPanel()
    {
        if (soundPanel == null || !soundPanel.activeSelf) return;
        if (soundPanelRect != null)
        {
            AnimatePopupClose(soundPanelRect, () =>
            {
                soundPanel.SetActive(false);
            });
        }
        else
        {
            AudioManager.Instance?.PlayPopupClose();
            soundPanel.SetActive(false);
        }
    }

    private void OnMusicSliderChanged(float val)
    {
        AudioManager.Instance?.SetMusicVolume(val);
    }

    private void OnSfxSliderChanged(float val)
    {
        AudioManager.Instance?.SetSfxVolume(val);
    }

    #endregion

    #region Settings Panel

    private void OpenSettingsPanel()
    {
        if (autoPlayPanel && autoPlayPanel.activeSelf)
            CloseAutoPlayPanelImmediate();

        AudioManager.Instance?.PlayButton();
        isSettingsPanelOpen = true;

        SetButtonActive(settingsOpenButton, false);
        SetButtonActive(settingsCloseButton, true);
        SetButtonActive(settingsBgCloseButton, true);

        if (settingsPanel)
        {
            settingsPanel.SetActive(true);
            CanvasGroup cg = settingsPanel.GetComponent<CanvasGroup>();
            if (cg == null) cg = settingsPanel.AddComponent<CanvasGroup>();
            cg.DOKill();
            cg.DOFade(1f, 0.35f);
        }

    }

    private void CloseSettingsPanel()
    {
        AudioManager.Instance?.PlayButton();
        isSettingsPanelOpen = false;

        SetButtonActive(settingsOpenButton, true);
        SetButtonActive(settingsCloseButton, false);
        SetButtonActive(settingsBgCloseButton, false);

        if (settingsPanel)
        {
            CanvasGroup cg = settingsPanel.GetComponent<CanvasGroup>();
            if (cg == null) cg = settingsPanel.AddComponent<CanvasGroup>();
            cg.DOKill();
            cg.DOFade(0f, 0.35f).OnComplete(() =>
            {
                settingsPanel.SetActive(false);
            });
        }

    }

    private void CloseSettingsPanelImmediate()
    {
        isSettingsPanelOpen = false;

        SetButtonActive(settingsOpenButton, true);
        SetButtonActive(settingsCloseButton, false);
        SetButtonActive(settingsBgCloseButton, false);

        if (settingsPanel)
        {
            CanvasGroup cg = settingsPanel.GetComponent<CanvasGroup>();
            if (cg != null)
            {
                cg.DOKill();
                cg.alpha = 0f;
            }
            settingsPanel.SetActive(false);
        }

    }

    private void CloseAutoPlayPanelImmediate()
    {
        if (autoPlayPanelRect) autoPlayPanelRect.localScale = Vector3.one;
        SetGameObjectActive(autoPlayPanel, false);
    }

    #endregion

    #region Game Rules Panel

    private void OpenGameRulesPanel()
    {
        if (isSettingsPanelOpen)
        {
            CloseSettingsPanelImmediate();
        }

        UpdateGameRulesDynamicTexts();
        ShowGameRulesPanel();
    }

    private void ShowGameRulesPanel()
    {
        if (gameRulesPanel == null) return;
        AudioManager.Instance?.PlayButton();
        gameRulesPanel.SetActive(true);
        ResetPanelScrollToTop(gameRulesPanel);
    }

    private void CloseGameRulesPanel()
    {
        if (gameRulesPanel == null) return;
        AudioManager.Instance?.PlayButton();
        gameRulesPanel.SetActive(false);
    }

    #endregion

    #region Guide Panel

    private void OpenGuidePanel()
    {
        if (isSettingsPanelOpen)
        {
            CloseSettingsPanelImmediate();
        }
        ShowGuidePanel();
    }

    private void ShowGuidePanel()
    {
        if (guidePanel == null) return;
        AudioManager.Instance?.PlayButton();
        guidePanel.SetActive(true);
        ResetPanelScrollToTop(guidePanel);
    }

    private void CloseGuidePanel()
    {
        if (guidePanel == null) return;
        AudioManager.Instance?.PlayButton();
        guidePanel.SetActive(false);
    }

    private void ResetPanelScrollToTop(GameObject panel)
    {
        ScrollRect scrollRect = panel.GetComponentInChildren<ScrollRect>(true);
        if (scrollRect == null) return;

        scrollRect.StopMovement();
        Canvas.ForceUpdateCanvases();
        scrollRect.verticalNormalizedPosition = 1f;
        StartCoroutine(ConfirmPanelScrollAtTop(scrollRect));
    }

    private IEnumerator ConfirmPanelScrollAtTop(ScrollRect scrollRect)
    {
        yield return null;
        if (scrollRect == null) yield break;

        Canvas.ForceUpdateCanvases();
        scrollRect.StopMovement();
        scrollRect.verticalNormalizedPosition = 1f;
    }

    #endregion



    #region Expand / Shrink

    private void InitializeExpandShrink()
    {
        SetExpandShrinkButtons(isExpanded: false);
    }

    private void OnExpand()
    {
        isExpanded = true;
        jsFunctCalls?.RequestExpandGame();
        SetExpandShrinkButtons(isExpanded: true);
    }

    private void OnShrink()
    {
        isExpanded = false;
        jsFunctCalls?.RequestShrinkGame();
        SetExpandShrinkButtons(isExpanded: false);
    }

    private void SetExpandShrinkButtons(bool isExpanded)
    {
        SetButtonActive(expandButton, !isExpanded);
        SetButtonActive(shrinkButton, isExpanded);
    }

    private void RegisterFullscreenListener()
    {
        jsFunctCalls?.RegisterFullscreenListener(gameObject.name);
    }

    internal void OnFullscreenChanged(string isFullscreen)
    {
        bool newExpandedState = isFullscreen == "1";

        if (isExpanded != newExpandedState)
        {
            isExpanded = newExpandedState;
            SetExpandShrinkButtons(isExpanded);
        }
    }

    #endregion

    #region Popup Animations (Generic)

    private void AnimatePopupOpen(RectTransform popupRect)
    {
        if (!popupRect) return;
        popupRect.localScale = Vector3.zero;
        popupRect.DOScale(1.4f, 0.3f).SetEase(Ease.OutBack);
    }

    private void AnimatePopupClose(RectTransform popupRect, System.Action onComplete)
    {
        if (!popupRect) return;

        AudioManager.Instance?.PlayPopupClose();

        Sequence closeSeq = DOTween.Sequence();
        closeSeq.Append(popupRect.DOScale(1.5f, 0.1f));
        closeSeq.Append(popupRect.DOScale(0f, 0.2f).SetEase(Ease.InBack));
        closeSeq.OnComplete(() =>
        {
            popupRect.localScale = Vector3.one * 1.4f;
            onComplete?.Invoke();
        });
    }

    #endregion

    #region Display Updates

    internal void UpdatePingDisplay(int pingMs)
    {
        SetTMPText(pingText, $"{pingMs} ms");
    }

    internal void UpdatePingDisplay(string content)
    {
        SetTMPText(pingText, content);
    }

    internal void UpdateJackpotDisplay(JackpotValues values)
    {
        if (values == null) return;

        SetTMPText(grandJackpotText, FormatJackpotValue(values.grandJackpot));
        SetTMPText(majorJackpotText, FormatJackpotValue(values.majorJackpot));
        SetTMPText(minorJackpotText, FormatJackpotValue(values.minorJackpot));
        SetTMPText(miniJackpotText, FormatJackpotValue(values.miniJackpot));
    }

    private string FormatJackpotValue(string val)
    {
        if (string.IsNullOrEmpty(val)) return "$0.00";
        return val.StartsWith("$") ? val : "$" + val;
    }

    internal void UpdateBalanceDisplay()
    {
        SetTMPText(balanceText, "BALANCE : " + FormatAmount(gameManager.playerData.balance));
    }

    private void UpdateWinDisplay(double amount)
    {
        currentWinDisplayValue = amount;
        if (winAmountText) winAmountText.text = FormatAmount(amount);

        bool showWinText = amount > 0;

        if (showWinText)
        {
            SetGameObjectActive(goodLuckObject, false);
            SetGameObjectActive(winTextObject, true);
        }
        else
        {
            SetGameObjectActive(goodLuckObject, true);
            SetGameObjectActive(winTextObject, false);
        }
    }

    private void AnimateBalanceUpdate(double newBalance, double startBalance = -1f, float durationOverride = -1f)
    {
        if (balanceTween != null) balanceTween.Kill();
        SetTMPText(balanceText, "BALANCE : " + FormatAmount(newBalance));
    }

    private void AnimateWinUpdate(double targetWin, float duration = 0.8f)
    {
        if (winTween != null) winTween.Kill();
        UpdateWinDisplay(targetWin);
    }

    #endregion

    #region Helper Methods

    private string FormatAmount(double amount)
    {
        return amount.ToString("0.###");
    }

    private string FormatBetAmount(double amount)
    {
        return amount.ToString("0.00");
    }

    private void SetBetControlsEnabled(bool enabled)
    {
        SetButtonInteractable(betPlusButton, enabled);
        SetButtonInteractable(betMinusButton, enabled);
        if (maximumBetButton) maximumBetButton.interactable = enabled;
    }

    #endregion

    #region Dynamic Game Rules Updates

    private void UpdateGameRulesDynamicTexts()
    {
        GameConfig config = gameManager != null ? gameManager.gameConfig : null;
        if (config == null)
        {
            SetAllInfoPayoutsUnavailable();
            return;
        }

        SetTMPText(totalLineCountText, config.paylineCount.ToString(CultureInfo.InvariantCulture));

        ServerFeatures features = config.features;
        SetInfoFeaturePayoutText(features?.GreenBluepink, infoMixedGreenBluePinkSevensPayoutText);
        SetInfoSymbolPayoutText(config, 1, infoPinkSevenPayoutText);
        SetInfoSymbolPayoutText(config, 3, infoBlueSevenPayoutText);
        SetInfoSymbolPayoutText(config, 2, infoGreenSevenPayoutText);
        SetInfoFeaturePayoutText(features?.mixedSevens, infoMixedSevensPayoutText);
        SetInfoSymbolPayoutText(config, 5, infoDoubleBarPayoutText);
        SetInfoSymbolPayoutText(config, 4, infoTripleBarPayoutText);
        SetInfoFeaturePayoutText(features?.singledoubletriple, infoSingleDoubleTripleBarPayoutText);
        SetInfoFeaturePayoutText(features?.mixedBarsAndSevens, infoMixedBarsAndSevensPayoutText);
        SetInfoSymbolPayoutText(config, 6, infoSingleBarPayoutText);
        SetInfoFeaturePayoutText(features?.anyBars, infoAnyBarsPayoutText);
        SetInfoFeaturePayoutText(features?.sevendoublebar, infoSevenDoubleBarPayoutText);
        SetInfoFeaturePayoutText(features?.sevensinglebar, infoSevenSingleBarPayoutText);
        SetInfoFeaturePayoutText(features?.seventriplebar, infoSevenTripleBarPayoutText);
        SetInfoSymbolPayoutText(config, 0, infoBlankPayoutText);
    }

    private void SetAllInfoPayoutsUnavailable()
    {
        SetInfoPayoutText(infoMixedGreenBluePinkSevensPayoutText, null);
        SetInfoPayoutText(infoPinkSevenPayoutText, null);
        SetInfoPayoutText(infoBlueSevenPayoutText, null);
        SetInfoPayoutText(infoGreenSevenPayoutText, null);
        SetInfoPayoutText(infoMixedSevensPayoutText, null);
        SetInfoPayoutText(infoDoubleBarPayoutText, null);
        SetInfoPayoutText(infoTripleBarPayoutText, null);
        SetInfoPayoutText(infoSingleDoubleTripleBarPayoutText, null);
        SetInfoPayoutText(infoMixedBarsAndSevensPayoutText, null);
        SetInfoPayoutText(infoSingleBarPayoutText, null);
        SetInfoPayoutText(infoAnyBarsPayoutText, null);
        SetInfoPayoutText(infoSevenDoubleBarPayoutText, null);
        SetInfoPayoutText(infoSevenSingleBarPayoutText, null);
        SetInfoPayoutText(infoSevenTripleBarPayoutText, null);
        SetInfoPayoutText(infoBlankPayoutText, null);
    }

    private void SetInfoSymbolPayoutText(GameConfig config, int symbolId, TextMeshProUGUI textComponent)
    {
        double? payout = null;
        if (config?.symbols != null)
        {
            SymbolInfo symbol = config.symbols.Find(item => item != null && item.id == symbolId);
            if (symbol != null && symbol.multipliers != null && symbol.multipliers.Count > 0)
            {
                double value = symbol.multipliers[0];
                if (!double.IsNaN(value) && !double.IsInfinity(value) && value > 0d)
                {
                    payout = value;
                }
            }
        }

        SetInfoPayoutText(textComponent, payout);
    }

    private void SetInfoFeaturePayoutText(SymbolCombinationFeature feature, TextMeshProUGUI textComponent)
    {
        double? payout = null;
        if (feature != null && feature.hasEnabled && feature.enabled && feature.hasPayout &&
            !double.IsNaN(feature.payout) && !double.IsInfinity(feature.payout))
        {
            payout = feature.payout;
        }

        SetInfoPayoutText(textComponent, payout);
    }

    private void SetInfoPayoutText(TextMeshProUGUI textComponent, double? payout)
    {
        if (textComponent == null) return;

        textComponent.text = payout.HasValue
            ? $"X  {payout.Value.ToString("0.###", CultureInfo.InvariantCulture)}"
            : "X  —";
    }

    #endregion

    #region Cleanup

    private void OnDestroy()
    {
        if (balanceTween != null) balanceTween.Kill();
        if (winTween != null) winTween.Kill();
        DOTween.KillAll();
    }
    #endregion

    #region Connection Popup Management

    private void OnExitButtonPressed()
    {
        if (popupManager != null)
        {
            popupManager.ShowExitGamePopup();
        }
        else if (gameManager != null)
        {
            gameManager.ExitGame();
        }
    }

    #endregion

}
