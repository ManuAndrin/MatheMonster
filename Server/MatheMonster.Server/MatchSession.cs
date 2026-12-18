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

    private readonly GameMatchState _state;

    public string MatchId { get; }

    public MatchSession(
        string matchId,
        GameBoardState initialSharedBoard = null,
        GameBagState initialBag = null)
    {
        MatchId = matchId;
        _state = new GameMatchState
        {
            sharedBoard = initialSharedBoard == null
                ? new GameBoardState()
                : initialSharedBoard.Clone(),
            bag = initialBag == null
                ? new GameBagState()
                : initialBag.Clone()
        };

        if (!PlayModeStateValidator.ValidateSharedBoardAndBag(
                _state.sharedBoard, _state.bag, out string validationError))
            throw new ArgumentException(validationError, nameof(initialSharedBoard));
    }

    public async Task<bool> JoinAsync(
        string playerId,
        string playerName,
        WebSocket socket,
        GamePlayerState initialPrivateState = null)
    {
        await _gate.WaitAsync();
        try
        {
            if (_players.Count >= 2)
            {
                await SendDirectAsync(socket, new ServerMessage
                {
                    type = GameProtocol.Error,
                    matchId = MatchId,
                    message = "This test match already has two players."
                });
                return false;
            }

            var playerStates = _state.players?.ToList() ?? new List<GamePlayerState>();
            GamePlayerState playerState = initialPrivateState == null
                ? new GamePlayerState(playerId)
                : initialPrivateState.Clone();
            playerState.playerId = playerId;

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

            if (playerId != _state.activePlayerId)
            {
                await SendErrorToPlayerAsync(playerId, "It is not your turn.");
                return;
            }

            if (command.type == GameProtocol.EndTurn)
            {
                var nextPlayer = _players.Keys.FirstOrDefault(id => id != _state.activePlayerId);
                if (nextPlayer == null)
                {
                    await SendErrorToPlayerAsync(playerId, "Waiting for another player to join.");
                    return;
                }

                _state.activePlayerId = nextPlayer;
            }
            else if (!PlayModeCommandProcessor.TryApply(_state, playerId, command, out string commandError))
            {
                await SendErrorToPlayerAsync(playerId, commandError);
                return;
            }

            _state.revision++;
            await BroadcastStateAsync();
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

    private async Task BroadcastStateAsync()
    {
        string[] playerNames = _players.Values.Select(p => p.Name).ToArray();

        // Build a separate state message for each recipient. Shared board data
        // is identical, but privatePlayerState is filtered to the recipient.
        foreach (var pair in _players.ToArray())
        {
            if (!_state.TryGetPlayer(pair.Key, out GamePlayerState ownState))
                continue;

            var sharedBoard = _state.sharedBoard?.Clone() ?? new GameBoardState();
            var message = new ServerMessage
            {
                type = GameProtocol.State,
                matchId = MatchId,
                playerId = pair.Key,
                revision = _state.revision,
                activePlayerId = _state.activePlayerId,
                regularBagRemaining = _state.bag?.GetRemainingCount(GameBagKind.Regular) ?? 0,
                monsterBagRemaining = _state.bag?.GetRemainingCount(GameBagKind.Monster) ?? 0,
                players = playerNames,
                sharedBoard = sharedBoard,
                privatePlayerState = ownState.Clone(),
                // Kept temporarily for the existing smoke test and older
                // prototype consumers; this mirrors only the public board.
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

            await SendDirectAsync(pair.Value.Socket, message, pair.Value.SendLock);
        }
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
