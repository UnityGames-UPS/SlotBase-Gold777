using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public class GameManager : MonoBehaviour
{
    private const int Gold777PaylineCount = 3;

    [Header("References")]
    [SerializeField] internal SocketIOManager socketManager;
    [SerializeField] internal UIManager uiManager;
    [SerializeField] private PopupManager popupManager;

    [Header("Gold 777 Reels")]
    [SerializeField] private ReelController gold777ReelController;

    [Header("Gold 777 Lady")]
    [SerializeField] private LadyAnimationController gold777LadyAnimationController;

    [Header("Gold 777 Treasure Chest")]
    [SerializeField] private TreasureChestController treasureChestController;

    [Header("Spin Settings")]
    [SerializeField] private float normalSpinDuration = 1.5f;
    [SerializeField] private float turboSpinDuration = 1.2f;
    [SerializeField] private float quickSpinCycleDuration = 0.6f;
    [SerializeField, Min(0f)] private float autoPlayWinBoxMinimumDuration = 1f;
    [SerializeField, Min(1f), Tooltip("Maximum time to wait for one accepted backend spin result before entering safe reconciliation state.")]
    private float spinResponseTimeout = 15f;

    internal GameConfig gameConfig;
    internal PlayerData playerData;
    internal SpinResult lastResult;

    internal GameState currentState;
    internal SpinSpeed currentSpinSpeed;

    internal int currentBetIndex;
    internal double currentBetAmount;

    internal bool isAutoPlaying;
    internal int autoPlayTotalRounds;
    internal int autoPlayRemainingRounds;

    internal bool isInitialized;
    internal bool initializationFailed;

    private Coroutine spinCoroutine;
    private SpinSpeed activeSpinSpeed;
    private bool stopRequested;
    private bool reelStopCompletionHandled;
    private bool spinSettlementApplied;
    private bool spinResultAccepted;
    private bool awaitingAuthoritativeBalanceReconciliation;
    private double balanceBeforeSpin;
    private double pendingSpinStake;
    private long balanceSyncVersion;
    private long balanceSyncVersionAtSpinStart;
    private long balanceSyncVersionAtSpinResult;
    private float winBoxShownTime = -1f;
    private int autoPresentationGeneration;

    #region Initialization

    private void Start()
    {
        currentState = GameState.Initializing;
        currentSpinSpeed = SpinSpeed.Normal;
        activeSpinSpeed = SpinSpeed.Normal;
        isInitialized = false;
        initializationFailed = false;
    }

    private void OnEnable()
    {
        SubscribeToGold777ReelPresentation();
    }

    private void OnDisable()
    {
        UnsubscribeFromGold777ReelPresentation();
    }

    private void SubscribeToGold777ReelPresentation()
    {
        if (gold777ReelController == null) return;

        gold777ReelController.FirstWinningLinePresented -= OnFirstGold777WinningLinePresented;
        gold777ReelController.FirstWinningLinePresented += OnFirstGold777WinningLinePresented;
    }

    private void UnsubscribeFromGold777ReelPresentation()
    {
        if (gold777ReelController == null) return;

        gold777ReelController.FirstWinningLinePresented -= OnFirstGold777WinningLinePresented;
    }

    private void OnFirstGold777WinningLinePresented()
    {
        gold777LadyAnimationController?.PlayHairAction();
    }

    internal void OnInitDataReceived(GameConfig config, PlayerData player, List<List<int>> initialMatrix)
    {
      
        gameConfig = config;
        playerData = player;
        currentBetIndex = playerData.currentBetIndex;
        UpdateBetAmount();

        Debug.Log($"[Gold777 Bet] Init | bets=[{string.Join(", ", gameConfig.availableBets)}] | selectedIndex={currentBetIndex} | selectedTotal={currentBetAmount:0.00} | paylines={gameConfig.paylineCount}");

        if (gold777ReelController != null)
        {
            gold777ReelController.InitializeReels();
        }
        else
        {
            Debug.LogError("[Gold777 Reel] Gold777ReelController is not assigned. Gold 777 spins will remain unavailable.", this);
        }

        isInitialized = true;
        currentState = GameState.Idle;

        gold777LadyAnimationController?.PlayIdle();
        treasureChestController?.InitializeIdleClosed();

        uiManager.OnGameInitialized();
    }

    #endregion

    #region Bet Management

    internal void IncreaseBet()
    {
        if (currentState != GameState.Idle || isAutoPlaying) return;
        if (gameConfig == null || gameConfig.availableBets == null || gameConfig.availableBets.Count == 0) return;

        int maxIndex = gameConfig.availableBets.Count - 1;
        int nextIndex = currentBetIndex + 1;
        if (nextIndex > maxIndex)
        {
            nextIndex = 0;
        }

        if (nextIndex == maxIndex)
        {
            AudioManager.Instance?.PlayMaxBetReached();
        }
        else
        {
            AudioManager.Instance?.PlayBetPlusMinus();
        }

        SetBetIndex(nextIndex);
    }

    internal void DecreaseBet()
    {
        if (currentState != GameState.Idle || isAutoPlaying) return;
        if (gameConfig == null || gameConfig.availableBets == null || gameConfig.availableBets.Count == 0) return;

        int maxIndex = gameConfig.availableBets.Count - 1;
        int nextIndex = currentBetIndex - 1;
        if (nextIndex < 0)
        {
            nextIndex = maxIndex;
        }

        if (nextIndex == maxIndex)
        {
            AudioManager.Instance?.PlayMaxBetReached();
        }
        else
        {
            AudioManager.Instance?.PlayBetPlusMinus();
        }

        SetBetIndex(nextIndex);
    }

    internal void SetMaximumBet()
    {
        if (currentState != GameState.Idle || isAutoPlaying) return;
        if (gameConfig == null || gameConfig.availableBets == null || gameConfig.availableBets.Count == 0) return;

        AudioManager.Instance?.PlayMaxBetReached();
        SetBetIndex(gameConfig.availableBets.Count - 1);
    }

    internal void SetBetIndex(int index)
    {
        currentBetIndex = index;
        UpdateBetAmount();
        Debug.Log($"[Gold777 Bet] Selection | index={currentBetIndex} | selectedTotal={currentBetAmount:0.00} | paylines={gameConfig.paylineCount}");
        uiManager.UpdateBetDisplay();
    }

    private void UpdateBetAmount()
    {
        currentBetAmount = gameConfig.availableBets[currentBetIndex];
    }

    #endregion

    #region Spin Control
    
    internal void RequestSpin()
    {
        if (currentState != GameState.Idle) return;
        if (awaitingAuthoritativeBalanceReconciliation)
        {
            Debug.LogWarning("[Gold777 Balance] Spin blocked until an authoritative balance update reconciles the interrupted round.", this);
            if (popupManager != null) popupManager.ShowServerError("Waiting for a balance update after the previous interrupted spin.");
            return;
        }
        if (!socketManager.isConnected) return;

        if (gold777ReelController == null || !gold777ReelController.InitializeReels())
        {
            Debug.LogError("[Gold777 Reel] Assign and configure Gold777ReelController before requesting a spin.", this);
            if (popupManager != null) popupManager.ShowServerError("Gold 777 reels are not configured.");
            return;
        }

        double totalPay = GetTotalPay();
        if (playerData.balance < totalPay)
        {
            if (popupManager != null)
            {
                popupManager.ShowInsufficientFundsError();
            }
            return;
        }

        StartSpin();
    }

    internal void RequestStop()
    {
        if (currentState == GameState.Spinning)
        {
            if (isAutoPlaying)
            {
                StopAutoPlay();
            }
            else
            {
                stopRequested = true;
                uiManager.DisableSpinButtonDuringStop();

                if (lastResult != null)
                {
                    if (spinCoroutine != null)
                    {
                        StopCoroutine(spinCoroutine);
                        spinCoroutine = null;
                    }

                    BeginGoldReelStopping(accelerated: true);
                }
            }
        }
    }

    private void StartSpin()
    {
        if (lastResult != null)
        {
            ProcessSpinResult();
        }

        SpinSpeed speedForThisSpin = currentSpinSpeed;
        if (!gold777ReelController.StartReels(speedForThisSpin))
        {
            Debug.LogError("[Gold777 Reel] Reels could not start; the spin request was not sent.", this);
            return;
        }

        activeSpinSpeed = speedForThisSpin;

        autoPresentationGeneration++;

        treasureChestController?.OnAcceptedSpin();

        // Every accepted manual or autoplay spin returns the Lady to her idle loop.
        gold777LadyAnimationController?.PlayIdle();

        lastResult = null;
        currentState = GameState.Spinning;
        stopRequested = false;
        reelStopCompletionHandled = false;
        spinSettlementApplied = false;
        spinResultAccepted = false;
        winBoxShownTime = -1f;

        balanceBeforeSpin = playerData.balance;
        pendingSpinStake = GetTotalPay();
        balanceSyncVersionAtSpinStart = balanceSyncVersion;
        playerData.balance -= pendingSpinStake;
        if (playerData.balance < 0) playerData.balance = 0;

        Debug.Log($"[Gold777 Balance] Spin start | before={balanceBeforeSpin:0.00} | totalStake={pendingSpinStake:0.00} | optimistic={playerData.balance:0.00}");

        uiManager.OnSpinStarted();

        socketManager.SendSpinRequest(currentBetIndex);

        if (spinCoroutine != null)
            StopCoroutine(spinCoroutine);
        spinCoroutine = StartCoroutine(SpinRoutine());
    }

    private IEnumerator SpinRoutine()
    {
        float elapsed = 0f;
        float minimumSpinDuration = Mathf.Max(
            GetSpinDuration(activeSpinSpeed),
            gold777ReelController.GetMinimumSpinDuration(activeSpinSpeed));

        while (elapsed < minimumSpinDuration && !stopRequested)
        {
            elapsed += Time.deltaTime;
            if (elapsed >= spinResponseTimeout)
            {
                HandleSpinResponseTimeout();
                yield break;
            }
            yield return null;
        }

        while (lastResult == null)
        {
            elapsed += Time.deltaTime;
            if (elapsed >= spinResponseTimeout)
            {
                HandleSpinResponseTimeout();
                yield break;
            }
            yield return null;
        }

        BeginGoldReelStopping(stopRequested);
    }

    private void BeginGoldReelStopping(bool accelerated)
    {
        if (currentState == GameState.Stopping || lastResult == null) return;

        currentState = GameState.Stopping;

        if (gold777ReelController.StopReels(
                lastResult.resultMatrix,
                OnReelsStoppedComplete,
                accelerated,
                activeSpinSpeed))
        {
            return;
        }

        Debug.LogError("[Gold777 Reel] Backend result did not contain a valid 3x3 Gold 777 matrix.", this);
        gold777ReelController.CancelSpin();
        treasureChestController?.CancelAndReturnToIdle();
        spinCoroutine = null;
        currentState = GameState.Idle;
        uiManager.OnSpinCompleted();
        if (popupManager != null) popupManager.ShowServerError("The spin result could not be displayed. Please reconnect and try again.");
    }

    private void OnReelsStoppedComplete()
    {
        if (reelStopCompletionHandled) return;
        reelStopCompletionHandled = true;
        spinCoroutine = null;

        double winVal = lastResult != null ? lastResult.totalWin : 0;
        SettleSpinBalance(lastResult, winVal);

        uiManager.OnSpinStopping(lastResult);
        currentState = GameState.Idle;

        if (winVal > 0d)
        {
            AudioManager.Instance?.PlayWinResult();
        }
        else
        {
            AudioManager.Instance?.PlayNoWinResult();
        }

        decimal betPerPayline = (decimal)pendingSpinStake / Gold777PaylineCount;
        if (betPerPayline > 0m && (decimal)winVal >= betPerPayline * 10m)
        {
            AudioManager.Instance?.PlayBigWin();
        }

        treasureChestController?.OnReelsStopped(HasConfirmedGold777WinningPayline(lastResult));

        int winLineCount = lastResult?.winLines?.Count ?? 0;
        Debug.Log($"[Gold777 WinAnimation] Reels stopped; forwarding {winLineCount} backend winning paylines to presentation.", this);
        List<WinLine> winningLines = lastResult != null ? lastResult.winLines : null;

        if (lastResult != null && winVal > 0)
        {
            if (isAutoPlaying)
            {
                winBoxShownTime = Time.time;
            }
        }

        if (isAutoPlaying)
        {
            int presentationGeneration = autoPresentationGeneration;
            gold777ReelController.PlayWinningAnimationsOnce(winningLines, () =>
            {
                if (presentationGeneration != autoPresentationGeneration)
                    return;

                CompleteSpinPresentation();
            });
        }
        else
        {
            gold777ReelController.PlayWinningAnimations(winningLines);
            CompleteSpinPresentation();
        }
    }

    private void CompleteSpinPresentation()
    {
        if (isAutoPlaying)
        {
            StartCoroutine(DelayBeforeNextRound(autoPresentationGeneration));
        }
        else
        {
            ProcessSpinResult();
        }
    }







    private IEnumerator DelayBeforeNextRound(int presentationGeneration)
    {
        float delayTime = currentSpinSpeed == SpinSpeed.QuickSpin ? 0.3f : 0.5f;

        if (winBoxShownTime >= 0f)
        {
            float visibleDuration = Time.time - winBoxShownTime;
            float remainingWinBoxTime = Mathf.Max(0f, autoPlayWinBoxMinimumDuration - visibleDuration);
            delayTime = Mathf.Max(delayTime, remainingWinBoxTime);
        }

        yield return new WaitForSeconds(delayTime);

        if (presentationGeneration != autoPresentationGeneration)
            yield break;

        if (!isAutoPlaying)
        {
            ProcessSpinResult();
            yield break;
        }

        ProcessSpinResult();
    }

    private float GetSpinDuration(SpinSpeed spinSpeed)
    {
        return spinSpeed switch
        {
            SpinSpeed.Normal => normalSpinDuration,
            SpinSpeed.Turbo => turboSpinDuration,
            // Existing scenes may contain an older value below the supported
            // QuickSpin target. Keep the serialized setting, but never allow
            // QuickSpin to start landing before its 0.6 second target.
            SpinSpeed.QuickSpin => Mathf.Max(0.6f, quickSpinCycleDuration),
            _ => normalSpinDuration
        };
    }

    internal void OnSpinResultReceived(SpinResult result)
    {
        if (currentState != GameState.Spinning && currentState != GameState.Stopping)
        {
            Debug.LogWarning("[Gold777 Reel] Ignored a spin result because no Gold 777 spin is active.", this);
            return;
        }

        if (spinResultAccepted)
        {
            Debug.LogWarning("[Gold777 Reel] Ignored duplicate backend spin result for the active round.", this);
            return;
        }

        if (result == null || !HasValidGold777Matrix(result.resultMatrix))
        {
            Debug.LogError("[Gold777 Reel] Rejected backend result because its Gold 777 matrix contains invalid symbol data.", this);
            if (result != null && result.hasAuthoritativePlayerBalance)
            {
                OnAuthoritativeBalanceSync(result.playerData.balance);
            }
            OnSpinRequestFailed("The backend returned an invalid reel result. Waiting for balance reconciliation.", false);
            return;
        }

        spinResultAccepted = true;
        lastResult = result;
        balanceSyncVersionAtSpinResult = balanceSyncVersion;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        LogGold777SpinResult(result);
#endif

        if (stopRequested && currentState == GameState.Spinning)
        {
            if (spinCoroutine != null)
            {
                StopCoroutine(spinCoroutine);
                spinCoroutine = null;
            }

            BeginGoldReelStopping(accelerated: true);
        }
    }

    private void LogGold777SpinResult(SpinResult result)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        var matrix = new StringBuilder();
        if (result.resultMatrix != null)
        {
            for (int reelIndex = 0; reelIndex < result.resultMatrix.Count; reelIndex++)
            {
                if (reelIndex > 0) matrix.Append(" | ");
                matrix.Append('[');
                List<int> reel = result.resultMatrix[reelIndex];
                if (reel != null)
                {
                    for (int rowIndex = 0; rowIndex < reel.Count; rowIndex++)
                    {
                        if (rowIndex > 0) matrix.Append(',');
                        matrix.Append(reel[rowIndex]);
                    }
                }
                matrix.Append(']');
            }
        }
        else
        {
            matrix.Append("missing");
        }

        var wins = new StringBuilder();
        if (result.winLines == null || result.winLines.Count == 0)
        {
            wins.Append("none");
        }
        else
        {
            for (int index = 0; index < result.winLines.Count; index++)
            {
                if (index > 0) wins.Append("; ");
                WinLine line = result.winLines[index];
                wins.Append("line=").Append(line.lineId)
                    .Append(", condition=").Append(string.IsNullOrEmpty(line.condition) ? $"symbol:{line.symbolId}" : line.condition)
                    .Append(", win=").Append(line.winAmount.ToString("0.00"));
            }
        }

        double totalWin = result.totalWin;
        string backendBalance = result.hasAuthoritativePlayerBalance
            ? result.playerData.balance.ToString("0.00")
            : "not supplied";
        Debug.Log($"[Gold777 Result] matrix={matrix} | wins={wins} | totalWin={totalWin:0.00} | backendBalance={backendBalance}");
#endif
    }

    private void ProcessSpinResult()
    {
        uiManager.OnSpinCompleted(lastResult);

        lastResult = null;

        if (isAutoPlaying)
        {
            if (autoPlayTotalRounds != -1)
            {
                autoPlayRemainingRounds--;
            }

            uiManager.UpdateAutoPlayCount();

            if (autoPlayTotalRounds != -1 && autoPlayRemainingRounds <= 0)
            {
                currentState = GameState.Idle;
                StopAutoPlay();
            }
            else
            {
                double totalPay = GetTotalPay();
                if (playerData.balance < totalPay)
                {
                    currentState = GameState.Idle;
                    StopAutoPlay();
                    if (popupManager != null) popupManager.ShowInsufficientFundsError();
                }
                else
                {
                    currentState = GameState.Idle;
                    RequestSpin();
                }
            }
        }
        else
        {
            currentState = GameState.Idle;
        }
    }

    #endregion

    #region Spin Speed Control

    internal void SetSpinSpeed(SpinSpeed speed)
    {
        currentSpinSpeed = speed;
    }

    #endregion



    #region Auto Play

    internal void StartAutoPlay(int rounds)
    {
        if (currentState != GameState.Idle) return;

        double totalPay = GetTotalPay();
        if (playerData.balance < totalPay)
        {
            if (popupManager != null) popupManager.ShowInsufficientFundsError();
            return;
        }

        isAutoPlaying = true;
        autoPlayTotalRounds = rounds;
        autoPlayRemainingRounds = rounds;

        uiManager.OnAutoPlayStarted();
        RequestSpin();
    }

    internal void StopAutoPlay()
    {
        isAutoPlaying = false;
        autoPlayRemainingRounds = 0;

        uiManager.OnAutoPlayStopped();
    }

    #endregion



    #region Connection Events

    internal void OnDisconnected()
    {
        autoPresentationGeneration++;
        bool interruptedSpin = IsSpinning();
        if (spinCoroutine != null)
        {
            StopCoroutine(spinCoroutine);
            spinCoroutine = null;
        }

        gold777ReelController?.CancelSpin();

        if (interruptedSpin)
        {
            awaitingAuthoritativeBalanceReconciliation = true;
            Debug.LogWarning("[Gold777 Balance] Connection lost during a spin; new wagers are blocked until an authoritative balance update is received.", this);
        }

        if (isAutoPlaying)
        {
            StopAutoPlay();
        }

        currentState = GameState.Idle;
    }

    internal void OnAuthoritativeBalanceSync(double balance)
    {
        if (playerData == null) return;

        balanceSyncVersion++;
        playerData.balance = balance;
        if (awaitingAuthoritativeBalanceReconciliation)
        {
            awaitingAuthoritativeBalanceReconciliation = false;
            Debug.Log("[Gold777 Balance] Authoritative balance reconciliation received; wagering is available again.", this);
        }
        uiManager.UpdateBalanceDisplay();
        Debug.Log($"[Gold777 Balance] Balance sync | balance={balance:0.00} | syncVersion={balanceSyncVersion}");
    }

    internal void OnSpinRequestFailed(string reason, bool rejectedByBackend)
    {
        if (currentState != GameState.Spinning && currentState != GameState.Stopping) return;

        autoPresentationGeneration++;

        if (rejectedByBackend && balanceSyncVersion == balanceSyncVersionAtSpinStart)
        {
            playerData.balance = balanceBeforeSpin;
        }

        bool authoritativeBalanceArrived = balanceSyncVersion > balanceSyncVersionAtSpinStart;
        if (!rejectedByBackend && !authoritativeBalanceArrived)
        {
            awaitingAuthoritativeBalanceReconciliation = true;
        }

        if (spinCoroutine != null)
        {
            StopCoroutine(spinCoroutine);
            spinCoroutine = null;
        }

        gold777ReelController?.CancelSpin();
        treasureChestController?.CancelAndReturnToIdle();
        lastResult = null;
        currentState = GameState.Idle;
        uiManager.OnSpinCompleted();
        if (popupManager != null) popupManager.ShowServerError(reason);
        Debug.LogWarning($"[Gold777 Balance] Spin aborted | rejected={rejectedByBackend} | reason={reason} | displayed={playerData.balance:0.00}", this);
    }

    internal void ExitGame()
    {
        socketManager.CloseSocket();

    }

    #endregion

    #region Helper Methods

    internal double GetTotalPay()
    {
        // Gold 777 receives backend bet values as the total stake across all paylines.
        return currentBetAmount;
    }

    internal bool IsSpinning()
    {
        return currentState == GameState.Spinning || currentState == GameState.Stopping;
    }

    private void SettleSpinBalance(SpinResult result, double winAmount)
    {
        if (spinSettlementApplied || result == null) return;

        bool newerBalanceSyncExists = balanceSyncVersion > balanceSyncVersionAtSpinResult;
        bool balanceSyncOccurredDuringSpin = balanceSyncVersion > balanceSyncVersionAtSpinStart;

        if (result.hasAuthoritativePlayerBalance && !newerBalanceSyncExists)
        {
            playerData.balance = result.playerData.balance;
        }
        else if (!result.hasAuthoritativePlayerBalance && !balanceSyncOccurredDuringSpin)
        {
            // The stake was already optimistically deducted once at spin start.
            // Only the backend-reported win is added here, once, when no authoritative
            // balance event has superseded this transaction.
            playerData.balance = balanceBeforeSpin - pendingSpinStake + winAmount;
        }

        spinSettlementApplied = true;
        Debug.Log($"[Gold777 Balance] Spin settled | win={winAmount:0.00} | displayed={playerData.balance:0.00} | authoritativeResult={result.hasAuthoritativePlayerBalance} | newerSync={newerBalanceSyncExists}");
    }

    private void HandleSpinResponseTimeout()
    {
        if (isAutoPlaying) StopAutoPlay();
        OnSpinRequestFailed("The spin result timed out. Waiting for an authoritative balance update before another wager.", false);
    }

    private static bool HasValidGold777Matrix(List<List<int>> matrix)
    {
        if (matrix == null || matrix.Count != 3) return false;
        for (int reelIndex = 0; reelIndex < matrix.Count; reelIndex++)
        {
            if (matrix[reelIndex] == null || matrix[reelIndex].Count != 3) return false;
            for (int rowIndex = 0; rowIndex < matrix[reelIndex].Count; rowIndex++)
            {
                if (matrix[reelIndex][rowIndex] < 0 || matrix[reelIndex][rowIndex] > 6) return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Mirrors Gold777ReelController's horizontal-row validation solely for chest triggering.
    /// The backend remains authoritative; this does not calculate a win from reel symbols.
    /// </summary>
    private static bool HasConfirmedGold777WinningPayline(SpinResult result)
    {
        if (result?.winLines == null) return false;

        for (int index = 0; index < result.winLines.Count; index++)
        {
            if (TryGetConfirmedGold777WinningRow(result.winLines[index], out _))
                return true;
        }

        return false;
    }

    private static bool TryGetConfirmedGold777WinningRow(WinLine winLine, out int rowIndex)
    {
        const int paylineCount = 3;

        rowIndex = -1;
        if (winLine == null) return false;

        if (winLine.positions != null && winLine.positions.Count > 0)
        {
            int candidate = winLine.positions[0] / paylineCount;
            bool horizontal = candidate >= 0 && candidate < paylineCount;
            for (int index = 1; index < winLine.positions.Count && horizontal; index++)
            {
                horizontal = winLine.positions[index] / paylineCount == candidate;
            }

            if (horizontal)
            {
                rowIndex = candidate;
                return true;
            }
        }

        if (winLine.lineId >= 0 && winLine.lineId < paylineCount)
        {
            rowIndex = winLine.lineId;
            return true;
        }

        return false;
    }

    #endregion
}
