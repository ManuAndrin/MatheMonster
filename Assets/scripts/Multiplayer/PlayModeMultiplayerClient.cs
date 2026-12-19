using System;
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
    private static extern void MMWebClipboardCopy(string gameObjectName, string text);

    private bool _browserSocketOpen;
    private ClientMessage _pendingInitialRequest;
#endif
    private string _serverUrl = "ws://127.0.0.1:5080/ws";
    private string _playerName = "Player";
    private string _joinMatchId = "";
    private int _maxPlayers = 2;
    private string _matchId = "";
    private string _playerId = "";
    private string _activePlayerId = "";
    private bool _inLobby;
    private bool _inQueue;
    private string _queueStatus = "";
    private bool _isHost;
    private bool _isReady;
    private string[] _lobbyPlayers = Array.Empty<string>();
    private string[] _lobbyPlayerIds = Array.Empty<string>();
    private string _lobbyHostPlayerId = "";
    private bool[] _lobbyReady = Array.Empty<bool>();
    private bool[] _lobbyConnected = Array.Empty<bool>();
    private int _lobbyCapacity = 2;
    private string _status = "Not connected";
    private string _lastError = "";
    private long _revision = -1;
    private long _privateRevision = -1;
    private bool _busy;
    private bool _commandPending;
    private bool _connectionRequested;
    private bool _showPanel = true;
    private bool _lastLocalActionsEnabled = true;
    public bool HasBeenInMatch { get; private set; }
    public bool IsSessionActive => _busy || _connectionRequested || IsConnected || HasBeenInMatch;
    private Rect _window = new Rect(12f, 12f, 360f, 260f);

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

    public bool IsPointerOverPanel(Vector2 screenPosition)
    {
        Vector2 guiPosition = new Vector2(screenPosition.x, Screen.height - screenPosition.y);
        Rect panel = _showPanel ? _window : new Rect(12f, 12f, 110f, 28f);
        return panel.Contains(guiPosition);
    }

    public void Initialize(GameModeContext context)
    {
        _context = context;
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
#if UNITY_WEBGL && !UNITY_EDITOR
        if (MMWebSocketHasResumeToken() != 0)
            _ = ConnectAndSendAsync(new ClientMessage { type = GameProtocol.ResumeMatch });
#else
        if (!string.IsNullOrEmpty(PlayerPrefs.GetString("MatheMonster.ResumeToken", "")))
            _ = ConnectAndSendAsync(new ClientMessage { type = GameProtocol.ResumeMatch });
#endif
    }

    private void Update()
    {
        // Bag editing changes the local BagManager, which is not authoritative
        // in a WebSocket match. Keep the local bag editor unavailable there.
        BagPanelUI bagPanel = FindFirstObjectByType<BagPanelUI>();
        if (bagPanel != null && bagPanel.enabled != !IsSessionActive)
            bagPanel.enabled = !IsSessionActive;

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
        if (!_showPanel)
        {
            if (GUI.Button(new Rect(12f, 12f, 110f, 28f), "Multiplayer"))
                _showPanel = true;
            return;
        }

        _window = GUI.Window(92817, _window, DrawWindow, "MatheMonster Multiplayer");
    }

    private void DrawWindow(int windowId)
    {
        GUILayout.BeginVertical();
        GUILayout.Label("Server WebSocket URL");
        _serverUrl = GUILayout.TextField(_serverUrl);
        GUILayout.Label("Player name");
        _playerName = GUILayout.TextField(_playerName);

        if (IsConnected)
        {
            GUILayout.Space(4f);
            GUILayout.Label("Connected");
            GUILayout.BeginHorizontal();
            GUILayout.Label("Match ID: " + _matchId);
            if (GUILayout.Button("Copy", GUILayout.Width(60f)))
                CopyMatchId();
            GUILayout.EndHorizontal();
            if (_inLobby)
            {
                GUILayout.Label("Waiting room");
                GUILayout.Label("Players: " + _lobbyPlayers.Length + " / " + _lobbyCapacity);
                for (int i = 0; i < _lobbyPlayers.Length; i++)
                {
                    bool ready = i < _lobbyReady.Length && _lobbyReady[i];
                    bool connected = i >= _lobbyConnected.Length || _lobbyConnected[i];
                    string role = _lobbyPlayers[i] + (i < _lobbyPlayerIds.Length && _lobbyPlayerIds[i] == _lobbyHostPlayerId ? " (host)" : "");
                    GUILayout.Label(role + (connected ? (ready ? " — Ready" : " — Not ready") : " — Disconnected (90s to reconnect)"));
                }

                if (GUILayout.Button(_isReady ? "Set Not Ready" : "Ready"))
                    SetReady(!_isReady);

                bool everyoneReady = _lobbyPlayers.Length >= 2 &&
                                     _lobbyReady.Length == _lobbyPlayers.Length &&
                                     Array.TrueForAll(_lobbyReady, ready => ready);
                GUI.enabled = _isHost && everyoneReady;
                if (GUILayout.Button("Start Match"))
                    StartMatch();
                GUI.enabled = true;
                GUILayout.Label(_isHost
                    ? "You are the host."
                    : "Waiting for the host to start.");
            }
            else
            {
                GUILayout.Label("Player ID: " + _playerId);
                GUILayout.Label("Revision: " + _revision + " / private " + _privateRevision);
                GUILayout.Label(IsMyTurn ? "It is your turn." : "Waiting for the other player.");
                if (IsMyTurn && GUILayout.Button("End Turn"))
                    EndTurn();
            }
            if (GUILayout.Button("Disconnect"))
                Disconnect();
        }
        else if (_inQueue)
        {
            GUILayout.Space(4f);
            GUILayout.Label("Quick Play");
            GUILayout.Label(_queueStatus);
            GUI.enabled = !_busy;
            if (GUILayout.Button("Cancel Search"))
                LeaveQueue();
            GUI.enabled = true;
        }
        else if (HasBeenInMatch)
        {
            GUILayout.Space(4f);
            GUILayout.Label("This match is no longer connected.");
            GUILayout.Label("Restart Play Mode to start or join another match.");
        }
        else
        {
            GUILayout.Space(4f);
            GUILayout.Label("Players in private match");
            int selectedCapacity = _maxPlayers - 2;
            selectedCapacity = GUILayout.SelectionGrid(selectedCapacity, new[] { "2", "3", "4" }, 3);
            _maxPlayers = selectedCapacity + 2;
            GUI.enabled = !_busy;
            if (GUILayout.Button("Create Match"))
                CreateMatch();
            GUILayout.Label("Join an existing match");
            _joinMatchId = GUILayout.TextField(_joinMatchId);
            if (GUILayout.Button("Join Match"))
                JoinMatch();
            GUILayout.Space(8f);
            GUILayout.Label("Quick Play");
            if (GUILayout.Button("Quick Play — 2 Players"))
                QuickPlay(2);
            if (GUILayout.Button("Quick Play — 4 Players"))
                QuickPlay(4);
            GUI.enabled = true;
        }

        if (_busy) GUILayout.Label("Connecting...");
        GUILayout.Label(_status);
        if (!string.IsNullOrEmpty(_lastError))
            GUILayout.Label("Error: " + _lastError);
        GUILayout.EndVertical();
        GUI.DragWindow(new Rect(0f, 0f, 10000f, 24f));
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
        if (_busy || IsConnected) return;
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
                type = GameProtocol.CreateMatch,
                playerName = CleanPlayerName(),
                maxPlayers = _maxPlayers,
                initialSharedBoard = initialMatch.sharedBoard,
                initialPrivatePlayerState = initialPlayer,
                initialBag = BagStateAdapter.Capture(BagManager.Instance)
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
        if (_busy || IsConnected || (capacity != 2 && capacity != 4)) return;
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
                queueKind = capacity == 2 ? GameProtocol.QuickPlayTwo : GameProtocol.QuickPlayFour,
                initialSharedBoard = initialMatch.sharedBoard,
                initialPrivatePlayerState = initialPlayer,
                initialBag = BagStateAdapter.Capture(BagManager.Instance)
            };

            await ConnectAndSendAsync(request);
        }
        catch (Exception exception)
        {
            _lastError = exception.Message;
            _status = "Could not prepare Quick Play state.";
        }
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
        _status = "Quick Play search cancelled.";
    }

    private string CleanPlayerName()
    {
        return string.IsNullOrWhiteSpace(_playerName) ? "Player" : _playerName.Trim();
    }

    private async Task ConnectAndSendAsync(ClientMessage request)
    {
        _busy = true;
        _connectionRequested = true;
        _lastError = "";
        _status = "Connecting to server...";

        try
        {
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
                        HandleServerMessage(message);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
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
                HandleServerMessage(message);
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
            _commandPending = false;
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
            _lobbyPlayers = message.players ?? Array.Empty<string>();
            _lobbyPlayerIds = message.playerIds ?? Array.Empty<string>();
            _lobbyHostPlayerId = message.hostPlayerId;
            _lobbyReady = message.playerReady ?? Array.Empty<bool>();
            _lobbyConnected = message.playerConnected ?? Array.Empty<bool>();
            _inLobby = true;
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

        SaveResumeToken(message.resumeToken);
        _inLobby = false;
        _inQueue = false;
        _queueStatus = "";
        _commandPending = false;
        bool isFirstMatchState = !HasBeenInMatch;
        HasBeenInMatch = true;
        _connectionRequested = false;
        _matchId = message.matchId;
        if (isFirstMatchState)
            Debug.Log("[MatheMonster Multiplayer] Match ID: " + _matchId);
        _playerId = message.playerId;
        _revision = message.revision;
        _privateRevision = message.privateRevision;
        _activePlayerId = message.activePlayerId;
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
                _context.MainBoard, _context.MiniBoard, _context.Rack);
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
        return SendGameplayCommand(command);
    }

    public bool MoveBoardBall(string ballId, string sourceBoardId, string targetBoardId, int x, int y)
    {
        var command = CreateCommand(GameProtocol.MoveBoardBall);
        if (command == null) return false;
        command.ballId = ballId;
        command.sourceBoardId = sourceBoardId;
        command.targetBoardId = targetBoardId;
        command.x = x;
        command.y = y;
        return SendGameplayCommand(command);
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
        return SendGameplayCommand(command);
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
        if (command == null || _commandPending) return false;
        if (_playerId != _activePlayerId && !GameProtocol.IsPrivateTurnAction(command))
        {
            _status = "It is not your turn.";
            return false;
        }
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
        PlayerPrefs.Save();
#endif
    }

    private void ClearResumeToken()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        MMWebSocketSaveResumeToken(gameObject.name, "");
#else
        PlayerPrefs.DeleteKey("MatheMonster.ResumeToken");
        PlayerPrefs.Save();
#endif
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
        _matchId = "";
        _playerId = "";
        _activePlayerId = "";
        _inLobby = false;
        _inQueue = false;
        _queueStatus = "";
        _isHost = false;
        _isReady = false;
        _lobbyPlayers = Array.Empty<string>();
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
        if (Instance == this) Instance = null;
        _ = DisposeSocketAsync();
    }
}
