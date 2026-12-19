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
    private string _    private async Task ConnectAndSendAsync(ClientMessage request)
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

