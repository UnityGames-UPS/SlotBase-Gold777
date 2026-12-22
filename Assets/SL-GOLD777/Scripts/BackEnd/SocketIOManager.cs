using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Best.SocketIO;
using Best.SocketIO.Events;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine.UI;

public class SocketIOManager : MonoBehaviour
{
    // Canonical identifier reported by the Casino Mock Client. Comparisons remain
    // case-insensitive, but the required hyphen is intentionally preserved.
    private const string Gold777GameId = "sl-g7";

    [SerializeField] private string testToken = "test-token";
    protected string testSocketURL = "https://devrealtime.dingdinghouse.com/";
    protected string nameSpace = "playground";


    [Header("References")]
    [SerializeField] private GameManager gameManager;

    [SerializeField] private UIManager uiManager;
    [SerializeField] private PopupManager popupManager;
    [SerializeField] internal JSFunctCalls JSManager;
    [SerializeField] private GameObject RaycastBlocker;

    [SerializeField] private List<Button> buttons;

    private SocketManager socketManager;
    private Socket gameSocket;

    private string authToken;
    private string socketURL;

    private bool JackpotOpen;
    internal bool isConnected;
    internal bool isInitialized;
    internal bool isExiting;   // True when CloseSocket is called intentionally (exit button)
    private bool isDestroyed;  // True when scene is unloading or application is quitting
    private bool socketSetupStarted;

    private bool hasFocus = true;
    private float focusLostTime = 0f;
    private Coroutine focusCheckRoutine;
    private float maxBackgroundTime = 60f;

    [Header("Focus timeout")]
    [Tooltip("Closes the connection after 60 s in the background. PROD builds: ON. Dev builds: OFF.")]
    [SerializeField] private bool focusTimeoutEnabled = true;

    [Header("Debug Settings")]
    [SerializeField] private bool enablePingDebug = false;

    private Coroutine pingCoroutine;
    private float pingSendTime;
    private bool waitingForPong;
    private int missedPongs;
    private const int MAX_MISSED_PONGS = 5;
    private const float PING_INTERVAL = 2f;
    private const float PONG_TIMEOUT = 5f;

    #region Initialization

    private void Awake()
    {
        isInitialized = false;
        isConnected = false;
        isExiting = false;
        isDestroyed = false;
        socketSetupStarted = false;

        if (buttons != null)
        {
            for (int i = 0; i < buttons.Count; i++)
            {
                Button button = buttons[i];
                if (button == null) continue;

                button.onClick.RemoveAllListeners();
                string buttonName = button.name;
                button.onClick.AddListener(() => SendJackpotOpen(buttonName));
            }
        }
    }

    void SendJackpotOpen(string JackpotType)
    {
        if (JackpotOpen)
        return;

        JackpotOpen = true;

        var request = new JackpotOpenRequest
        {
            type = "JACKPOT_OPEN",
            payload = new JackpotOpenPayload
            {
                tier = JackpotType
            }
        };

        string json = JsonConvert.SerializeObject(request);
        Debug.Log($"[SocketIO] Jackpot Open request: {json}");
        if (gameSocket != null)
        {
            gameSocket.Emit("request", json);
        }

        Invoke(nameof(ResetJackpotOpen), 1f);
    }

    void ResetJackpotOpen()
    {
        JackpotOpen = false;
    }

    private void Start()
    {
        RequestAuthToken();
    }

