using System.Net.WebSockets;
using System.Text.Json;
using MatheMonster.Multiplayer;

namespace MatheMonster.Server;

/// <summary>
/// Temporary in-memory match used to prove the transport and authority model.
/// This is not yet connected to MatheMonster's real board or math rules.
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
    private readonly List<BallState> _balls = new()
    {
        new BallState { id = "ball-1", content = "2", x = 0, y = 0 },
        new BallState { id = "ball-2", content = "+", x = 1, y = 0 },
        new BallState { id = "ball-3", content = "3", x = 2, y = 0 }
    };

    private long _revision;
    private string _activePlayerId = "";

    public string MatchId { get; }

    public MatchSession(string matchId) => MatchId = matchId;

    public async Task<bool> JoinAsync(string playerId, string playerName, WebSocket socket)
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

            _players[playerId] = new PlayerConnection
            {
                Name = string.IsNullOrWhiteSpace(playerName) ? "Player" : playerName.Trim(),
                Socket = socket
            };

            if (string.IsNullOrEmpty(_activePlayerId))
                _activePlayerId = playerId;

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

            if (command.expectedRevision != _revision)
            {
                await SendErrorToPlayerAsync(playerId, "Outdated board revision. Request the latest state.");
                return;
            }

            if (playerId != _activePlayerId)
            {
                await SendErrorToPlayerAsync(playerId, "It is not your turn.");
                return;
            }

            switch (command.type)
            {
                case GameProtocol.MoveBall:
                    var ball = _balls.FirstOrDefault(b => b.id == command.ballId);
                    if (ball == null)
                    {
                        await SendErrorToPlayerAsync(playerId, "Ball not found.");
                        return;
                    }

                    if (_balls.Any(b => b.id != ball.id && b.x == command.x && b.y == command.y))
                    {
                        await SendErrorToPlayerAsync(playerId, "Destination cell is occupied.");
                        return;
                    }

                    ball.x = command.x;
                    ball.y = command.y;
                    break;

                case GameProtocol.EndTurn:
                    var nextPlayer = _players.Keys.FirstOrDefault(id => id != _activePlayerId);
                    if (nextPlayer == null)
                    {
                        await SendErrorToPlayerAsync(playerId, "Waiting for another player to join.");
                        return;
                    }

                    _activePlayerId = nextPlayer;
                    break;

                default:
                    await SendErrorToPlayerAsync(playerId, "Unknown command type.");
                    return;
            }

            _revision++;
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
            // Keep the player slot and board in memory for this prototype.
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
        var message = new ServerMessage
        {
            type = GameProtocol.State,
            matchId = MatchId,
            revision = _revision,
            activePlayerId = _activePlayerId,
            players = _players.Select(p => p.Value.Name).ToArray(),
            balls = _balls.Select(b => new BallState
            {
                id = b.id,
                content = b.content,
                x = b.x,
                y = b.y
            }).ToArray()
        };

        foreach (var player in _players.Values.ToArray())
            await SendDirectAsync(player.Socket, message, player.SendLock);
    }

    private Task SendErrorToPlayerAsync(string playerId, string message)
    {
        if (!_players.TryGetValue(playerId, out var player))
            return Task.CompletedTask;

        return SendDirectAsync(player.Socket, new ServerMessage
        {
            type = GameProtocol.Error,
            matchId = MatchId,
            revision = _revision,
            activePlayerId = _activePlayerId,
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