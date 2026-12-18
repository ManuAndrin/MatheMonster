using System;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MatheMonster.GameCore;
using MatheMonster.Multiplayer;
using UnityEngine;

/// <summary>
/// Unity-side WebSocket client for the authoritative Play Mode server.
/// It owns matchmaking, protocol revisions and applying server snapshots.
/// </summary>
public sealed class PlayModeMultiplayerClient : MonoBehaviour
{
    public static PlayModeMultiplayerClient Instance { get; private set; }

    private const int ProtocolVersion = GameProtocol.CurrentVersion;
    private GameModeContext _context;
    private ClientWebSocket _socket;
    private CancellationTokenSource _cancellation;
    private readonly SemaphoreSlim _sendLock = new SemaphoreSlim(1, 1);
    private string _serverUrl = "ws://127.0.0.1:5080/ws";
    private string _playerName = "Player";
    private string _joinMatchId = "";
    private string _matchId = "";
    private string _playerId = "";
    private string _status = "Not connected";
    private string _lastError = "";
    private long _revision = -1;
    private long _privateRevision = -1;
    private bool _busy;
    private bool _showPanel = true;
    private Rect _window = new Rect(12f, 12f, 360f, 260f);

    public bool IsConnected => _socket != null && _socket.State == WebSocketState.Open &&
                               !string.IsNullOrEmpty(_matchId) && !string.IsNullOrEmpty(_playerId);
    public string MatchId => _matchId;
    public string PlayerId => _playerId;
    public long Revision => _revision;
    public long PrivateRevision => _privateRevision;

    public void Initialize(GameModeContext context)
    {
        _context = context;
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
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
            GUILayout.Label("Match ID: " + _matchId);
            GUILayout.Label("Player ID: " + _playerId);
            GUILayout.Label("Revision: " + _revision + " / private " + _privateRevision);
            if (GUILayout.Button("Copy Match ID"))
                GUIUtility.systemCopyBuffer = _matchId;
            if (GUILayout.Button("Disconnect"))
                Disconnect();
        }
        else
        {
            GUILayout.Space(4f);
            GUI.enabled = !_busy;
            if (GUILayout.Button("Create Match"))
                CreateMatch();
            GUILayout.Label("Join an existing match");
            _joinMatchId = GUILayout.TextField(_joinMatchId);
            if (GUILayout.Button("Join Match"))
                JoinMatch();
            GUI.enabled = true;
        }

        if (_busy) GUILayout.Label("Connecting...");
        GUILayout.Label(_status);
        if (!string.IsNullOrEmpty(_lastError))
            GUILayout.Label("Error: " + _lastError);
        GUILayout.EndVertical();
        GUI.DragWindow(new Rect(0f, 0f, 10000f, 24f));
    }

    public async void CreateMatch()
    {
        if (_busy || IsConnected) return;
        if (_context == null || _context.MainBoard == null || _context.MiniBoard == null ||
            _context.Rack == null || BagManager.Instance == null)
        {
            _lastError = "Play Mode is not fully initialized yet.";
            return;
        }

        ClientMessage request = new ClientMessage
        {
            type = GameProtocol.CreateMatch,
            playerName = CleanPlayerName(),
            initialSharedBoard = GridBoardStateAdapter.Capture(_context.MainBoard),
            initialPrivatePlayerState = CapturePrivatePlayerState(),
            initialBag = BagStateAdapter.Capture(BagManager.Instance)
        };

        await ConnectAndSendAsync(request);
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

    private string CleanPlayerName()
    {
        return string.IsNullOrWhiteSpace(_playerName) ? "Player" : _playerName.Trim();
    }

    private GamePlayerState CapturePrivatePlayerState()
    {
        var state = new GamePlayerState("pending");
        state.rack = RackStateAdapter.Capture(_context.Rack);
        state.miniBoard = GridBoardStateAdapter.Capture(_context.MiniBoard);
        return state;
    }

    private async Task ConnectAndSendAsync(ClientMessage request)
    {
        _busy = true;
        _lastError = "";
        _status = "Connecting to server...";
        _cancellation = new CancellationTokenSource();
        _socket = new ClientWebSocket();

        try
        {
            if (!Uri.TryCreate(_serverUrl.Trim(), UriKind.Absolute, out Uri endpoint) ||
                (endpoint.Scheme != "ws" && endpoint.Scheme != "wss"))
                throw new InvalidOperationException("Server URL must start with ws:// or wss://.");

            await _socket.ConnectAsync(endpoint, _cancellation.Token);
            _status = "Connected to server; waiting for match state...";
            _ = ReceiveLoopAsync(_cancellation.Token);
            await SendMessageAsync(request, _cancellation.Token);
        }
        catch (Exception exception)
        {
            _lastError = exception.Message;
            _status = "Connection failed.";
            await DisposeSocketAsync();
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task SendMessageAsync(ClientMessage message, CancellationToken token)
    {
        if (_socket == null || _socket.State != WebSocketState.Open)
            throw new InvalidOperationException("Not connected to the multiplayer server.");

        byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(message));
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
    }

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
            _lastError = exception.Message;
            _status = "Connection interrupted.";
        }
    }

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
            _lastError = message.message;
            _status = "Server rejected the request.";
            return;
        }

        if (message.type != GameProtocol.State) return;

        _matchId = message.matchId;
        _playerId = message.playerId;
        _revision = message.revision;
        _privateRevision = message.privateRevision;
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

    public bool DrawFromBag(BagKind kind)
    {
        if (!IsConnected || _busy) return false;
        var command = CreateCommand(GameProtocol.DrawFromBag);
        command.bagKind = (int)kind;
        SendCommandAsync(command);
        return true;
    }

    private ClientMessage CreateCommand(string type)
    {
        return new ClientMessage
        {
            type = type,
            matchId = _matchId,
            commandId = Guid.NewGuid().ToString("N"),
            expectedRevision = _revision,
            expectedPrivateRevision = _privateRevision
        };
    }

    private async void SendCommandAsync(ClientMessage command)
    {
        try
        {
            await SendMessageAsync(command, _cancellation.Token);
        }
        catch (Exception exception)
        {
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

    public void Disconnect()
    {
        _ = DisposeSocketAsync();
        _matchId = "";
        _playerId = "";
        _revision = -1;
        _privateRevision = -1;
        SetBagCount(BagKind.Regular, -1);
        SetBagCount(BagKind.Monster, -1);
        _status = "Disconnected.";
    }

    private async Task DisposeSocketAsync()
    {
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
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        Disconnect();
    }
}