    private void RequestAuthToken()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        if (JSManager != null)
        {
            JSManager.RegisterAuthTokenListener(gameObject.name);
            JSManager.SendCustomMessage("authToken");
        }
#else
        authToken = testToken;
        socketURL = testSocketURL;
        InitializeSocket();
#endif
    }

    void ReceiveAuthToken(string jsonData)
    {
        Debug.Log($"[SocketIO] Auth received");

        try
        {
            var authData = JsonUtility.FromJson<AuthTokenData>(jsonData);
            string incomingToken = authData.cookie;
            string incomingSocketURL = authData.socketURL;
            string incomingNameSpace = !string.IsNullOrEmpty(authData.nameSpace) ? authData.nameSpace : nameSpace;

            // Do not keep a socket alive when the host moves the session to a different namespace.
            if (socketSetupStarted && authToken == incomingToken && socketURL == incomingSocketURL && nameSpace == incomingNameSpace)
            {
                Debug.LogWarning("[SocketIO] Matching auth token received, bypassing re-initialization.");
                return;
            }

            Debug.Log("[SocketIO] New or updated auth token received. Cleaning up old socket and re-initializing.");
            authToken = incomingToken;
            socketURL = incomingSocketURL;
            nameSpace = incomingNameSpace;

            InitializeSocket();
        }
        catch (Exception e)
        {
            Debug.LogError($"[SocketIO] Auth parse failed: {e.Message}");
        }
    }

    private void InitializeSocket()
    {
        socketSetupStarted = true;
        StopPingRoutine();

        // Defensive: tear down any prior manager before building a new one
        if (socketManager != null)
        {
            try { socketManager.Close(); } catch { }
            socketManager = null;
        }

        isInitialized = false;
        isConnected = false;
        isExiting = false;

        if (RaycastBlocker) RaycastBlocker.SetActive(true);

        SocketOptions options = new SocketOptions
        {
            AutoConnect = false,
            Reconnection = false,
            Timeout = TimeSpan.FromSeconds(3),
            ConnectWith = Best.SocketIO.Transports.TransportTypes.WebSocket
        };

        options.Auth = (SocketManager manager, Socket socket) => new { token = authToken };

#if UNITY_EDITOR
        socketManager = new SocketManager(new Uri(testSocketURL), options);
#else
        socketManager = new SocketManager(new Uri(socketURL), options);
#endif

        gameSocket = string.IsNullOrEmpty(nameSpace)
            ? socketManager.Socket
            : socketManager.GetSocket("/" + nameSpace);

        gameSocket.On<ConnectResponse>(SocketIOEventTypes.Connect, OnSocketConnected);
        gameSocket.On(SocketIOEventTypes.Disconnect, OnSocketDisconnected);
        gameSocket.On<Error>(SocketIOEventTypes.Error, OnSocketError);

        gameSocket.On<string>("game:init", OnInitReceived);
        gameSocket.On<string>("result", OnResultReceived);
        gameSocket.On<string>("pong", OnPongReceived);
        gameSocket.On("pong", OnPongReceivedNoArgs);
        gameSocket.On<string>("AnotherDevice", OnAnotherDevice);
        gameSocket.On<string>("balance:sync", OnBalanceSyncReceived);
        gameSocket.On<string>("jackpot:sync", OnJackpotSyncReceived);

        socketManager.Open();
    }

    #endregion

    #region Socket Events

    private void OnSocketConnected(ConnectResponse resp)
    {
        Debug.Log("[SocketIO] Connected");

        isConnected = true;
        waitingForPong = false;
        missedPongs = 0;
        pingSendTime = Time.realtimeSinceStartup;

        if (popupManager != null)
        {
            popupManager.CloseReconnectionPopup();
        }

        StartPingRoutine();
        SendPing();
    }

    private void OnSocketDisconnected()
    {
        Debug.Log("[SocketIO] Disconnected");

        isConnected = false;
        StopPingRoutine();

        if (uiManager != null)
        {
            uiManager.UpdatePingDisplay("-- ms");
        }

        if (isDestroyed)
        {
            // Do not execute UI transitions or popup animations when destroying object / shutting down scene
            return;
        }

        if (isExiting)
        {
            // Intentional exit — show loading popup (animation) instead of disconnect popup
            if (popupManager != null)
            {
                popupManager.ShowLoadingPopup(0f); // 0 = indefinite, JS will reload the page
            }
            // Do NOT call gameManager.OnDisconnected for an intentional exit
        }
        else
        {
            // Unexpected disconnection — show the regular disconnection popup
            if (popupManager != null)
            {
                popupManager.ShowDisconnectionPopup();
            }

            if (gameManager != null)
            {
                gameManager.OnDisconnected();
            }
        }
    }

    private void OnSocketError(Error err)
    {
        Debug.LogError($"[SocketIO] Error: {err.message}");

        if (!gameManager.isInitialized)
        {
            gameManager.initializationFailed = true;
        }

        if (!string.IsNullOrEmpty(err.message) && err.message.Contains("Session expired"))
        {
            Debug.LogWarning("Session expired detected");
            OnSocketDisconnected();
#if UNITY_WEBGL && !UNITY_EDITOR
        JSManager.SendCustomMessage("session_expired");
#endif
        }
        else
        {

            if (popupManager != null)
            {
                popupManager.ShowServerError(err.message);
            }
#if UNITY_WEBGL && !UNITY_EDITOR
        JSManager.SendCustomMessage("error");
#endif
        }
    }

    private void OnInitReceived(string jsonData)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log($"[SocketIO] Init received. {jsonData} ");
