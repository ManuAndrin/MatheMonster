using System;
using System.Collections.Concurrent;
using System.IO;
#if !UNITY_WEBGL || UNITY_EDITOR
using System.Net.WebSockets;
#endif
using System.Threading;
using System.Text;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using MatheMonster.GameCore;
using MatheMonster.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Unity-side WebSocket client for the authoritative Play Mode server.
/// It owns matchmaking, protocol revisions and applying server snapshots.
/// </summary>
public sealed class PlayModeMultiplayerClient : MonoBehaviour
{
    public static PlayModeMultiplayerClient Instance { get; private set; }

    private const int ProtocolVersion = GameProtocol.CurrentVersion;
    private GameModeContext _context;
#if !UNITY_WEBGL || UNITY_EDITOR
    private ClientWebSocket _socket;
    private CancellationTokenSource _cancellation;
    private readonly SemaphoreSlim _sendLock = new SemaphoreSlim(1, 1);
#else
    [DllImport("__Internal")]
    private static extern void MMWebSocketConnect(string gameObjectName, string url);
    [DllImport("__Internal")]
    private static extern void MMWebSocketSend(string gameObjectName, string message);
    [DllImport("__Internal")]
    private static extern void MMWebSocketClose(string gameObjectName);
    [DllImport("__Internal")]
    private static extern void MMWebSocketSaveResumeToken(string gameObjectName, string token);
    [DllImport("__Internal")]
    private static extern int MMWebSocketHasResumeToken();
    [DllImport("__Internal")]
    private static extern void MMWebSocketMarkResumeDisconnected();
    [DllImport("__Internal")]
    private static extern void MMWebClipboardCopy(string gameObjectName, string text);

    private bool _browserSocketOpen;
    private ClientMessage _pendingInitialRequest;
#endif
    [Header("Scene flow")]
    public string MainMenuSceneName = "MainMenu";

    private const string DefaultServerUrl = "ws://127.0.0.1:5080/ws";
    private string _serverUrl = DefaultServerUrl;
    private string _serverUrlInput = DefaultServerUrl;
    private bool _showServerSettings;
    private string _playerName = "";
    private string _joinMatchId = "";
    private int _maxPlayers = 2;
    private string _quickPlayBagSetId = "default-level-one";
    private string _customCreateBagSetId = "default-level-one";
    private string _lobbyBagSetId = "default-level-one";
    private string _lobbyBagSetName = "Level One";
    private bool _multiplayerBagSetsInitialized;
    private string _matchId = "";
    private string _playerId = "";
    private string _activePlayerId = "";
    private bool _inLobby;
    private bool _inQueue;
    private string _queueStatus = "";
    private bool _isHost;
    private bool _isReady;
    private string[] _lobbyPlayers = Array.Empty<string>();
    private PlayerRackSummary[] _playerRacks = Array.Empty<PlayerRackSummary>();
    private string[] _lobbyPlayerIds = Array.Empty<string>();
    private string _lobbyHostPlayerId = "";
    private bool[] _lobbyReady = Array.Empty<bool>();
    private bool[] _lobbyConnected = Array.Empty<bool>();
    private int _lobbyCapacity = 2;
    private string _status = "";
    private string _lastError = "";
    private long _revision = -1;
    private long _privateRevision = -1;
    private long _miniBoardRevision = -1;
    private bool _busy;
    private bool _commandPending;
    private string _pendingMiniTransferBallId = "";
    private string _pendingNetworkRotationBallId = "";
    private bool _connectionRequested;
    private bool _showCustomGames;
    private LobbySummary[] _customLobbies = Array.Empty<LobbySummary>();
    private Vector2 _customGamesScroll;
    private float _queueStartedAt;
    private float _nextLobbyRefreshAt;
    private GameObject _turnPanel;
    private Button _endTurnButton;
    private Image _endTurnButtonImage;
    private Text _turnStatusLabel;
    private bool _multiplayerMenuActive = true;
    private bool _lastLocalActionsEnabled = true;
    private readonly ConcurrentQueue<ServerMessage> _incomingMessages = new ConcurrentQueue<ServerMessage>();
    public bool HasBeenInMatch { get; private set; }
    public bool IsSessionActive => _busy || _connectionRequested || IsConnected || HasBeenInMatch;

#if UNITY_WEBGL && !UNITY_EDITOR
    public bool IsConnected => _browserSocketOpen &&
                               !string.IsNullOrEmpty(_matchId) && !string.IsNullOrEmpty(_playerId);
#else
    public bool IsConnected => _socket != null && _socket.State == WebSocketState.Open &&
                               !string.IsNullOrEmpty(_matchId) && !string.IsNullOrEmpty(_playerId);
#endif
    public string MatchId => _matchId;
    public string PlayerId => _playerId;
    public long Revision => _revision;
    public long PrivateRevision => _privateRevision;
    public bool IsMyTurn => IsConnected && _playerId == _activePlayerId;

    public bool IsPointerOverPanel(Vector2 screenPosition) => false;

    public void Initialize(GameModeContext context)
    {
        _context = context;
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
        _serverUrl = PlayerPrefs.GetString("MatheMonster.ServerUrl", DefaultServerUrl);
        _serverUrlInput = _serverUrl;
        CreateEndTurnButton();
        SetMultiplayerMenuActive(true);
#if UNITY_WEBGL && !UNITY_EDITOR
        if (MMWebSocketHasResumeToken() != 0)
            _ = ConnectAndSendAsync(new ClientMessage { type = GameProtocol.ResumeMatch });
#else
        if (!string.IsNullOrEmpty(PlayerPrefs.GetString("MatheMonster.ResumeToken", "")))
            _ = ConnectAndSendAsync(new ClientMessage { type = GameProtocol.ResumeMatch });
#endif
    }

