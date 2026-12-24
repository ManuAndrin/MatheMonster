using System.Net.WebSockets;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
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
        public required WebSocket Socket { get; set; }
        public required string ResumeTokenHash { get; set; }
        public DateTime? DisconnectedAtUtc { get; set; }
        public bool IsConnected => DisconnectedAtUtc == null && Socket.State == WebSocketState.Open;
        public SemaphoreSlim SendLock { get; } = new(1, 1);
    }

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<string, PlayerConnection> _players = new();
    private readonly List<string> _playerOrder = new();
    private int _maxPlayers;
    private readonly bool _requireLobby;
    private readonly HashSet<string> _readyPlayers = new();
    private string _hostPlayerId = "";
    private string _bagSetId = "default-level-one";
    private string _bagSetName = "Level One";
    private bool _started;

    private readonly GameMatchState _state;

    public string MatchId { get; }
    public int MaxPlayers => _maxPlayers;
    public bool IsStarted => _started;
    public bool IsCustomLobby => _requireLobby && !_started;

    public MatchSession(
        string matchId,
        GameBoardState? initialSharedBoard = null,
        GameBagState? initialBag = null,
        int maxPlayers = 2,
        bool requireLobby = false,
        string bagSetId = "default-level-one",
        string bagSetName = "Level One")
    {
        if (maxPlayers < 2 || maxPlayers > 4)
            throw new ArgumentOutOfRangeException(nameof(maxPlayers), "Match capacity must be between 2 and 4.");

        MatchId = matchId;
        _maxPlayers = maxPlayers;
        _requireLobby = requireLobby;
        _bagSetId = string.IsNullOrWhiteSpace(bagSetId) ? "default-level-one" : bagSetId.Trim();
        _bagSetName = string.IsNullOrWhiteSpace(bagSetName) ? "Level One" : bagSetName.Trim();
        _started = !requireLobby;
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
            if ((_requireLobby && _started) || _players.Count >= _maxPlayers)
            {
                await SendDirectAsync(socket, new ServerMessage
                {
                    type = GameProtocol.Error,
                    matchId = MatchId,
                    message = _started ? "This match has already started." : "This match is full."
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

            string resumeToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            _players[playerId] = new PlayerConnection
            {
                Name = string.IsNullOrWhiteSpace(playerName) ? "Player" : playerName.Trim(),
                Socket = socket,
                ResumeTokenHash = HashResumeToken(resumeToken)
            };

            playerStates.Add(playerState);
            _state.players = playerStates.ToArray();
            _playerOrder.Add(playerId);

            if (string.IsNullOrEmpty(_hostPlayerId))
                _hostPlayerId = playerId;

            if (string.IsNullOrEmpty(_state.activePlayerId))
                _state.activePlayerId = playerId;

            if (_requireLobby)
                await SendLobbyStateToPlayerAsync(playerId, _players[playerId], resumeToken);
            else
                await SendStateToPlayerAsync(playerId, _players[playerId], resumeToken);
            if (_requireLobby) await BroadcastLobbyStateAsync();
            else await BroadcastStateAsync();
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

            bool traceGameplay = command.type == GameProtocol.MoveBoardBall ||
                                 command.type == GameProtocol.MoveBall ||
                                 command.type == GameProtocol.SetBallFacing;
            if (traceGameplay)
                Console.WriteLine("[MM MP Server] Received type=" + command.type +
                    " player=" + playerId + " ball=" + command.ballId +
                    " board=" + command.boardId + " source=" + command.sourceBoardId +
                    " target=" + command.targetBoardId + " facing=" + command.facing +
                    " expectedRevision=" + command.expectedRevision +
                    " actualRevision=" + _state.revision);

            if (command.type == GameProtocol.SetReady)
            {
                if (!_requireLobby || _started)
                {
                    await SendErrorToPlayerAsync(playerId, "The lobby is no longer accepting ready changes.");
                    return;
                }

                if (command.ready) _readyPlayers.Add(playerId);
                else _readyPlayers.Remove(playerId);
                await BroadcastLobbyStateAsync();
                return;
            }

            if (command.type == GameProtocol.StartMatch)
            {
                if (!_requireLobby || _started)
                {
                    await SendErrorToPlayerAsync(playerId, "This match cannot be started from its current state.");
                    return;
                }
                if (playerId != _hostPlayerId)
                {
                    await SendErrorToPlayerAsync(playerId, "Only the host can start the match.");
                    return;
                }
                // A custom lobby may be started solo. With multiple players,
                // every player currently in the lobby must be connected.
                if (_players.Count < 1 || _players.Values.Any(player => !player.IsConnected))
                {
                    await SendErrorToPlayerAsync(playerId, "All players must be connected before the match can start.");
                    return;
                }
                _started = true;
                await BroadcastMatchStartedAsync();
                await BroadcastStateAsync();
                return;
            }

            if (command.type == GameProtocol.SetLobbyCapacity)
            {
                if (!_requireLobby || _started || playerId != _hostPlayerId)
                {
                    await SendErrorToPlayerAsync(playerId, "Only the host can change the capacity of an open lobby.");
                    return;
                }
                if (command.maxPlayers < 2 || command.maxPlayers > 4 || command.maxPlayers < _players.Count)
                {
                    await SendErrorToPlayerAsync(playerId, "Lobby capacity must be 2–4 and cannot be lower than the current player count.");
                    return;
                }
                _maxPlayers = command.maxPlayers;
                await BroadcastLobbyStateAsync();
                return;
            }

            if (command.type == GameProtocol.SetLobbyBagSet)
            {
                if (!_requireLobby || _started || playerId != _hostPlayerId)
                {
                    await SendErrorToPlayerAsync(playerId, "Only the host can change the bag set in an open custom lobby.");
                    return;
                }
                if (string.IsNullOrWhiteSpace(command.bagSetId) || command.bagSetId.Length > 64 ||
                    command.initialBag == null)
                {
                    await SendErrorToPlayerAsync(playerId, "Choose a valid bag set.");
                    return;
                }
                if (!PlayModeStateValidator.ValidateSharedBoardAndBag(
                        _state.sharedBoard, command.initialBag, out string bagSetError))
                {
                    await SendErrorToPlayerAsync(playerId, "Invalid bag set: " + bagSetError);
                    return;
                }

                _bagSetId = command.bagSetId.Trim();
                string cleanBagSetName = (command.bagSetName ?? "").Trim();
                _bagSetName = string.IsNullOrEmpty(cleanBagSetName)
                    ? "Custom bag set" : cleanBagSetName.Substring(0, Math.Min(64, cleanBagSetName.Length));
                _state.bag = command.initialBag.Clone();
                await BroadcastLobbyStateAsync();
                return;
            }

            if (command.type == GameProtocol.LeaveMatch)
            {
                await RemovePlayerAsync(playerId);
                return;
            }

            if (!_started)
            {
                await SendErrorToPlayerAsync(playerId, "The match has not started yet.");
                return;
            }

            // Out-of-turn rack and bag actions are validated against the
            // player's private revision and the current authoritative objects.
            // They must not fail just because another player acted moments ago.
            if (command.expectedRevision != _state.revision &&
                !GameProtocol.IsPrivateTurnAction(command))
            {
                if (traceGameplay)
                    Console.WriteLine("[MM MP Server] Rejected: outdated public revision.");
                await SendErrorToPlayerAsync(playerId, "Outdated match revision. Request the latest state.");
                return;
            }

            if (playerId != _state.activePlayerId &&
                !GameProtocol.IsPrivateTurnAction(command))
            {
                if (traceGameplay)
                    Console.WriteLine("[MM MP Server] Rejected: not active player's turn.");
                await SendErrorToPlayerAsync(playerId, "It is not your turn.");
                return;
            }

            if (!_state.TryGetPlayer(playerId, out GamePlayerState ownState))
                return;

            if (command.expectedPrivateRevision >= 0 &&
                command.expectedPrivateRevision != ownState.privateRevision)
            {
                if (traceGameplay)
                    Console.WriteLine("[MM MP Server] Rejected: outdated private revision. expected=" +
                        command.expectedPrivateRevision + " actual=" + ownState.privateRevision);
                await SendErrorToPlayerAsync(playerId, "Outdated private player state. Request your latest state.");
                return;
            }

            bool publicChanged;
            bool privateChanged = false;

            if (command.type == GameProtocol.EndTurn)
            {
                // In a solo custom match, ending a turn simply begins the
                // next turn for the same player.
                if (_playerOrder.Count == 0 || !_players.TryGetValue(playerId, out var endingPlayer) ||
                    !endingPlayer.IsConnected)
                {
                    await SendErrorToPlayerAsync(playerId, "No active player is available to end the turn.");
                    return;
                }

                int activeIndex = _playerOrder.IndexOf(_state.activePlayerId);
                if (activeIndex < 0)
                    activeIndex = _playerOrder.IndexOf(playerId);

                for (int offset = 1; offset <= _playerOrder.Count; offset++)
                {
                    string candidateId = _playerOrder[(activeIndex + offset) % _playerOrder.Count];
                    if (_players.TryGetValue(candidateId, out var candidate) && candidate.IsConnected)
                    {
                        _state.activePlayerId = candidateId;
                        break;
                    }
                }
                publicChanged = true;
            }
            else if (!PlayModeCommandProcessor.TryApply(
                         _state, playerId, command,
                         out publicChanged, out privateChanged, out string commandError))
            {
                if (traceGameplay)
                    Console.WriteLine("[MM MP Server] Rejected by command processor: " + commandError);
                await SendErrorToPlayerAsync(playerId, commandError);
                return;
            }

            if (traceGameplay)
                Console.WriteLine("[MM MP Server] Applied type=" + command.type +
                    " publicChanged=" + publicChanged + " privateChanged=" + privateChanged);

            if (privateChanged)
                ownState.privateRevision++;
            if (GameProtocol.IsMiniBoardAction(command))
                ownState.miniBoardRevision++;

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

    public async Task<string?> ResumeAsync(string resumeToken, WebSocket socket)
    {
        if (string.IsNullOrWhiteSpace(resumeToken)) return null;
        string suppliedHash = HashResumeToken(resumeToken);
        await _gate.WaitAsync();
        try
        {
            foreach (var pair in _players)
            {
                PlayerConnection player = pair.Value;
                if (player.DisconnectedAtUtc.HasValue &&
                    DateTime.UtcNow - player.DisconnectedAtUtc.Value >= TimeSpan.FromSeconds(90))
                    continue;
                byte[] expected = Convert.FromHexString(player.ResumeTokenHash);
                byte[] supplied = Convert.FromHexString(suppliedHash);
                if (!CryptographicOperations.FixedTimeEquals(expected, supplied)) continue;
                WebSocket previousSocket = player.Socket;
                string rotatedResumeToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
                player.ResumeTokenHash = HashResumeToken(rotatedResumeToken);
                player.Socket = socket;
                player.DisconnectedAtUtc = null;
                if (string.IsNullOrEmpty(_hostPlayerId)) _hostPlayerId = pair.Key;
                if (string.IsNullOrEmpty(_state.activePlayerId)) _state.activePlayerId = pair.Key;
                if (!ReferenceEquals(previousSocket, socket) && previousSocket.State == WebSocketState.Open)
                    previousSocket.Abort();
                if (_requireLobby && !_started)
                    await SendLobbyStateToPlayerAsync(pair.Key, player, rotatedResumeToken);
                else
                    await SendStateToPlayerAsync(pair.Key, player, rotatedResumeToken);
                if (_requireLobby && !_started) await BroadcastLobbyStateAsync();
                else await BroadcastStateAsync();
                return pair.Key;
            }
            return null;
        }
        finally { _gate.Release(); }
    }

    public async Task DisconnectAsync(string playerId, WebSocket socket)
    {
        await _gate.WaitAsync();
        try
        {
            if (!_players.TryGetValue(playerId, out var player) ||
                !ReferenceEquals(player.Socket, socket) || player.DisconnectedAtUtc.HasValue)
                return;
            player.DisconnectedAtUtc = DateTime.UtcNow;
            if (_hostPlayerId == playerId)
                _hostPlayerId = _playerOrder.FirstOrDefault(id =>
                    _players.TryGetValue(id, out var candidate) && candidate.IsConnected) ?? "";
            if (_state.activePlayerId == playerId) AdvancePastDisconnectedPlayer(playerId);
            if (_requireLobby && !_started) await BroadcastLobbyStateAsync();
            else { _state.revision++; await BroadcastStateAsync(); }
        }
        finally { _gate.Release(); }
    }

    public async Task ExpireDisconnectedPlayersAsync(DateTime utcNow)
    {
        await _gate.WaitAsync();
        try
        {
            string[] expired = _players.Where(pair =>
                pair.Value.DisconnectedAtUtc.HasValue &&
                utcNow - pair.Value.DisconnectedAtUtc.Value >= TimeSpan.FromSeconds(90))
                .Select(pair => pair.Key).ToArray();
            foreach (string id in expired) await RemovePlayerCoreAsync(id);
        }
        finally { _gate.Release(); }
    }

    public async Task<LobbySummary?> GetLobbyListingAsync()
    {
        await _gate.WaitAsync();
        try
        {
            if (!_requireLobby || _started || _players.Count >= _maxPlayers || _players.Count == 0)
                return null;
            string hostName = _players.TryGetValue(_hostPlayerId, out var host) ? host.Name : "Unknown host";
            return new LobbySummary
            {
                matchId = MatchId,
                hostName = hostName,
                players = _playerOrder.Select(id => _players.TryGetValue(id, out var player) ? player.Name : "Player").ToArray(),
                currentPlayers = _players.Count,
                maxPlayers = _maxPlayers,
                bagSetId = _bagSetId,
                bagSetName = _bagSetName
            };
        }
        finally { _gate.Release(); }
    }

    public bool IsEmpty => _players.Count == 0;

    private void AdvancePastDisconnectedPlayer(string disconnectedPlayerId)
    {
        int start = _playerOrder.IndexOf(disconnectedPlayerId);
        int baseIndex = start >= 0 ? start : -1;
        for (int offset = 1; offset <= _playerOrder.Count; offset++)
        {
            if (_playerOrder.Count == 0) break;
            string id = _playerOrder[(baseIndex + offset) % _playerOrder.Count];
            if (_players.TryGetValue(id, out var candidate) && candidate.IsConnected)
            { _state.activePlayerId = id; return; }
        }
        _state.activePlayerId = "";
    }

    private static string HashResumeToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private async Task RemovePlayerAsync(string playerId)
    {
        await RemovePlayerCoreAsync(playerId);
    }

    private async Task RemovePlayerCoreAsync(string playerId)
    {
        if (!_players.Remove(playerId))
            return;

        _readyPlayers.Remove(playerId);
        _playerOrder.Remove(playerId);
        _state.players = (_state.players ?? Array.Empty<GamePlayerState>())
            .Where(p => p.playerId != playerId).ToArray();

        if (_hostPlayerId == playerId)
            _hostPlayerId = _playerOrder.FirstOrDefault(id =>
                _players.TryGetValue(id, out var candidate) && candidate.IsConnected) ?? "";

        if (_state.activePlayerId == playerId)
            AdvancePastDisconnectedPlayer(playerId);

        if (_players.Count == 0)
            return;

        if (_requireLobby && !_started)
            await BroadcastLobbyStateAsync();
        else
        {
            _state.revision++;
            await BroadcastStateAsync();
        }
    }

    private async Task BroadcastLobbyStateAsync()
    {
        foreach (var pair in _players.ToArray())
        {
            if (!pair.Value.IsConnected) continue;
            var message = new ServerMessage
            {
                type = GameProtocol.LobbyState,
                matchId = MatchId,
                playerId = pair.Key,
                hostPlayerId = _hostPlayerId,
                isHost = pair.Key == _hostPlayerId,
                isReady = _readyPlayers.Contains(pair.Key),
                lobbyStatus = "waiting",
                maxPlayers = _maxPlayers,
                bagSetId = _bagSetId,
                bagSetName = _bagSetName,
                players = _playerOrder.Select(id => _players.TryGetValue(id, out var p) ? p.Name : "Player").ToArray(),
                playerIds = _playerOrder.ToArray(),
                playerReady = _playerOrder.Select(id => _readyPlayers.Contains(id)).ToArray(),
                playerConnected = _playerOrder.Select(id => _players.TryGetValue(id, out var p) && p.IsConnected).ToArray(),
                revision = _state.revision
            };
            await SendDirectAsync(pair.Value.Socket, message, pair.Value.SendLock);
        }
    }

    private async Task BroadcastMatchStartedAsync()
    {
        foreach (var pair in _players.ToArray())
        {
            if (!pair.Value.IsConnected) continue;
            await SendDirectAsync(pair.Value.Socket, new ServerMessage
            {
                type = GameProtocol.MatchStarted,
                matchId = MatchId,
                playerId = pair.Key,
                hostPlayerId = _hostPlayerId,
                maxPlayers = _maxPlayers,
                lobbyStatus = "started"
            }, pair.Value.SendLock);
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
            if (!pair.Value.IsConnected) continue;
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

    private Task SendStateToPlayerAsync(string playerId, PlayerConnection connection, string resumeToken)
    {
        if (!_state.TryGetPlayer(playerId, out GamePlayerState ownState)) return Task.CompletedTask;
        return SendStateToPlayerAsync(playerId, connection, ownState, resumeToken);
    }

    private Task SendStateToPlayerAsync(
        string playerId, PlayerConnection connection, GamePlayerState ownState, string resumeToken = "")
    {
        var sharedBoard = _state.sharedBoard?.Clone() ?? new GameBoardState();
        var message = new ServerMessage
        {
            type = GameProtocol.State,
            matchId = MatchId,
            playerId = playerId,
            resumeToken = resumeToken,
            revision = _state.revision,
            privateRevision = ownState.privateRevision,
            miniBoardRevision = ownState.miniBoardRevision,
            activePlayerId = _state.activePlayerId,
            regularBagRemaining = _state.bag?.GetRemainingCount(GameBagKind.Regular) ?? 0,
            monsterBagRemaining = _state.bag?.GetRemainingCount(GameBagKind.Monster) ?? 0,
            players = _players.Values.Select(p => p.Name).ToArray(),
            playerRacks = _playerOrder.Select(id =>
            {
                _state.TryGetPlayer(id, out GamePlayerState rackOwner);
                _players.TryGetValue(id, out PlayerConnection? rackConnection);
                RackTileState[] rack = rackOwner?.rack ?? Array.Empty<RackTileState>();
                return new PlayerRackSummary
                {
                    playerId = id,
                    playerName = rackConnection?.Name ?? "Player",
                    monsterBallCount = rack.Count(tile => tile != null && (tile.isMonster || tile.isMultiBall)),
                    bagBallCount = rack.Count(tile => tile != null && tile.isBagBall && !tile.isMonster && !tile.isMultiBall),
                    regularBallCount = rack.Count(tile => tile != null && !tile.isBagBall && !tile.isMonster && !tile.isMultiBall)
                };
            }).ToArray(),
            playerConnected = _playerOrder.Select(id => _players.TryGetValue(id, out var p) && p.IsConnected).ToArray(),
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

    private async Task SendLobbyStateToPlayerAsync(string playerId, PlayerConnection connection, string resumeToken = "")
    {
        await SendDirectAsync(connection.Socket, new ServerMessage
        {
            type = GameProtocol.LobbyState,
            matchId = MatchId,
            playerId = playerId,
            resumeToken = resumeToken,
            hostPlayerId = _hostPlayerId,
            isHost = playerId == _hostPlayerId,
            isReady = _readyPlayers.Contains(playerId),
            lobbyStatus = "waiting",
            maxPlayers = _maxPlayers,
            bagSetId = _bagSetId,
            bagSetName = _bagSetName,
            players = _playerOrder.Select(id => _players.TryGetValue(id, out var p) ? p.Name : "Player").ToArray(),
            playerIds = _playerOrder.ToArray(),
            playerReady = _playerOrder.Select(id => _readyPlayers.Contains(id)).ToArray(),
            playerConnected = _playerOrder.Select(id => _players.TryGetValue(id, out var p) && p.IsConnected).ToArray(),
            revision = _state.revision
        }, connection.SendLock);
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
