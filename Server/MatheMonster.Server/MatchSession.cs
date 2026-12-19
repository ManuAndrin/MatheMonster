using System.Net.WebSockets;
using System.Text.Json;
using MatheMonster.Multiplayer;
using MatheMonster.GameCore;

namespace MatheMonster.Server;

/// <summary>
/// In-memory authoritative Play Mode match. The server owns the shared board,
/// remaining bag pools and each player's private rack and mini board. Unity
/// clients receive public state plus only their own private player state.
/// </summary>
public sealed class MatchSession
{
    private sealed class PlayerConnection
    {
        public required string Name { get; init; }
        public required WebSocket Socket { get; init; }
        public SemaphoreSlim SendLock { get; } = new(1, 1);
    }

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<string, PlayerConnection> _players = new();
    private readonly List<string> _playerOrder = new();
    private readonly int _maxPlayers;

    private readonly GameMatchState _state;

    public string MatchId { get; }
    public int MaxPlayers => _maxPlayers;

    public MatchSession(
        string matchId,
        GameBoardState? initialSharedBoard = null,
        GameBagState? initialBag = null,
        int maxPlayers = 2)
    {
        if (maxPlayers < 2 || maxPlayers > 4)
            throw new ArgumentOutOfRangeException(nameof(maxPlayers), "Match capacity must be between 2 and 4.");

        MatchId = matchId;
        _maxPlayers = maxPlayers;
        _state = new GameMatchState
        {
            sharedBoard = initialSharedBoard == null
                ? new GameBoardState()
                : initialSharedBoard.Clone(),
            bag = initialBag == null
                ? new GameBagState()
                : initialBag.Clone()
        };

        NormalizeVariableText(_state.sharedBoard);

        if (!PlayModeStateValidator.ValidateSharedBoardAndBag(
                _state.sharedBoard, _state.bag, out string validationError))
            throw new ArgumentException(validationError, nameof(initialSharedBoard));
    }