    private void CreateEndTurnButton()
    {
        if (_context == null || _context.PlayLayerCanvasRoot == null || _turnPanel != null) return;

        // Keep the turn controls grouped and aligned with the rack's right edge.
        // The rack itself is 120 UI units tall and sits 20 units from the bottom.
        _turnPanel = new GameObject("MultiplayerTurnPanel",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        _turnPanel.transform.SetParent(_context.PlayLayerCanvasRoot, false);
        RectTransform panelRect = _turnPanel.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(1f, 0.02f);
        panelRect.anchorMax = new Vector2(1f, 0.02f);
        panelRect.pivot = new Vector2(1f, 0f);
        panelRect.anchoredPosition = new Vector2(-20f, 128f);
        panelRect.sizeDelta = new Vector2(320f, 112f);

        Image panelImage = _turnPanel.GetComponent<Image>();
        panelImage.color = new Color(0.08f, 0.10f, 0.14f, 0.96f);

        var buttonObject = new GameObject("EndTurnButton",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(_turnPanel.transform, false);
        RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
        buttonRect.anchorMin = new Vector2(0f, 0.48f);
        buttonRect.anchorMax = new Vector2(1f, 1f);
        buttonRect.offsetMin = new Vector2(8f, 4f);
        buttonRect.offsetMax = new Vector2(-8f, -8f);

        _endTurnButtonImage = buttonObject.GetComponent<Image>();
        _endTurnButtonImage.color = new Color(0.12f, 0.48f, 0.25f, 1f);
        _endTurnButton = buttonObject.GetComponent<Button>();
        _endTurnButton.targetGraphic = _endTurnButtonImage;
        _endTurnButton.onClick.AddListener(() => EndTurn());

        var buttonLabelObject = new GameObject("Label",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        buttonLabelObject.transform.SetParent(buttonObject.transform, false);
        RectTransform buttonLabelRect = buttonLabelObject.GetComponent<RectTransform>();
        buttonLabelRect.anchorMin = Vector2.zero;
        buttonLabelRect.anchorMax = Vector2.one;
        buttonLabelRect.offsetMin = new Vector2(4f, 2f);
        buttonLabelRect.offsetMax = new Vector2(-4f, -2f);
        Text buttonLabel = buttonLabelObject.GetComponent<Text>();
        buttonLabel.text = "END TURN";
        buttonLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        buttonLabel.fontSize = 22;
        buttonLabel.fontStyle = FontStyle.Bold;
        buttonLabel.alignment = TextAnchor.MiddleCenter;
        buttonLabel.color = Color.white;
        buttonLabel.raycastTarget = false;

        var statusObject = new GameObject("TurnStatus",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        statusObject.transform.SetParent(_turnPanel.transform, false);
        RectTransform statusRect = statusObject.GetComponent<RectTransform>();
        statusRect.anchorMin = Vector2.zero;
        statusRect.anchorMax = new Vector2(1f, 0.48f);
        statusRect.offsetMin = new Vector2(8f, 2f);
        statusRect.offsetMax = new Vector2(-8f, -2f);
        _turnStatusLabel = statusObject.GetComponent<Text>();
        _turnStatusLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _turnStatusLabel.fontSize = 20;
        _turnStatusLabel.fontStyle = FontStyle.Bold;
        _turnStatusLabel.alignment = TextAnchor.MiddleCenter;
        _turnStatusLabel.color = new Color(0.25f, 0.9f, 0.42f, 1f);
        _turnStatusLabel.raycastTarget = false;

        _turnPanel.SetActive(false);
    }

    private void UpdateTurnPanel()
    {
        if (_turnPanel == null) return;

        bool show = HasBeenInMatch && !_multiplayerMenuActive;
        if (_turnPanel.activeSelf != show)
            _turnPanel.SetActive(show);
        if (!show) return;

        bool myTurn = IsMyTurn;
        PlayerRackSummary activePlayer = Array.Find(
            _playerRacks, rack => rack != null && rack.playerId == _activePlayerId);
        string activeName = activePlayer != null && !string.IsNullOrWhiteSpace(activePlayer.playerName)
            ? activePlayer.playerName
            : "Opponent";

        _turnStatusLabel.text = myTurn ? "YOUR TURN" : activeName + "'S TURN";
        _turnStatusLabel.color = myTurn
            ? new Color(0.25f, 0.9f, 0.42f, 1f)
            : new Color(1f, 0.28f, 0.25f, 1f);

        _endTurnButton.interactable = myTurn && IsConnected && !_commandPending;
        _endTurnButtonImage.color = myTurn
            ? new Color(0.12f, 0.48f, 0.25f, 1f)
            : new Color(0.48f, 0.12f, 0.12f, 1f);
    }

    private void ApplyCanvasVisibility(Transform root, bool visible)
    {
        if (root == null) return;
        CanvasGroup group = root.GetComponent<CanvasGroup>();
        if (group == null) group = root.gameObject.AddComponent<CanvasGroup>();
        group.alpha = visible ? 1f : 0f;
        group.interactable = visible;
        group.blocksRaycasts = visible;
    }

    private void SetMultiplayerMenuActive(bool active)
    {
        if (_context == null) return;
        _multiplayerMenuActive = active;
        if (_turnPanel != null) _turnPanel.SetActive(!active && HasBeenInMatch);
        if (_context.PlayLayerCanvasRoot != null)
            ApplyCanvasVisibility(_context.PlayLayerCanvasRoot.transform, !active);
        if (_context.CommonUIRoot != null)
            ApplyCanvasVisibility(_context.CommonUIRoot.transform, !active);
        if (_context.DragController != null) _context.DragController.enabled = !active;
        if (_context.CameraController != null) _context.CameraController.enabled = !active;
        KeyboardSpawner keyboard = FindFirstObjectByType<KeyboardSpawner>();
        if (keyboard != null) keyboard.enabled = !active;
        LassoSelection lasso = FindFirstObjectByType<LassoSelection>();
        if (lasso != null) lasso.enabled = !active;
    }

    private void Update()
    {
        // Unity scene mutations must run on the main thread. Defer snapshots while
        // a piece is held so a restore cannot recreate a ball during an active drag.
        bool pointerHoldingPiece = _context != null && _context.DragController != null &&
                                   _context.DragController.IsPointerHeldByPiece;
        if (!pointerHoldingPiece)
        {
            while (_incomingMessages.TryDequeue(out ServerMessage incoming))
                HandleServerMessage(incoming);
        }

        if (_multiplayerMenuActive && _context != null)
        {
            if (_context.PlayLayerCanvasRoot != null)
                ApplyCanvasVisibility(_context.PlayLayerCanvasRoot.transform, false);
            if (_context.CommonUIRoot != null)
                ApplyCanvasVisibility(_context.CommonUIRoot.transform, false);
        }

        if (_showCustomGames && !_busy && !_connectionRequested && !IsConnected &&
            Time.realtimeSinceStartup >= _nextLobbyRefreshAt)
            RequestCustomLobbies();

        UpdateTurnPanel();

        bool localActionsEnabled = !IsSessionActive;
        if (_lastLocalActionsEnabled != localActionsEnabled)
        {
            _lastLocalActionsEnabled = localActionsEnabled;
            if (_context.PlayLayerCanvasRoot != null)
            {
                string[] localActionNames = { "ClearMain", "ClearMini", "ClearRack", "ResetBag" };
                foreach (string actionName in localActionNames)
                {
                    Transform action = _context.PlayLayerCanvasRoot.Find(actionName);
                    Button button = action != null ? action.GetComponent<Button>() : null;
                    if (button != null) button.interactable = localActionsEnabled;
                }
            }
        }
    }

    private void OnGUI()
    {
        if (_context == null || !(GameModeHost.CurrentMode is PlayMode)) return;
        if (HasBeenInMatch)
        {
            DrawOpponentRacks();
            return;
        }
        DrawMultiplayerMenu();
    }

    private void DrawOpponentRacks()
    {
        if (_playerRacks == null || _playerRacks.Length <= 1) return;

        PlayerRackSummary[] opponents = Array.FindAll(
            _playerRacks, rack => rack != null && rack.playerId != _playerId);
        if (opponents.Length == 0) return;

        float width = Mathf.Min(1040f, Screen.width - 24f);
        float height = 104f;
        Rect area = new Rect((Screen.width - width) * 0.5f, 10f, width, height);
        GUILayout.BeginArea(area);
        GUILayout.BeginHorizontal();
        foreach (PlayerRackSummary opponent in opponents)
        {
            GUILayout.BeginVertical(GUI.skin.box, GUILayout.ExpandWidth(true), GUILayout.Height(height - 8f));
            GUILayout.Label(opponent.playerName + "  (" +
                (opponent.monsterBallCount + opponent.bagBallCount + opponent.regularBallCount) + " balls)",
                CenteredLabelStyle(16));

            GUI.color = new Color(1f, 0.68f, 0.32f);
            GUILayout.Label("MONSTER  " + opponent.monsterBallCount, CenteredLabelStyle(14));
            GUI.color = new Color(0.45f, 0.78f, 1f);
            GUILayout.Label("BAG  " + opponent.bagBallCount, CenteredLabelStyle(14));
            GUI.color = Color.white;
            GUILayout.Label("REGULAR  " + opponent.regularBallCount, CenteredLabelStyle(14));
            GUILayout.EndVertical();
        }
        GUILayout.EndHorizontal();
        GUILayout.EndArea();
    }

    private void DrawMultiplayerMenu()
    {
        EnsureMultiplayerBagSetSelections();
        GUI.color = new Color(0.035f, 0.05f, 0.07f, 0.98f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;
        float width = Mathf.Min(760f, Screen.width - 40f);
        float height = Mathf.Min(820f, Screen.height - 40f);
        Rect panel = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
        GUI.Box(panel, GUIContent.none);
        GUILayout.BeginArea(new Rect(panel.x + 34f, panel.y + 24f, panel.width - 68f, panel.height - 48f));
        GUILayout.Label("MATHEMONSTER  /  MULTIPLAYER", CenteredLabelStyle(30));
        GUILayout.Space(20f);
        if (!_inLobby && !_inQueue)
        {
            GUILayout.Label("PLAYER NAME");
            _playerName = GUILayout.TextField(_playerName, 24);
        }
        GUILayout.Space(20f);
        if (_inLobby) DrawLobbyScreen();
        else if (_inQueue)
        {
            GUILayout.Label("PLAYER: " + _playerName, CenteredLabelStyle(16));
            GUILayout.Label("QUICK PLAY", CenteredLabelStyle(26));
            GUILayout.Label("BAG SET: " + GetBagSetName(_quickPlayBagSetId), CenteredLabelStyle(16));
            GUILayout.Space(22f);
            GUILayout.Label(_queueStatus, CenteredLabelStyle(20));
            int elapsed = Mathf.Max(0, Mathf.FloorToInt(Time.realtimeSinceStartup - _queueStartedAt));
            GUILayout.Label(string.Format("{0:00}:{1:00}", elapsed / 60, elapsed % 60), CenteredLabelStyle(54));
            GUILayout.Space(20f);
            if (GUILayout.Button("Cancel Search", GUILayout.Height(58f))) LeaveQueue();
        }
        else if (_showCustomGames) DrawCustomGamesScreen();
        else
        {
            DrawServerSettings();
            GUILayout.Space(12f);
            GUILayout.Label("QUICK MATCH", CenteredLabelStyle(26));
            GUILayout.Space(12f);
            DrawBagSetDropdown("BAG SET", true, _quickPlayBagSetId, id => _quickPlayBagSetId = id);
            GUILayout.Space(12f);
            GUILayout.Label("Choose how many players should be in your game.", CenteredLabelStyle(16));
            GUILayout.Space(18f);
            GUI.enabled = !_busy;
            if (GUILayout.Button("2 PLAYERS", GUILayout.Height(76f))) QuickPlay(2);
            if (GUILayout.Button("3 PLAYERS", GUILayout.Height(76f))) QuickPlay(3);
            if (GUILayout.Button("4 PLAYERS", GUILayout.Height(76f))) QuickPlay(4);
            GUI.enabled = true;
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("CUSTOM GAMES", GUILayout.Height(64f))) RequestCustomLobbies();
        }
        GUILayout.Space(12f);
        if (_busy) GUILayout.Label("Connecting...", CenteredLabelStyle(14));
        if (!_inQueue && !_inLobby && !string.IsNullOrEmpty(_status)) GUILayout.Label(_status, CenteredLabelStyle(14));
        if (!string.IsNullOrEmpty(_lastError))
        {
            GUI.color = new Color(1f, 0.55f, 0.45f);
            GUILayout.Label(_lastError, CenteredLabelStyle(14));
            GUI.color = Color.white;
        }
        GUILayout.Space(8f);
        if (GUILayout.Button("← BACK", GUILayout.Height(46f)))
            ReturnToMainMenu();
        GUILayout.EndArea();
    }

    private void DrawServerSettings()
    {
        GUILayout.BeginVertical(GUI.skin.box);
        GUILayout.BeginHorizontal();
        GUILayout.Label("SERVER ADDRESS", GUILayout.ExpandWidth(true));
        if (GUILayout.Button(_showServerSettings ? "Hide" : "Configure", GUILayout.Width(110f), GUILayout.Height(34f)))
            _showServerSettings = !_showServerSettings;
        GUILayout.EndHorizontal();

        if (_showServerSettings)
        {
            GUILayout.Label("WebSocket URL (ws:// or wss://)");
            _serverUrlInput = GUILayout.TextField(_serverUrlInput, 256);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Save Address", GUILayout.Height(40f)))
                SaveServerAddress();
            if (GUILayout.Button("Use Local", GUILayout.Height(40f)))
                ResetServerAddress();
            GUILayout.EndHorizontal();
            GUILayout.Label("Current: " + _serverUrl, CenteredLabelStyle(12));
        }
        else
        {
            GUILayout.Label(_serverUrl, CenteredLabelStyle(13));
        }
        GUILayout.EndVertical();
    }

    private void SaveServerAddress()
    {
        string candidate = (_serverUrlInput ?? "").Trim();
        if (!Uri.TryCreate(candidate, UriKind.Absolute, out Uri endpoint) ||
            (endpoint.Scheme != "ws" && endpoint.Scheme != "wss") ||
            string.IsNullOrWhiteSpace(endpoint.Host))
        {
            _lastError = "Enter a valid WebSocket address starting with ws:// or wss://.";
            return;
        }

        _serverUrl = endpoint.ToString();
        _serverUrlInput = _serverUrl;
        PlayerPrefs.SetString("MatheMonster.ServerUrl", _serverUrl);
        PlayerPrefs.Save();
        _lastError = "";
        _status = "Server address saved.";
    }

    private void ResetServerAddress()
    {
        _serverUrl = DefaultServerUrl;
        _serverUrlInput = DefaultServerUrl;
        PlayerPrefs.SetString("MatheMonster.ServerUrl", _serverUrl);
        PlayerPrefs.Save();
        _lastError = "";
        _status = "Using the local server address.";
    }

    private GUIStyle CenteredLabelStyle(int fontSize)
    {
        return new GUIStyle(GUI.skin.label) { fontSize = fontSize, alignment = TextAnchor.MiddleCenter, wordWrap = true };
    }

    private void DrawCustomGamesScreen()
    {
        GUILayout.Label("CUSTOM GAMES", CenteredLabelStyle(26));
        GUILayout.Space(12f);
        DrawBagSetDropdown("BAG SET FOR NEW LOBBY", false, _customCreateBagSetId, id => _customCreateBagSetId = id);
        GUILayout.Space(10f);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Refresh", GUILayout.Height(42f))) RequestCustomLobbies();
        if (GUILayout.Button("Create Custom Game", GUILayout.Height(42f))) CreateCustomGame();
        GUILayout.EndHorizontal();
        GUILayout.Space(14f);
        if (_customLobbies == null || _customLobbies.Length == 0)
        {
            GUILayout.FlexibleSpace();
            GUILayout.Label("No open custom games right now.", CenteredLabelStyle(20));
            GUILayout.FlexibleSpace();
        }
        else
        {
            _customGamesScroll = GUILayout.BeginScrollView(_customGamesScroll, GUILayout.ExpandHeight(true));
            foreach (LobbySummary lobby in _customLobbies)
            {
                if (lobby == null) continue;
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label(lobby.hostName + "'s game  (" + lobby.currentPlayers + " / " + lobby.maxPlayers + ")");
                GUILayout.Label("Bag set: " + (string.IsNullOrEmpty(lobby.bagSetName) ? "Unknown" : lobby.bagSetName));
                GUILayout.Label(lobby.players == null ? "" : string.Join(", ", lobby.players));
                if (GUILayout.Button("Join", GUILayout.Height(42f))) JoinCustomLobby(lobby.matchId);
                GUILayout.EndVertical();
                GUILayout.Space(8f);
            }
            GUILayout.EndScrollView();
        }
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("Back", GUILayout.Height(48f))) _showCustomGames = false;
    }

    private void DrawLobbyScreen()
    {
        GUILayout.Label("CUSTOM LOBBY", CenteredLabelStyle(28));
        GUILayout.Space(12f);
        GUILayout.Label("Players: " + _lobbyPlayers.Length + " / " + _lobbyCapacity, CenteredLabelStyle(20));
        GUILayout.Space(10f);
        for (int i = 0; i < _lobbyPlayers.Length; i++)
        {
            bool connected = i >= _lobbyConnected.Length || _lobbyConnected[i];
            string role = i < _lobbyPlayerIds.Length && _lobbyPlayerIds[i] == _lobbyHostPlayerId ? "  (HOST)" : "";
            GUILayout.Label("• " + _lobbyPlayers[i] + role + (connected ? "" : "  — reconnecting"));
        }
        GUILayout.Space(14f);
        GUILayout.Label("BAG SET", CenteredLabelStyle(15));
        if (_isHost)
            DrawBagSetDropdown("SELECTED SET", false, _lobbyBagSetId, SetLobbyBagSet);
        else
            GUILayout.Label(string.IsNullOrEmpty(_lobbyBagSetName) ? "Unknown" : _lobbyBagSetName,
                CenteredLabelStyle(20));
        GUILayout.Space(12f);
        if (_isHost)
        {
            GUILayout.Label("MAXIMUM PLAYERS");
            int minimumCapacity = Mathf.Max(2, _lobbyPlayers.Length);
            string[] capacityOptions = minimumCapacity == 2 ? new[] { "2", "3", "4" } :
                                       minimumCapacity == 3 ? new[] { "3", "4" } : new[] { "4" };
            int selected = Mathf.Clamp(_lobbyCapacity - minimumCapacity, 0, capacityOptions.Length - 1);
            int next = GUILayout.SelectionGrid(selected, capacityOptions, capacityOptions.Length, GUILayout.Height(48f));
            if (next + minimumCapacity != _lobbyCapacity) SetLobbyCapacity(next + minimumCapacity);
            GUILayout.Space(18f);
            GUI.enabled = _lobbyPlayers.Length >= 1 && _lobbyPlayers.Length <= _lobbyCapacity &&
                          _lobbyConnected.Length == _lobbyPlayers.Length &&
                          Array.TrueForAll(_lobbyConnected, connected => connected);
            if (GUILayout.Button("START GAME", GUILayout.Height(64f))) StartMatch();
            GUI.enabled = true;
        }
        else
        {
            GUILayout.FlexibleSpace();
            GUILayout.Label("Waiting for the host to start the game.", CenteredLabelStyle(20));
            GUILayout.FlexibleSpace();
        }
        if (GUILayout.Button("Leave Lobby", GUILayout.Height(46f))) Disconnect();
    }

    private async void ReturnToMainMenu()
    {
        try
        {
            // If a connection request is still in progress, closing the socket
            // below cancels it. Otherwise, notify the server before leaving.
            if (!_busy && IsConnected && _inLobby)
            {
                await SendMessageAsync(new ClientMessage
                {
                    type = GameProtocol.LeaveMatch,
                    matchId = _matchId
                },
#if UNITY_WEBGL && !UNITY_EDITOR
                default
#else
                _cancellation != null ? _cancellation.Token : CancellationToken.None
#endif
                );
                ClearResumeToken();
            }
            else if (!_busy && _inQueue)
            {
                await SendMessageAsync(new ClientMessage { type = GameProtocol.LeaveQueue },
#if UNITY_WEBGL && !UNITY_EDITOR
                    default
#else
                    _cancellation != null ? _cancellation.Token : CancellationToken.None
#endif
                );
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning("[MatheMonster Multiplayer] Could not cleanly leave before returning to the main menu: " + exception.Message);
        }

        await DisposeSocketAsync();
        MarkResumeDisconnected();
        _matchId = "";
        _playerId = "";
        _activePlayerId = "";
        _inLobby = false;
        _inQueue = false;
        _queueStatus = "";
        _showCustomGames = false;
        _isHost = false;
        _isReady = false;
        _lobbyPlayers = Array.Empty<string>();
        _playerRacks = Array.Empty<PlayerRackSummary>();
        _lobbyPlayerIds = Array.Empty<string>();
        _lobbyHostPlayerId = "";
        _lobbyReady = Array.Empty<bool>();
        _lobbyConnected = Array.Empty<bool>();
        _revision = -1;
        _privateRevision = -1;
        _commandPending = false;
        _connectionRequested = false;
        SceneManager.LoadScene(MainMenuSceneName);
    }

    private void CopyMatchId()
    {
        if (string.IsNullOrEmpty(_matchId)) return;
#if UNITY_WEBGL && !UNITY_EDITOR
        MMWebClipboardCopy(gameObject.name, _matchId);
#else
        GUIUtility.systemCopyBuffer = _matchId;
        _status = "Match ID copied to clipboard.";
#endif
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    [UnityEngine.Scripting.Preserve]
    public void OnBrowserClipboardCopied(string unused)
    {
        _status = "Match ID copied to clipboard.";
    }

    [UnityEngine.Scripting.Preserve]
    public void OnBrowserClipboardError(string detail)
    {
        _lastError = "Could not copy Match ID: " + detail;
    }
#endif

    public async void CreateMatch()
    {
        if (_busy || _connectionRequested || IsConnected) return;
        if (_context == null || _context.MainBoard == null || _context.MiniBoard == null ||
            _context.Rack == null || BagManager.Instance == null)
        {
            _lastError = "Play Mode is not fully initialized yet.";
            return;
        }
        if (BagSetLibraryStore.Find(_customCreateBagSetId) == null)
        {
            _lastError = "Choose a valid bag set for the custom lobby.";
            return;
        }

        try
        {
            var initialMatch = new GameMatchState();
            var initialPlayer = new GamePlayerState("pending");
            initialMatch.players = new[] { initialPlayer };
            PlayModeStateAdapter.CaptureInto(
                initialMatch, "pending",
                _context.MainBoard, _context.MiniBoard, _context.Rack);

            ClientMessage request = new ClientMessage
            {
                type = GameProtocol.CreateMatch,
                playerName = CleanPlayerName(),
                maxPlayers = _maxPlayers,
                initialSharedBoard = initialMatch.sharedBoard,
                initialPrivatePlayerState = initialPlayer,
                bagSetId = _customCreateBagSetId,
                bagSetName = GetBagSetName(_customCreateBagSetId),
                initialBag = BagStateAdapter.CaptureSet(
                    BagManager.Instance, BagSetLibraryStore.Find(_customCreateBagSetId))
            };

            await ConnectAndSendAsync(request);
        }
        catch (Exception exception)
        {
            _lastError = exception.Message;
            _status = "Could not prepare the initial match state.";
        }
    }

    public async void JoinMatch()
    {
        if (_busy || IsConnected) return;
        if (string.IsNullOrWhiteSpace(_joinMatchId))
        {
            _lastError = "Enter the match ID supplied by the host.";
            return;
        }

        ClientMessage request = new ClientMessage
        {
            type = GameProtocol.JoinMatch,
            playerName = CleanPlayerName(),
            matchId = _joinMatchId.Trim()
        };
        await ConnectAndSendAsync(request);
    }

    public async void QuickPlay(int capacity)
    {
        if (_busy || _connectionRequested || IsConnected || (capacity != 2 && capacity != 3 && capacity != 4)) return;
        BagSetLibraryStore.SetData selectedSet = BagSetLibraryStore.Find(_quickPlayBagSetId);
        if (selectedSet == null || !selectedSet.isDefault)
        {
            _lastError = "Quick Play only supports the default bag sets.";
            return;
        }
        if (_context == null || _context.MainBoard == null || _context.MiniBoard == null ||
            _context.Rack == null || BagManager.Instance == null)
        {
            _lastError = "Play Mode is not fully initialized yet.";
            return;
        }

        try
        {
            var initialMatch = new GameMatchState();
            var initialPlayer = new GamePlayerState("pending");
            initialMatch.players = new[] { initialPlayer };
            PlayModeStateAdapter.CaptureInto(
                initialMatch, "pending",
                _context.MainBoard, _context.MiniBoard, _context.Rack);

            ClientMessage request = new ClientMessage
            {
                type = GameProtocol.JoinQueue,
                playerName = CleanPlayerName(),
                queueKind = capacity == 2 ? GameProtocol.QuickPlayTwo : capacity == 3 ? GameProtocol.QuickPlayThree : GameProtocol.QuickPlayFour,
                bagSetId = _quickPlayBagSetId,
                bagSetName = GetBagSetName(_quickPlayBagSetId),
                initialSharedBoard = initialMatch.sharedBoard,
                initialPrivatePlayerState = initialPlayer,
                initialBag = BagStateAdapter.CaptureSet(
                    BagManager.Instance, BagSetLibraryStore.Find(_quickPlayBagSetId))
            };

            _queueStartedAt = Time.realtimeSinceStartup;
            await ConnectAndSendAsync(request);
        }
        catch (Exception exception)
        {
            _lastError = exception.Message;
            _status = "Could not prepare Quick Play state.";
        }
    }

    public async void RequestCustomLobbies()
    {
        if (_busy || IsConnected) return;
        _showCustomGames = true;
        _nextLobbyRefreshAt = Time.realtimeSinceStartup + 5f;
        _customLobbies = Array.Empty<LobbySummary>();
        await ConnectAndSendAsync(new ClientMessage { type = GameProtocol.ListLobbies });
    }

    public void CreateCustomGame()
    {
        if (_busy || IsConnected) return;
        _maxPlayers = 4;
        CreateMatch();
    }

    public async void JoinCustomLobby(string matchId)
    {
        if (_busy || _connectionRequested || IsConnected || string.IsNullOrWhiteSpace(matchId)) return;
        if (_context == null || _context.MainBoard == null || _context.MiniBoard == null ||
            _context.Rack == null)
        {
            _lastError = "Play Mode is not fully initialized yet.";
            return;
        }

        try
        {
            // Every custom-lobby participant owns a private rack and mini board.
            // Seed that state when joining, just as CreateMatch and QuickPlay do.
            // The server ignores initialSharedBoard for JoinMatch, preserving the
            // host's authoritative shared board.
            var initialMatch = new GameMatchState();
            var initialPlayer = new GamePlayerState("pending");
            initialMatch.players = new[] { initialPlayer };
            PlayModeStateAdapter.CaptureInto(
                initialMatch, "pending",
                _context.MainBoard, _context.MiniBoard, _context.Rack);

            await ConnectAndSendAsync(new ClientMessage
            {
                type = GameProtocol.JoinMatch,
                playerName = CleanPlayerName(),
                matchId = matchId.Trim(),
                initialPrivatePlayerState = initialPlayer
            });
        }
        catch (Exception exception)
        {
            _lastError = exception.Message;
            _status = "Could not prepare custom-game player state.";
            Debug.LogException(exception);
        }
    }

    public void SetLobbyCapacity(int capacity)
    {
        if (!_inLobby || !_isHost || capacity < 2 || capacity > 4 || capacity < _lobbyPlayers.Length) return;
        SendLobbyCommand(new ClientMessage { type = GameProtocol.SetLobbyCapacity, matchId = _matchId, maxPlayers = capacity });
    }

    public void SetLobbyBagSet(string bagSetId)
    {
        if (!_inLobby || !_isHost || string.IsNullOrWhiteSpace(bagSetId) ||
            BagSetLibraryStore.Find(bagSetId) == null || BagManager.Instance == null)
            return;

        BagSetLibraryStore.SetData set = BagSetLibraryStore.Find(bagSetId);
        GameBagState selectedBag = BagStateAdapter.CaptureSet(BagManager.Instance, set);
        SendLobbyCommand(new ClientMessage
        {
            type = GameProtocol.SetLobbyBagSet,
            matchId = _matchId,
            bagSetId = set.id,
            bagSetName = set.displayName,
            initialBag = selectedBag
        });
    }

    private void EnsureMultiplayerBagSetSelections()
    {
        if (_multiplayerBagSetsInitialized) return;
        var sets = BagSetLibraryStore.Sets;
        string saved = PlayerPrefs.GetString("SelectedBagSetId", "default-level-one");
        BagSetLibraryStore.SetData selected = BagSetLibraryStore.Find(saved);
        if (selected == null) selected = BagSetLibraryStore.Find("default-level-one");
        if (selected != null)
        {
            _quickPlayBagSetId = selected.isDefault ? selected.id : "default-level-one";
            _customCreateBagSetId = selected.id;
        }
        _multiplayerBagSetsInitialized = true;
    }

    private string GetBagSetName(string id)
    {
        BagSetLibraryStore.SetData set = BagSetLibraryStore.Find(id);
        return set == null ? "Unknown set" : set.displayName;
    }

    private string _openBagSetDropdown = "";
    private Vector2 _bagSetDropdownScroll;

    private void DrawBagSetDropdown(
        string label, bool defaultsOnly, string selectedId, Action<string> onSelected)
    {
        BagSetLibraryStore.SetData selected = BagSetLibraryStore.Find(selectedId);
        GUILayout.BeginVertical(GUI.skin.box);
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, GUILayout.Width(170f), GUILayout.Height(40f));
        string arrow = _openBagSetDropdown == label ? "  ▲" : "  ▼";
        if (GUILayout.Button((selected == null ? "Select bag set" : selected.displayName) + arrow,
            GUILayout.Height(40f), GUILayout.ExpandWidth(true)))
        {
            _openBagSetDropdown = _openBagSetDropdown == label ? "" : label;
        }
        GUILayout.EndHorizontal();

        if (_openBagSetDropdown == label)
        {
            _bagSetDropdownScroll = GUILayout.BeginScrollView(
                _bagSetDropdownScroll, GUILayout.Height(Mathf.Min(190f, 38f * BagSetLibraryStore.Sets.Count)));
            foreach (BagSetLibraryStore.SetData set in BagSetLibraryStore.Sets)
            {
                if (set == null || (defaultsOnly && !set.isDefault)) continue;
                bool isSelected = set.id == selectedId;
                GUI.backgroundColor = isSelected ? new Color(0.35f, 0.75f, 0.65f) : Color.white;
                if (GUILayout.Button(set.displayName, GUILayout.Height(34f)))
                {
                    onSelected?.Invoke(set.id);
                    _openBagSetDropdown = "";
                }
                GUI.backgroundColor = Color.white;
            }
            GUILayout.EndScrollView();
        }
        GUILayout.EndVertical();
    }

    public async void LeaveQueue()
    {
        if (!_inQueue) return;
        _inQueue = false;
        _queueStatus = "";
        try
        {
            await SendMessageAsync(new ClientMessage
            {
                type = GameProtocol.LeaveQueue
            },
#if UNITY_WEBGL && !UNITY_EDITOR
            default
#else
            _cancellation != null ? _cancellation.Token : CancellationToken.None
#endif
            );
        }
        catch (Exception exception)
        {
            _lastError = exception.Message;
        }
        await DisposeSocketAsync();
        _connectionRequested = false;
        SetMultiplayerMenuActive(true);
        _status = "Quick Play search cancelled.";
    }

    private string CleanPlayerName()
    {
        if (string.IsNullOrWhiteSpace(_playerName)) _playerName = "Player " + UnityEngine.Random.Range(1000, 10000);
        return _playerName.Trim();
    }

    private async Task ConnectAndSendAsync(ClientMessage request)
    {
        _busy = true;
        _connectionRequested = true;
        _lastError = "";
        _status = "Connecting to server...";

        try
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (_browserSocketOpen)
            {
                await SendMessageAsync(request, default);
                _busy = false;
                return;
            }
#else
            if (_socket != null && _socket.State == WebSocketState.Open)
            {
                await SendMessageAsync(request, _cancellation != null ? _cancellation.Token : CancellationToken.None);
                _busy = false;
                return;
            }
#endif
            if (!Uri.TryCreate(_serverUrl.Trim(), UriKind.Absolute, out Uri endpoint) ||
                (endpoint.Scheme != "ws" && endpoint.Scheme != "wss"))
                throw new InvalidOperationException("Server URL must start with ws:// or wss://.");

#if UNITY_WEBGL && !UNITY_EDITOR
            _pendingInitialRequest = request;
            _browserSocketOpen = false;
            MMWebSocketConnect(gameObject.name, endpoint.ToString());
            // The browser reports completion through OnBrowserWebSocketOpen/Error.
            return;
#else
            _cancellation = new CancellationTokenSource();
            _socket = new ClientWebSocket();
            await _socket.ConnectAsync(endpoint, _cancellation.Token);
            _status = "Connected to server; waiting for match state...";
            _ = ReceiveLoopAsync(_cancellation.Token);
            string savedResumeToken = PlayerPrefs.GetString("MatheMonster.ResumeToken", "");
            if (!string.IsNullOrEmpty(savedResumeToken))
                request = new ClientMessage { type = GameProtocol.ResumeMatch, resumeToken = savedResumeToken };
            await SendMessageAsync(request, _cancellation.Token);
#endif
        }
        catch (Exception exception)
        {
            _connectionRequested = false;
            _lastError = exception.Message;
            _status = "Connection failed.";
            await DisposeSocketAsync();
        }
        finally
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            _busy = false;
#endif
        }
    }

    private async Task SendMessageAsync(ClientMessage message, CancellationToken token)
    {
        string json = JsonUtility.ToJson(message);
#if UNITY_WEBGL && !UNITY_EDITOR
        if (!_browserSocketOpen)
            throw new InvalidOperationException("Not connected to the multiplayer server.");

        MMWebSocketSend(gameObject.name, json);
        await Task.CompletedTask;
#else
        if (_socket == null || _socket.State != WebSocketState.Open)
            throw new InvalidOperationException("Not connected to the multiplayer server.");

        byte[] bytes = Encoding.UTF8.GetBytes(json);
        await _sendLock.WaitAsync(token);
        try
        {
            await _socket.SendAsync(
                new ArraySegment<byte>(bytes),
                WebSocketMessageType.Text,
                true,
                token);
        }
        finally
        {
            _sendLock.Release();
        }
#endif
    }

#if !UNITY_WEBGL || UNITY_EDITOR
    private async Task ReceiveLoopAsync(CancellationToken token)
    {
        byte[] buffer = new byte[8192];
        try
        {
            while (_socket != null && _socket.State == WebSocketState.Open && !token.IsCancellationRequested)
            {
                using (var stream = new MemoryStream())
                {
                    WebSocketReceiveResult result;
                    do
                    {
                        result = await _socket.ReceiveAsync(new ArraySegment<byte>(buffer), token);
                        if (result.MessageType == WebSocketMessageType.Close)
                        {
                            MarkResumeDisconnected();
                            if (!HasBeenInMatch) _connectionRequested = false;
                            _inQueue = false;
                            _queueStatus = "";
                            _status = "Server closed the connection.";
                            return;
                        }
                        if (result.MessageType != WebSocketMessageType.Text)
                            throw new WebSocketException("Only text messages are supported.");
                        stream.Write(buffer, 0, result.Count);
                        if (stream.Length > 64 * 1024)
                            throw new WebSocketException("Server message exceeded the 64 KB limit.");
                    }
                    while (!result.EndOfMessage);

                    string json = Encoding.UTF8.GetString(stream.ToArray());
                    ServerMessage message = JsonUtility.FromJson<ServerMessage>(json);
                    if (message != null)
                        _incomingMessages.Enqueue(message);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            MarkResumeDisconnected();
            if (!HasBeenInMatch) _connectionRequested = false;
            _inQueue = false;
            _queueStatus = "";
            _lastError = exception.Message;
            _status = "Connection interrupted.";
        }
    }
#endif

#if UNITY_WEBGL && !UNITY_EDITOR
    [UnityEngine.Scripting.Preserve]
    public void OnBrowserWebSocketOpen(string savedResumeToken)
    {
        _browserSocketOpen = true;
        _status = "Connected to server; sending match request...";
        ClientMessage request = _pendingInitialRequest;
        _pendingInitialRequest = null;
        if (!string.IsNullOrEmpty(savedResumeToken))
            request = new ClientMessage { type = GameProtocol.ResumeMatch, resumeToken = savedResumeToken };
        if (request != null)
            SendInitialBrowserRequest(request);
        else
            _busy = false;
    }

    private async void SendInitialBrowserRequest(ClientMessage request)
    {
        try
        {
            await SendMessageAsync(request, default);
            _status = "Connected to server; waiting for match state...";
        }
        catch (Exception exception)
        {
            _busy = false;
            _connectionRequested = false;
            _lastError = exception.Message;
            _status = "Could not send the initial match request.";
            await DisposeSocketAsync();
        }
        finally
        {
            _busy = false;
        }
    }

    [UnityEngine.Scripting.Preserve]
    public void OnBrowserWebSocketMessage(string json)
    {
        try
        {
            ServerMessage message = JsonUtility.FromJson<ServerMessage>(json);
            if (message != null)
                _incomingMessages.Enqueue(message);
        }
        catch (Exception exception)
        {
            _lastError = "Invalid server response: " + exception.Message;
            _status = "Could not read server response.";
        }
    }

    [UnityEngine.Scripting.Preserve]
    public void OnBrowserWebSocketError(string detail)
    {
        _busy = false;
        _browserSocketOpen = false;
        _pendingInitialRequest = null;
        _connectionRequested = false;
        _inQueue = false;
        _queueStatus = "";
        _lastError = detail;
        _status = "Browser connection failed.";
    }

    [UnityEngine.Scripting.Preserve]
    public void OnBrowserWebSocketClose(string detail)
    {
        MarkResumeDisconnected();
        _browserSocketOpen = false;
        _busy = false;
        if (!HasBeenInMatch)
            _connectionRequested = false;
        _inQueue = false;
        _queueStatus = "";
        _status = string.IsNullOrEmpty(detail)
            ? "Server closed the connection."
            : "Connection closed: " + detail;
    }
#endif

    private void HandleServerMessage(ServerMessage message)
    {
        if (message.protocolVersion != ProtocolVersion)
        {
            _lastError = "Server and client protocol versions do not match.";
            _status = "Incompatible server.";
            return;
        }

        if (message.type == GameProtocol.Error)
        {
            Debug.LogError("[MM MP Server] Command rejected: " + message.message +
                " publicRevision=" + message.revision +
                " privateRevision=" + message.privateRevision +
                " activePlayer=" + message.activePlayerId +
                " localPlayer=" + _playerId);
            _commandPending = false;
            _pendingMiniTransferBallId = "";
            _pendingNetworkRotationBallId = "";
            if (string.IsNullOrEmpty(_matchId))
            {
                if (message.message != null &&
                    message.message.IndexOf("reconnect token", StringComparison.OrdinalIgnoreCase) >= 0)
                    ClearResumeToken();
                _connectionRequested = false;
                _ = DisposeSocketAsync();
            }
            _lastError = message.message;
            _status = "Server rejected the request.";
            return;
        }

        if (message.type == GameProtocol.LobbyList)
        {
            _customLobbies = message.customLobbies ?? Array.Empty<LobbySummary>();
            _showCustomGames = true;
            _connectionRequested = false;
            _nextLobbyRefreshAt = Time.realtimeSinceStartup + 5f;
            _status = "Open custom games: " + _customLobbies.Length;
            return;
        }

        if (message.type == GameProtocol.QueueState)
        {
            _queueStatus = message.message;
            _inQueue = message.lobbyStatus == "searching";
            if (message.lobbyStatus == "cancelled")
            {
                _inQueue = false;
                _connectionRequested = false;
            }
            _status = message.message;
            return;
        }

        if (message.type == GameProtocol.LobbyState)
        {
            SaveResumeToken(message.resumeToken);
            _matchId = message.matchId;
            _playerId = message.playerId;
            _isHost = message.isHost;
            _isReady = message.isReady;
            _lobbyCapacity = message.maxPlayers;
            _lobbyBagSetId = message.bagSetId;
            _lobbyBagSetName = message.bagSetName;
            _lobbyPlayers = message.players ?? Array.Empty<string>();
            _lobbyPlayerIds = message.playerIds ?? Array.Empty<string>();
            _lobbyHostPlayerId = message.hostPlayerId;
            _lobbyReady = message.playerReady ?? Array.Empty<bool>();
            _lobbyConnected = message.playerConnected ?? Array.Empty<bool>();
            _inLobby = true;
            SetMultiplayerMenuActive(true);
            _showCustomGames = false;
            _connectionRequested = false;
            _status = "Waiting in private lobby.";
            return;
        }

        if (message.type == GameProtocol.MatchStarted)
        {
            _inLobby = false;
            _status = "Match starting...";
            return;
        }

        if (message.type != GameProtocol.State) return;

        // Ignore delayed packets that would roll public or private state backwards.
        if (HasBeenInMatch && message.matchId == _matchId &&
            (message.revision < _revision || message.privateRevision < _privateRevision))
            return;

        SaveResumeToken(message.resumeToken);
        _inLobby = false;
        _inQueue = false;
        _showCustomGames = false;
        _queueStatus = "";
        _commandPending = false;
        bool isFirstMatchState = !HasBeenInMatch;
        bool restoreMiniBoard = message.miniBoardRevision > _miniBoardRevision;
        HasBeenInMatch = true;
        SetMultiplayerMenuActive(false);
        _connectionRequested = false;
        _matchId = message.matchId;
        if (isFirstMatchState)
            Debug.Log("[MatheMonster Multiplayer] Match ID: " + _matchId);
        _playerId = message.playerId;
        _revision = message.revision;
        _privateRevision = message.privateRevision;
        _activePlayerId = message.activePlayerId;
        _playerRacks = message.playerRacks ?? Array.Empty<PlayerRackSummary>();
        _status = "In match. Players: " +
                  (message.players == null ? 0 : message.players.Length);

        if (message.sharedBoard == null || message.privatePlayerState == null)
        {
            _lastError = "Server sent an incomplete state snapshot.";
            return;
        }

        var match = new GameMatchState
        {
            sharedBoard = message.sharedBoard,
            players = new[] { message.privatePlayerState },
            activePlayerId = message.activePlayerId,
            revision = message.revision
        };

        try
        {
            PlayModeStateAdapter.RestoreFrom(
                match, _playerId,
                _context.MainBoard, _context.MiniBoard, _context.Rack, restoreMiniBoard);
            if (restoreMiniBoard)
                _miniBoardRevision = message.miniBoardRevision;

            // The server confirms the shared-board transfer, but the mini
            // board itself remains client-owned. Remove only the transferred
            // tile instead of rebuilding the whole private board snapshot.
            GridDragController controller = GridDragController.InstanceOrNull;
            if (!string.IsNullOrEmpty(_pendingMiniTransferBallId))
            {
                string transferredBallId = _pendingMiniTransferBallId;
                _pendingMiniTransferBallId = "";
                controller?.RemoveConfirmedMiniBall(transferredBallId);
            }
            if (!string.IsNullOrEmpty(_pendingNetworkRotationBallId))
            {
                string placedBallId = _pendingNetworkRotationBallId;
                _pendingNetworkRotationBallId = "";
                controller?.BeginNetworkPlacementRotation(placedBallId);
            }

            SetBagCount(BagKind.Regular, message.regularBagRemaining);
            SetBagCount(BagKind.Monster, message.monsterBagRemaining);
        }
        catch (Exception exception)
        {
            _lastError = "Could not apply server state: " + exception.Message;
            _status = "State synchronization failed.";
            Debug.LogException(exception);
        }
    }

    public void SetReady(bool ready)
    {
        if (!_inLobby || !IsConnected) return;
        _isReady = ready;
        SendLobbyCommand(new ClientMessage
        {
            type = GameProtocol.SetReady,
            matchId = _matchId,
            ready = ready
        });
    }

    public void StartMatch()
    {
        if (!_inLobby || !_isHost || !IsConnected) return;
        SendLobbyCommand(new ClientMessage
        {
            type = GameProtocol.StartMatch,
            matchId = _matchId
        });
    }

    private async void SendLobbyCommand(ClientMessage command)
    {
        try
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            await SendMessageAsync(command, default);
#else
            await SendMessageAsync(command, _cancellation.Token);
#endif
        }
        catch (Exception exception)
        {
            _lastError = exception.Message;
            _status = "Could not send lobby command.";
        }
    }

    public bool EndTurn()
    {
        var command = CreateCommand(GameProtocol.EndTurn);
        return SendGameplayCommand(command);
    }

    public bool DrawFromBag(BagKind kind)
    {
        var command = CreateCommand(GameProtocol.DrawFromBag);
        if (command == null) return false;
        command.bagKind = (int)kind;
        return SendGameplayCommand(command);
    }

    public bool ReorderRack(string tileId, int destinationIndex)
    {
        var command = CreateCommand(GameProtocol.ReorderRack);
        if (command == null) return false;
        command.rackTileId = tileId;
        command.rackIndex = destinationIndex;
        return SendGameplayCommand(command);
    }

    public bool PlaceRackBall(string tileId, string targetBoardId, int x, int y)
    {
        var command = CreateCommand(GameProtocol.PlaceRackBall);
        if (command == null) return false;
        command.rackTileId = tileId;
        command.targetBoardId = targetBoardId;
        command.x = x;
        command.y = y;
        bool sent = SendGameplayCommand(command);
        if (sent && targetBoardId == "shared")
            _pendingNetworkRotationBallId = tileId;
        return sent;
    }

    public bool MoveBoardBall(
        string ballId, string sourceBoardId, string targetBoardId, int x, int y, int facing = -1)
    {
        var command = CreateCommand(GameProtocol.MoveBoardBall);
        if (command == null) return false;
        command.ballId = ballId;
        command.sourceBoardId = sourceBoardId;
        command.targetBoardId = targetBoardId;
        command.x = x;
        command.y = y;
        command.facing = facing;
        bool sent = SendGameplayCommand(command);
        if (sent && targetBoardId == "shared")
            _pendingNetworkRotationBallId = ballId;
        if (sent && sourceBoardId == "mini" && targetBoardId == "shared")
            _pendingMiniTransferBallId = ballId;
        return sent;
    }

    public bool MoveBallGroup(string[] ballIds, string boardId, int anchorX, int anchorY)
    {
        var command = CreateCommand(GameProtocol.MoveBallGroup);
        if (command == null) return false;
        command.ballIds = ballIds;
        command.sourceBoardId = boardId;
        command.targetBoardId = boardId;
        command.x = anchorX;
        command.y = anchorY;
        return SendGameplayCommand(command);
    }

    public bool ReturnBoardBallToRack(string ballId, string boardId)
    {
        var command = CreateCommand(GameProtocol.ReturnBoardBallToRack);
        if (command == null) return false;
        command.ballId = ballId;
        command.boardId = boardId;
        bool sent = SendGameplayCommand(command);
        if (sent && boardId == "mini")
            _pendingMiniTransferBallId = ballId;
        return sent;
    }

    public bool SetBallFacing(string ballId, string boardId, DirectionalOperator.Facing facing)
    {
        var command = CreateCommand(GameProtocol.SetBallFacing);
        if (command == null) return false;
        command.ballId = ballId;
        command.boardId = boardId;
        command.facing = (int)facing;
        return SendGameplayCommand(command);
    }

    public bool ReturnBallToBag(string ballId, string boardId, string rackTileId, BagKind kind)
    {
        var command = CreateCommand(GameProtocol.ReturnBallToBag);
        if (command == null) return false;
        command.ballId = ballId;
        command.boardId = boardId;
        command.rackTileId = rackTileId;
        command.bagKind = (int)kind;
        bool sent = SendGameplayCommand(command);
        if (sent && boardId == "mini")
            _pendingMiniTransferBallId = ballId;
        return sent;
    }

    public string GetBoardId(GridBoardManager board)
    {
        if (_context == null || board == null) return "";
        if (board == _context.MainBoard) return "shared";
        if (board == _context.MiniBoard) return "mini";
        return "";
    }

    private ClientMessage CreateCommand(string type)
    {
        if (!IsConnected || _commandPending || _busy) return null;

        return new ClientMessage
        {
            type = type,
            matchId = _matchId,
            commandId = Guid.NewGuid().ToString("N"),
            expectedRevision = _revision,
            expectedPrivateRevision = _privateRevision
        };
    }

    private bool SendGameplayCommand(ClientMessage command)
    {
        if (command == null)
        {
            Debug.LogWarning("[MM MP Command] Not sent: command could not be created (disconnected, busy, or another command pending).");
            return false;
        }
        if (_commandPending)
        {
            Debug.LogWarning("[MM MP Command] Not sent: another command is awaiting a server response. type=" + command.type);
            return false;
        }
        if (_playerId != _activePlayerId && !GameProtocol.IsPrivateTurnAction(command))
        {
            _status = "It is not your turn.";
            Debug.LogWarning("[MM MP Command] Not sent: turn restriction. type=" + command.type +
                " board=" + command.boardId + " source=" + command.sourceBoardId +
                " target=" + command.targetBoardId + " player=" + _playerId +
                " activePlayer=" + _activePlayerId);
            return false;
        }
        Debug.Log("[MM MP Command] Sending type=" + command.type +
            " ball=" + command.ballId + " board=" + command.boardId +
            " source=" + command.sourceBoardId + " target=" + command.targetBoardId +
            " facing=" + command.facing + " publicRevision=" + command.expectedRevision +
            " privateRevision=" + command.expectedPrivateRevision);
        _commandPending = true;
        SendCommandAsync(command);
        return true;
    }

    private async void SendCommandAsync(ClientMessage command)
    {
        try
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            await SendMessageAsync(command, default);
#else
            await SendMessageAsync(command, _cancellation.Token);
#endif
        }
        catch (Exception exception)
        {
            _commandPending = false;
            _lastError = exception.Message;
            _status = "Could not send gameplay command.";
        }
    }

    private static void SetBagCount(BagKind kind, int count)
    {
        BagButton[] buttons = FindObjectsByType<BagButton>(FindObjectsSortMode.None);
        foreach (BagButton button in buttons)
            if (button != null && button.Kind == kind)
                button.SetServerRemainingCount(count);
    }

    private void SaveResumeToken(string token)
    {
        if (string.IsNullOrEmpty(token)) return;
#if UNITY_WEBGL && !UNITY_EDITOR
        MMWebSocketSaveResumeToken(gameObject.name, token);
#else
        PlayerPrefs.SetString("MatheMonster.ResumeToken", token);
        PlayerPrefs.DeleteKey("MatheMonster.ResumeDisconnectedAt");
        PlayerPrefs.Save();
#endif
    }

    private void ClearResumeToken()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        MMWebSocketSaveResumeToken(gameObject.name, "");
#else
        PlayerPrefs.DeleteKey("MatheMonster.ResumeToken");
        PlayerPrefs.DeleteKey("MatheMonster.ResumeDisconnectedAt");
        PlayerPrefs.Save();
#endif
    }

    /// <summary>
    /// True while a saved reconnect token is still inside the server's
    /// 90-second disconnected-player grace period.
    /// </summary>
    public static bool HasSavedResumeToken()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        return MMWebSocketHasResumeToken() != 0;
#else
        string token = PlayerPrefs.GetString("MatheMonster.ResumeToken", "");
        if (string.IsNullOrEmpty(token)) return false;

        string disconnectedText = PlayerPrefs.GetString("MatheMonster.ResumeDisconnectedAt", "");
        if (long.TryParse(disconnectedText, out long disconnectedAt) &&
            DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - disconnectedAt >= 90000)
        {
            PlayerPrefs.DeleteKey("MatheMonster.ResumeToken");
            PlayerPrefs.DeleteKey("MatheMonster.ResumeDisconnectedAt");
            PlayerPrefs.Save();
            return false;
        }
        return true;
#endif
    }