#endif

        try
        {
            LogGold777BackendInit(jsonData);
            if (!TryValidateGold777GameIdentity(jsonData, out string identityError))
            {
                Debug.LogError($"[Gold777 Backend Init] {identityError}");
                gameManager.initializationFailed = true;
                if (popupManager != null) popupManager.ShowServerError(identityError);
                return;
            }

            var initData = JsonConvert.DeserializeObject<InitData>(jsonData);
            var gameConfig = InitDataConverter.ConvertToGameConfig(initData);
            var playerData = InitDataConverter.ConvertToPlayerData(initData.player);
            var initialMatrix = GenerateRandomMatrix(gameConfig.rowCount, gameConfig.symbolCount);

            isInitialized = true;

            gameManager.OnInitDataReceived(gameConfig, playerData, initialMatrix);

            if (initData.jackpotData != null && initData.jackpotData.values != null && uiManager != null)
            {
                uiManager.UpdateJackpotDisplay(initData.jackpotData.values);
            }

            if (RaycastBlocker) RaycastBlocker.SetActive(false);

#if UNITY_WEBGL && !UNITY_EDITOR
            if (JSManager != null)
            {
                JSManager.SendCustomMessage("OnEnter");
            }
#endif
        }
        catch (Exception e)
        {
            Debug.LogError($"[SocketIO] Init parse failed: {e.Message}");
            gameManager.initializationFailed = true;
            if (popupManager != null)
            {
                popupManager.ShowServerError("Failed to parse game initialization data.");
            }
        }
    }

    /// <summary>
    /// Redacted development diagnostic for determining which game:init contract the
    /// backend supplied. It deliberately reports only configuration metadata and
    /// never writes the raw packet, player object, balance, cookie, or token.
    /// </summary>
    private void LogGold777BackendInit(string jsonData)
    {
        try
        {
            JObject root = JObject.Parse(jsonData);
            bool hasNestedConfig = root["gameData"] is JObject || root["uiData"] is JObject;
            bool hasFlatConfig = root["bets"] != null || root["matrix"] != null ||
                                 root["symbols"] != null || root["lines"] != null;

            string messageId = DescribeFirstPresentValue(root, "id");
            string gameId = DescribeFirstPresentValue(root,
                "gameData.gameId", "gameData.id", "game.gameId", "game.id", "config.gameId", "config.id", "gameId");
            string gameName = DescribeFirstPresentValue(root,
                "gameData.name", "game.name", "config.name", "name");
            List<string> paylineFields = CollectPaylineNumericFields(root);
            List<string> paylineLayouts = CollectPaylineLayouts(root);

            string shape = hasNestedConfig
                ? (hasFlatConfig ? "mixed nested+flat" : "nested")
                : (hasFlatConfig ? "flat" : "unrecognised");

            string parsedTotalLines = DescribeTokenValue(root, "gameData.totalLines");
            string parseSource = root.SelectToken("gameData.totalLines") != null
                ? $"gameData.totalLines={parsedTotalLines}"
                : "gameData.totalLines is absent; payline count will be derived from validated gameData.lines";

            Debug.Log(
                $"[Gold777 Backend Init] shape={shape} | " +
                $"messageId={messageId} | gameId={gameId} | gameName={gameName} | " +
                $"paylineNumericFields={(paylineFields.Count > 0 ? string.Join(", ", paylineFields) : "none")} | " +
                $"paylineLayouts={(paylineLayouts.Count > 0 ? string.Join(", ", paylineLayouts) : "none")} | " +
                $"clientPaylineParse={parseSource} | expectedGameId={Gold777GameId} | expectedGameName=Gold 777 | expectedPaylines=3");
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Gold777 Backend Init] Unable to inspect configuration shape safely: {e.Message}");
        }
    }

    private static bool TryValidateGold777GameIdentity(string jsonData, out string error)
    {
        error = null;
        JObject root = JObject.Parse(jsonData);

        string gameId = GetFirstStringValue(root,
            "gameData.gameId", "gameData.id", "game.gameId", "game.id", "config.gameId", "config.id", "gameId");
        if (!string.IsNullOrEmpty(gameId) && !string.Equals(gameId, Gold777GameId, StringComparison.OrdinalIgnoreCase))
        {
            error = "The backend initialized a different game ID. Gold 777 gameplay was not started.";
            return false;
        }

        string gameName = GetFirstStringValue(root, "gameData.name", "game.name", "config.name", "name");
        if (!string.IsNullOrEmpty(gameName) && !string.Equals(gameName, "Gold 777", StringComparison.OrdinalIgnoreCase))
        {
            error = "The backend initialized a different game name. Gold 777 gameplay was not started.";
            return false;
        }

        if (string.IsNullOrEmpty(gameId) && string.IsNullOrEmpty(gameName))
        {
            Debug.LogWarning("[Gold777 Backend Init] Game identity is not supplied by game:init and remains unverified. The message id is not treated as a game ID.");
        }

        return true;
    }

    private static string GetFirstStringValue(JObject root, params string[] paths)
    {
        for (int index = 0; index < paths.Length; index++)
        {
            JToken token = root.SelectToken(paths[index]);
            if (token != null && token.Type == JTokenType.String) return token.Value<string>();
        }

        return null;
    }

    private static string DescribeFirstPresentValue(JObject root, params string[] paths)
    {
        for (int index = 0; index < paths.Length; index++)
        {
            JToken token = root.SelectToken(paths[index]);
            if (token != null && token.Type != JTokenType.Null)
            {
                return $"{paths[index]}={SanitizeConfigurationValue(token)}";
            }
        }

        return "not supplied";
    }

    private static string DescribeTokenValue(JObject root, string path)
    {
        JToken token = root.SelectToken(path);
        return token == null ? "absent" : SanitizeConfigurationValue(token);
    }

    private static List<string> CollectPaylineNumericFields(JObject root)
    {
        var fields = new List<string>();
        CollectPaylineNumericFields(root, string.Empty, fields);
        return fields;
    }

    private static void CollectPaylineNumericFields(JToken token, string path, List<string> fields)
    {
        if (token is JObject obj)
        {
            foreach (JProperty property in obj.Properties())
            {
                // Never traverse account or authentication branches, even if a
                // backend happens to use a similarly named numeric property there.
                string propertyName = property.Name;
                if (propertyName.Equals("player", StringComparison.OrdinalIgnoreCase) ||
                    propertyName.Equals("balance", StringComparison.OrdinalIgnoreCase) ||
                    propertyName.Equals("token", StringComparison.OrdinalIgnoreCase) ||
                    propertyName.Equals("cookie", StringComparison.OrdinalIgnoreCase) ||
                    propertyName.Equals("auth", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string propertyPath = string.IsNullOrEmpty(path) ? propertyName : path + "." + propertyName;
                bool isPaylineField = propertyName.IndexOf("line", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                      propertyName.IndexOf("payline", StringComparison.OrdinalIgnoreCase) >= 0;
                if (isPaylineField && (property.Value.Type == JTokenType.Integer || property.Value.Type == JTokenType.Float))
                {
                    fields.Add($"{propertyPath}={SanitizeConfigurationValue(property.Value)}");
                }

                CollectPaylineNumericFields(property.Value, propertyPath, fields);
            }
        }
        else if (token is JArray array)
        {
            for (int index = 0; index < array.Count; index++)
            {
                CollectPaylineNumericFields(array[index], path + "[" + index + "]", fields);
            }
        }
    }

    private static List<string> CollectPaylineLayouts(JObject root)
    {
        var layouts = new List<string>();
        CollectPaylineLayouts(root, string.Empty, layouts);
        return layouts;
    }

    private static void CollectPaylineLayouts(JToken token, string path, List<string> layouts)
    {
        if (token is JObject obj)
        {
            foreach (JProperty property in obj.Properties())
            {
                if (property.Name.Equals("player", StringComparison.OrdinalIgnoreCase) ||
                    property.Name.Equals("auth", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string propertyPath = string.IsNullOrEmpty(path) ? property.Name : path + "." + property.Name;
                bool isPaylineArray = (property.Name.Equals("lines", StringComparison.OrdinalIgnoreCase) ||
                                       property.Name.Equals("paylines", StringComparison.OrdinalIgnoreCase)) &&
                                      property.Value is JArray;
                if (isPaylineArray)
                {
                    JArray array = (JArray)property.Value;
                    int firstRowLength = array.Count > 0 && array[0] is JArray firstRow ? firstRow.Count : 0;
                    layouts.Add($"{propertyPath}=array(rows:{array.Count}, firstRowValues:{firstRowLength})");
                }

                CollectPaylineLayouts(property.Value, propertyPath, layouts);
            }
        }
        else if (token is JArray array)
        {
            for (int index = 0; index < array.Count; index++)
            {
                CollectPaylineLayouts(array[index], path + "[" + index + "]", layouts);
            }
        }
    }

    private static string SanitizeConfigurationValue(JToken token)
    {
        // Identity and numeric configuration values are intentionally allowed. Object
        // and array values are represented by their type so packet contents stay private.
        return token.Type == JTokenType.String || token.Type == JTokenType.Integer || token.Type == JTokenType.Float
            ? token.ToString(Formatting.None)
            : "<" + token.Type + ">";
    }

    private void OnResultReceived(string jsonData)
    {
        bool isRecognizedSpinResult = false;
        try
        {
            JObject resultEnvelope = JObject.Parse(jsonData);
            string messageId = resultEnvelope.Value<string>("id");
            if (!string.Equals(messageId, "spinResult", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(messageId, "ResultData", StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogWarning("[SocketIO] Ignored unrelated result message.");
                return;
            }

            isRecognizedSpinResult = true;

            Debug.Log("[SocketIO] Spin result received.");
            var serverResponse = JsonConvert.DeserializeObject<ServerSpinResponse>(jsonData);

            if (serverResponse == null || !serverResponse.success)
            {
                Debug.LogError("[SocketIO] Spin failed");
                gameManager?.OnSpinRequestFailed("The backend rejected the spin request.", true);
                return;
            }

            if (serverResponse.payload?.lineWins != null)
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                Debug.Log($"[Gold777 Wins] Raw lineWins={JsonConvert.SerializeObject(serverResponse.payload.lineWins)}");
#endif
            }

            GameConfig gameConfig = gameManager.gameConfig;

            SpinResult result = InitDataConverter.ConvertServerResponseToSpinResult(
                serverResponse,
                gameConfig
            );

            result.playerData.currentBetIndex = gameManager.currentBetIndex;

            gameManager.OnSpinResultReceived(result);
        }
        catch (Exception e)
        {
            if (isRecognizedSpinResult)
            {
                Debug.LogError($"[SocketIO] Spin-result parse failed: {e.Message}");
                gameManager?.OnSpinRequestFailed("The spin result could not be processed.", false);
            }
            else
            {
                Debug.LogWarning($"[SocketIO] Ignored malformed or unrelated result message: {e.Message}");
            }
        }
    }

    private void OnAnotherDevice(string data)
    {
        Debug.Log("[SocketIO] Another device login");

        if (popupManager != null)
        {
            popupManager.ShowAnotherDeviceError();
        }
    }

    private void OnBalanceSyncReceived(string jsonData)
    {
        Debug.Log("[SocketIO] Balance Sync received.");

        try
        {
            var syncData = JsonConvert.DeserializeObject<BalanceSyncData>(jsonData);
            
            if (gameManager != null && gameManager.playerData != null)
            {
                gameManager.OnAuthoritativeBalanceSync(syncData.balance);
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"[SocketIO] Balance Sync parse failed: {e.Message}");
        }
    }

    private void OnJackpotSyncReceived(string jsonData)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log($"[SocketIO] Jackpot Sync received: {jsonData}");
#endif

        try
        {
            var syncData = JsonConvert.DeserializeObject<JackpotSyncData>(jsonData);

            if (syncData != null && syncData.values != null && uiManager != null)
            {
                uiManager.UpdateJackpotDisplay(syncData.values);
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"[SocketIO] Jackpot Sync parse failed: {e.Message}");
        }
    }

    #endregion

    internal void SetRaycastBlocker(bool active)
    {
        if (RaycastBlocker != null) RaycastBlocker.SetActive(active);
    }

    #region Focus / Background Timeout
    internal void HandleFocusChange(bool focus)
    {
        hasFocus = focus;

        if (!focus)
        {
            focusLostTime = Time.time;
            if (focusTimeoutEnabled && focusCheckRoutine == null && !isExiting && !isDestroyed)
                focusCheckRoutine = StartCoroutine(FocusTimeoutCheck());
        }
        else
        {
            if (focusCheckRoutine != null)
            {
                StopCoroutine(focusCheckRoutine);
                focusCheckRoutine = null;
            }
        }
    }

    private IEnumerator FocusTimeoutCheck()
    {
        while (focusTimeoutEnabled && !hasFocus && !isExiting && !isDestroyed)
        {
            if (Time.time - focusLostTime >= maxBackgroundTime)
            {
                Debug.LogWarning("[SOCKET] Background timeout — closing connection");
                isConnected = false;
                StopPingRoutine();

                if (socketManager != null)
                {
                    try { socketManager.Close(); }
                    catch (Exception e) { Debug.LogWarning($"[SOCKET] Focus close error: {e.Message}"); }
                }

                if (popupManager != null)
                {
                    popupManager.ShowDisconnectionPopup();
                }

                focusCheckRoutine = null;
                yield break;
            }

            yield return new WaitForSecondsRealtime(1f);
        }

        focusCheckRoutine = null;
    }
    #endregion

    #region Ping/Pong Health Check

    private void StartPingRoutine()
    {
        if (pingCoroutine != null)
            StopCoroutine(pingCoroutine);

        pingCoroutine = StartCoroutine(PingRoutine());
    }

    private void StopPingRoutine()
    {
        if (pingCoroutine != null)
        {
            StopCoroutine(pingCoroutine);
            pingCoroutine = null;
        }
    }

    private IEnumerator PingRoutine()
    {
        while (isConnected)
        {
            yield return new WaitForSeconds(PING_INTERVAL);

            if (waitingForPong && isInitialized)
            {
                missedPongs++;

                if (missedPongs >= MAX_MISSED_PONGS)
                {
                    Debug.LogWarning("[SocketIO] Max pongs missed - disconnecting");
                    OnSocketDisconnected();
                    yield break;
                }

                if (missedPongs >= 2 && popupManager != null)
                {
                    popupManager.ShowReconnectionPopup(missedPongs, MAX_MISSED_PONGS);
                }
            }

            SendPing();
        }
    }

    private void SendPing()
    {
        if (gameSocket != null && isConnected)
        {
            pingSendTime = Time.realtimeSinceStartup;
            waitingForPong = true;
            gameSocket.Emit("ping");

            if (enablePingDebug)
            {
                Debug.Log($"[SocketIO] Ping sent at {pingSendTime:F3}s");
            }
        }
    }

    private void OnPongReceivedNoArgs()
    {
        OnPongReceived(string.Empty);
    }

    private void OnPongReceived(string data)
    {
        waitingForPong = false;

        if (pingSendTime > 0f)
        {
            float rtt = Time.realtimeSinceStartup - pingSendTime;
            int pingMs = Mathf.Max(1, Mathf.RoundToInt(rtt * 1000f));
            if (uiManager != null)
            {
                uiManager.UpdatePingDisplay(pingMs);
            }

            if (enablePingDebug)
            {
                Debug.Log($"[SocketIO] Pong received | Latency: {pingMs} ms");
            }
        }

        if (missedPongs > 0)
        {
            missedPongs = 0;

            if (popupManager != null)
            {
                popupManager.CloseReconnectionPopup();
            }
        }
    }

    #endregion

    #region Spin Request

    internal void SendSpinRequest(int betIndex)
    {
        Debug.Log($"[SocketIO] Spin request: betIndex={betIndex}");

        var request = new SpinRequest
        {
            type = "SPIN",
            payload = new SpinPayload
            {
                betIndex = betIndex
            }
        };

        string json = JsonUtility.ToJson(request);
        gameSocket.Emit("request", json);
    }


    #endregion



    #region Cleanup

    internal void CloseSocket()
    {
        if (isDestroyed) return;

        // Mark as intentional exit BEFORE closing so OnSocketDisconnected shows
        // the loading popup (with its animation) instead of the disconnect popup.
        isExiting = true;

        if (RaycastBlocker) RaycastBlocker.SetActive(true);

        StopPingRoutine();

        if (socketManager != null)
        {
            socketManager.Close();
            socketManager = null;
        }

        isConnected = false;
        socketSetupStarted = false;

        // If the socket close does not fire OnSocketDisconnected (e.g. already disconnected),
        // still show the loading popup so the exit transition always looks clean.
        if (popupManager != null && !popupManager.IsLoadingPopupActive())
        {
            popupManager.ShowLoadingPopup(0f);
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        if (JSManager != null)
        {
            JSManager.SendCustomMessage("OnExit");
        }
#endif
    }

    private void OnDisable()
    {
        StopPingRoutine();
    }

    private void OnApplicationQuit()
    {
        isDestroyed = true;
    }

    private void OnDestroy()
    {
        isDestroyed = true;
        StopPingRoutine();

        if (socketManager != null)
        {
            socketManager.Close();
            socketManager = null;
        }
        isConnected = false;
    }

    #endregion
    private List<List<int>> GenerateRandomMatrix(int rowCount, int symbolCount)
    {
        int reelCount = (gameManager != null && gameManager.gameConfig != null) ? gameManager.gameConfig.reelCount : 3;
        var matrix = new List<List<int>>();
        for (int col = 0; col < reelCount; col++)
        {
            var column = new List<int>();
            for (int row = 0; row < rowCount; row++)
            {
                column.Add(UnityEngine.Random.Range(0, Mathf.Max(1, symbolCount)));
            }
            matrix.Add(column);
        }
        return matrix;
    }
}


[Serializable]
public class AuthTokenData
{
    public string cookie;
    public string socketURL;
    public string nameSpace;
}

[Serializable]
public class BalanceSyncData
{
    public string userId;
    public string gameId;
    public double balance;
}