    public async Task<bool> JoinAsync(
        string playerId,
        string playerName,
        WebSocket socket,
        GamePlayerState? initialPrivateState = null)
    {
        await _gate.WaitAsync();
        try
        {
            if (_players.Count >= _maxPlayers)
            {
                await SendDirectAsync(socket, new ServerMessage
                {
                    type = GameProtocol.Error,
                    matchId = MatchId,
                    message = "This match is full."
                });
                return false;
            }

            var playerStates = _state.players?.ToList() ?? new List<GamePlayerState>();
            GamePlayerState playerState = initialPrivateState == null
                ? new GamePlayerState(playerId)
                : initialPrivateState.Clone();
            playerState.playerId = playerId;
            NormalizeVariableText(playerState.miniBoard);

            if (!PlayModeStateValidator.ValidatePlayerState(
                    playerState, _state.sharedBoard, playerStates, out string validationError))
            {
                await SendDirectAsync(socket, new ServerMessage
                {
                    type = GameProtocol.Error,
                    matchId = MatchId,
                    message = validationError
                });
                return false;
            }

            _players[playerId] = new PlayerConnection
            {
                Name = string.IsNullOrWhiteSpace(playerName) ? "Player" : playerName.Trim(),
                Socket = socket
            };

            playerStates.Add(playerState);
            _state.players = playerStates.ToArray();
            _playerOrder.Add(playerId);

            if (string.IsNullOrEmpty(_state.activePlayerId))
                _state.activePlayerId = playerId;

            await BroadcastStateAsync();
            return true;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task HandleCommandAsync(string playerId, ClientMessage command)
    {
        await _gate.WaitAsync();
        try
        {
            if (!_players.ContainsKey(playerId))
                return;

            if (command.expectedRevision != _state.revision)
            {
                await SendErrorToPlayerAsync(playerId, "Outdated match revision. Request the latest state.");
                return;
            }

            if (playerId != _state.activePlayerId &&
                !GameProtocol.IsPrivateTurnAction(command))
            {
                await SendErrorToPlayerAsync(playerId, "It is not your turn.");
                return;
            }

            if (!_state.TryGetPlayer(playerId, out GamePlayerState ownState))
                return;

            if (command.expectedPrivateRevision >= 0 &&
                command.expectedPrivateRevision != ownState.privateRevision)
            {
                await SendErrorToPlayerAsync(playerId, "Outdated private player state. Request your latest state.");
                return;
            }

            bool publicChanged;
            bool privateChanged = false;

            if (command.type == GameProtocol.EndTurn)
            {
                if (_playerOrder.Count < 2)
                {
                    await SendErrorToPlayerAsync(playerId, "Waiting for another player to join.");
                    return;
                }

                int activeIndex = _playerOrder.IndexOf(_state.activePlayerId);
                if (activeIndex < 0)
                    activeIndex = _playerOrder.IndexOf(playerId);

                int nextIndex = (activeIndex + 1) % _playerOrder.Count;
                _state.activePlayerId = _playerOrder[nextIndex];
                publicChanged = true;
            }
            else if (!PlayModeCommandProcessor.TryApply(
                         _state, playerId, command,
                         out publicChanged, out privateChanged, out string commandError))
            {
                await SendErrorToPlayerAsync(playerId, commandError);
                return;
            }

            if (privateChanged)
                ownState.privateRevision++;

            if (publicChanged)
            {
                _state.revision++;
                await BroadcastStateAsync();
            }
            else if (privateChanged && _players.TryGetValue(playerId, out PlayerConnection? ownConnection) && ownConnection != null)
            {
                await SendStateToPlayerAsync(playerId, ownConnection);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task DisconnectAsync(string playerId)
    {
        await _gate.WaitAsync();
        try
        {
            // Keep the player slot and all match data in memory for this prototype.
            // Reconnection identity and timeouts will be added in a later step.
            if (_players.TryGetValue(playerId, out var player))
                player.Socket.Abort();
        }
        finally
        {
            _gate.Release();
        }
    }

    private static void NormalizeVariableText(GameBoardState board)
    {
        if (board?.balls == null) return;
        foreach (GameBallState ball in board.balls)
            ball?.SyncVariableFromText();
    }

    private async Task BroadcastStateAsync()
    {
        foreach (var pair in _players.ToArray())
        {
            if (_state.TryGetPlayer(pair.Key, out GamePlayerState ownState))
                await SendStateToPlayerAsync(pair.Key, pair.Value, ownState);
        }
    }

    private Task SendStateToPlayerAsync(string playerId, PlayerConnection connection)
    {
        if (!_state.TryGetPlayer(playerId, out GamePlayerState ownState))
            return Task.CompletedTask;

        return SendStateToPlayerAsync(playerId, connection, ownState);
    }

    private Task SendStateToPlayerAsync(
        string playerId, PlayerConnection connection, GamePlayerState ownState)
    {
        var sharedBoard = _state.sharedBoard?.Clone() ?? new GameBoardState();
        var message = new ServerMessage
        {
            type = GameProtocol.State,
            matchId = MatchId,
            playerId = playerId,
            revision = _state.revision,
            privateRevision = ownState.privateRevision,
            activePlayerId = _state.activePlayerId,
            regularBagRemaining = _state.bag?.GetRemainingCount(GameBagKind.Regular) ?? 0,
            monsterBagRemaining = _state.bag?.GetRemainingCount(GameBagKind.Monster) ?? 0,
            players = _players.Values.Select(p => p.Name).ToArray(),
            sharedBoard = sharedBoard,
            privatePlayerState = ownState.Clone(),
            // Legacy compatibility: this mirrors only the public board.
            balls = (sharedBoard.balls ?? Array.Empty<GameBallState>())
                .Where(b => b != null)
                .Select(b => new BallState
                {
                    id = b.id,
                    content = b.content,
                    x = b.x,
                    y = b.y
                }).ToArray()
        };

        return SendDirectAsync(connection.Socket, message, connection.SendLock);
    }

    private Task SendErrorToPlayerAsync(string playerId, string message)
    {
        if (!_players.TryGetValue(playerId, out var player))
            return Task.CompletedTask;

        return SendDirectAsync(player.Socket, new ServerMessage
        {
            type = GameProtocol.Error,
            matchId = MatchId,
            playerId = playerId,
            revision = _state.revision,
            privateRevision = _state.TryGetPlayer(playerId, out GamePlayerState ownState)
                ? ownState.privateRevision : 0,
            activePlayerId = _state.activePlayerId,
            message = message
        }, player.SendLock);
    }

    private static async Task SendDirectAsync(
        WebSocket socket,
        ServerMessage message,
        SemaphoreSlim? sendLock = null)
    {
        if (socket.State != WebSocketState.Open)
            return;

        if (sendLock != null)
            await sendLock.WaitAsync();

        try
        {
            if (socket.State != WebSocketState.Open)
                return;

            var bytes = JsonSerializer.SerializeToUtf8Bytes(message, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                IncludeFields = true
            });

            await socket.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None);
        }
        catch (WebSocketException)
        {
            // A disconnected client will be handled by the connection loop.
        }
        finally
        {
            sendLock?.Release();
        }
    }
}