    private static void MarkResumeDisconnected()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        MMWebSocketMarkResumeDisconnected();
#else
        if (!string.IsNullOrEmpty(PlayerPrefs.GetString("MatheMonster.ResumeToken", "")))
        {
            PlayerPrefs.SetString("MatheMonster.ResumeDisconnectedAt",
                DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString());
            PlayerPrefs.Save();
        }
#endif
    }

    public async Task DisconnectForMainMenuAsync()
    {
        // Do not send LeaveMatch: closing the socket starts the server's
        // 90-second reconnect grace period instead of deleting the player.
        if (_inQueue)
        {
            try
            {
                await SendMessageAsync(new ClientMessage { type = GameProtocol.LeaveQueue },
#if UNITY_WEBGL && !UNITY_EDITOR
                    default
#else
                    _cancellation != null ? _cancellation.Token : CancellationToken.None
#endif
                );
            }
            catch { }
        }

        MarkResumeDisconnected();
        await DisposeSocketAsync();
        _matchId = "";
        _playerId = "";
        _activePlayerId = "";
        _inLobby = false;
        _inQueue = false;
        _queueStatus = "";
        _isHost = false;
        _isReady = false;
        _lobbyPlayers = Array.Empty<string>();
        _playerRacks = Array.Empty<PlayerRackSummary>();
        _lobbyPlayerIds = Array.Empty<string>();
        _lobbyHostPlayerId = "";
        _lobbyReady = Array.Empty<bool>();
        _lobbyConnected = Array.Empty<bool>();
        _revision = -1;
        _privateRevision = -1;
        _commandPending = false;
        _connectionRequested = false;
        SetBagCount(BagKind.Regular, -1);
        SetBagCount(BagKind.Monster, -1);
        _status = "Disconnected. Reconnect is available for 90 seconds.";
    }

    public async void Disconnect()
    {
        if (IsConnected)
        {
            try
            {
                await SendMessageAsync(new ClientMessage
                {
                    type = GameProtocol.LeaveMatch,
                    matchId = _matchId
                },
#if UNITY_WEBGL && !UNITY_EDITOR
                default
#else
                _cancellation != null ? _cancellation.Token : CancellationToken.None
#endif
                );
            }
            catch { }
        }
        ClearResumeToken();
        await DisposeSocketAsync();
        SetMultiplayerMenuActive(true);
        _matchId = "";
        _playerId = "";
        _activePlayerId = "";
        _inLobby = false;
        _inQueue = false;
        _queueStatus = "";
        _isHost = false;
        _isReady = false;
        _lobbyPlayers = Array.Empty<string>();
        _playerRacks = Array.Empty<PlayerRackSummary>();
        _lobbyPlayerIds = Array.Empty<string>();
        _lobbyHostPlayerId = "";
        _lobbyReady = Array.Empty<bool>();
        _lobbyConnected = Array.Empty<bool>();
        _revision = -1;
        _privateRevision = -1;
        _commandPending = false;
        _connectionRequested = false;
        SetBagCount(BagKind.Regular, -1);
        SetBagCount(BagKind.Monster, -1);
        _status = "Disconnected.";
    }

    private async Task DisposeSocketAsync()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        _pendingInitialRequest = null;
        _browserSocketOpen = false;
        MMWebSocketClose(gameObject.name);
        await Task.CompletedTask;
#else
        if (_cancellation != null)
        {
            _cancellation.Cancel();
            _cancellation.Dispose();
            _cancellation = null;
        }

        if (_socket != null)
        {
            try
            {
                if (_socket.State == WebSocketState.Open ||
                    _socket.State == WebSocketState.CloseReceived)
                    await _socket.CloseAsync(
                        WebSocketCloseStatus.NormalClosure,
                        "Client disconnected",
                        CancellationToken.None);
            }
            catch
            {
                _socket.Abort();
            }
            _socket.Dispose();
            _socket = null;
        }
#endif
    }

    private void OnDestroy()
    {
        MarkResumeDisconnected();
        if (Instance == this) Instance = null;
        _ = DisposeSocketAsync();
    }
}
