using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using MatheMonster.Multiplayer;
using MatheMonster.Server;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://0.0.0.0:5080");

var app = builder.Build();
app.UseWebSockets();

var matches = new ConcurrentDictionary<string, MatchSession>();
var queueTwo = new List<QueueEntry>();
var queueThree = new List<QueueEntry>();
var queueFour = new List<QueueEntry>();
var queueLock = new object();
var jsonOptions = new JsonSerializerOptions
{
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    IncludeFields = true
};

app.MapGet("/", () => Results.Ok(new
{
    name = "MatheMonster Server",
    status = "running",
    protocolVersion = GameProtocol.CurrentVersion
}));

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.Map("/ws", async context =>
{
    if (!context.WebSockets.IsWebSocketRequest)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsync("WebSocket connection required.");
        return;
    }

    using var socket = await context.WebSockets.AcceptWebSocketAsync();
    var connection = new PlayerConnectionContext(Guid.NewGuid().ToString("N"), socket);

    try
    {
        while (socket.State == WebSocketState.Open)
        {
            var text = await ReceiveTextAsync(socket, context.RequestAborted);
            if (text == null)
            {
                if (socket.State == WebSocketState.CloseReceived)
                    await socket.CloseOutputAsync(
                        socket.CloseStatus ?? WebSocketCloseStatus.NormalClosure,
                        socket.CloseStatusDescription,
                        CancellationToken.None);
                break;
            }

            ClientMessage? message;
            try
            {
                message = JsonSerializer.Deserialize<ClientMessage>(text, jsonOptions);
            }
            catch (JsonException)
            {
                await SendErrorAsync(socket, "Invalid message JSON.", jsonOptions, context.RequestAborted);
                continue;
            }

            if (message == null || message.protocolVersion != GameProtocol.CurrentVersion)
            {
                await SendErrorAsync(socket, "Unsupported or missing protocol version.", jsonOptions, context.RequestAborted);
                continue;
            }

            switch (message.type)
            {
                case GameProtocol.ResumeMatch:
                    if (connection.Session != null || connection.QueueEntry != null)
                    {
                        await SendErrorAsync(socket, "This connection already belongs to a match or queue.", jsonOptions, context.RequestAborted);
                        break;
                    }
                    MatchSession? resumedSession = null;
                    string? resumedPlayerId = null;
                    foreach (MatchSession candidate in matches.Values)
                    {
                        resumedPlayerId = await candidate.ResumeAsync(message.resumeToken, socket);
                        if (resumedPlayerId != null) { resumedSession = candidate; break; }
                    }
                    if (resumedSession == null || resumedPlayerId == null)
                        await SendErrorAsync(socket, "This reconnect token is invalid or its 90-second window has expired.", jsonOptions, context.RequestAborted);
                    else
                    {
                        connection.PlayerId = resumedPlayerId;
                        connection.Session = resumedSession;
                    }
                    break;

                case GameProtocol.ListLobbies:
                {
                    if (connection.Session != null || connection.QueueEntry != null)
                    {
                        await SendErrorAsync(socket, "Leave the current match or queue before browsing custom games.", jsonOptions, context.RequestAborted);
                        break;
                    }
                    var openLobbies = new List<LobbySummary>();
                    foreach (MatchSession lobby in matches.Values)
                    {
                        LobbySummary? summary = await lobby.GetLobbyListingAsync();
                        if (summary != null) openLobbies.Add(summary);
                    }
                    await SendDirectAsync(socket, new ServerMessage
                    {
                        type = GameProtocol.LobbyList,
                        customLobbies = openLobbies.OrderBy(lobby => lobby.hostName).ToArray()
                    }, context.RequestAborted);
                    break;
                }

                case GameProtocol.CreateMatch:
                    if (connection.Session != null || connection.QueueEntry != null)
                    {
                        await SendErrorAsync(socket, "This connection already belongs to a match or queue.", jsonOptions, context.RequestAborted);
                        break;
                    }

                    try
                    {
                        string inviteCode = CreateInviteCode(matches);
                        var created = new MatchSession(
                            inviteCode,
                            message.initialSharedBoard,
                            message.initialBag,
                            message.maxPlayers,
                            requireLobby: true,
                            bagSetId: message.bagSetId,
                            bagSetName: message.bagSetName);
                        if (!matches.TryAdd(inviteCode, created))
                            throw new InvalidOperationException("Could not reserve the invitation code.");

                        if (await created.JoinAsync(
                                connection.PlayerId, message.playerName, socket,
                                message.initialPrivatePlayerState))
                            connection.Session = created;
                        else
                            matches.TryRemove(inviteCode, out _);
                    }
                    catch (ArgumentException ex)
                    {
                        await SendErrorAsync(socket, ex.Message, jsonOptions, context.RequestAborted);
                    }
                    break;

                case GameProtocol.JoinMatch:
                    if (connection.Session != null || connection.QueueEntry != null)
                    {
                        await SendErrorAsync(socket, "This connection already belongs to a match or queue.", jsonOptions, context.RequestAborted);
                        break;
                    }

                    string invite = (message.matchId ?? "").Trim().ToUpperInvariant();
                    if (!matches.TryGetValue(invite, out var existing))
                    {
                        await SendErrorAsync(socket, "Match not found.", jsonOptions, context.RequestAborted);
                        break;
                    }

                    if (await existing.JoinAsync(
                            connection.PlayerId, message.playerName, socket,
                            message.initialPrivatePlayerState))
                        connection.Session = existing;
                    break;

                case GameProtocol.JoinQueue:
                    if (connection.Session != null || connection.QueueEntry != null)
                    {
                        await SendErrorAsync(socket, "This connection already belongs to a match or queue.", jsonOptions, context.RequestAborted);
                        break;
                    }
                    await JoinQuickPlayQueueAsync(connection, message, queueTwo, queueThree, queueFour, queueLock, matches);
                    break;

                case GameProtocol.LeaveQueue:
                    await LeaveQuickPlayQueueAsync(connection, queueTwo, queueThree, queueFour, queueLock);
                    break;

                default:
                    if (connection.Session == null)
                    {
                        await SendErrorAsync(socket, "Create or join a match first.", jsonOptions, context.RequestAborted);
                    }
                    else
                    {
                        await connection.Session.HandleCommandAsync(connection.PlayerId, message);
                        if (message.type == GameProtocol.LeaveMatch)
                            connection.Session = null;
                    }
                    break;
            }
        }
    }
    catch (OperationCanceledException)
    {
        // Normal when the host is shutting down or the client disconnects.
    }
    catch (WebSocketException)
    {
        // The connection was interrupted; cleanup below removes queue membership.
    }
    finally
    {
        await LeaveQuickPlayQueueAsync(connection, queueTwo, queueThree, queueFour, queueLock);
        if (connection.Session != null)
            await connection.Session.DisconnectAsync(connection.PlayerId, socket);
    }
});

app.Lifetime.ApplicationStarted.Register(() =>
{
    _ = Task.Run(async () =>
    {
        while (!app.Lifetime.ApplicationStopping.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(1), app.Lifetime.ApplicationStopping);
                foreach (var pair in matches.ToArray())
                {
                    await pair.Value.ExpireDisconnectedPlayersAsync(DateTime.UtcNow);
                    if (pair.Value.IsEmpty) matches.TryRemove(pair.Key, out _);
                }
            }
            catch (OperationCanceledException) { break; }
        }
    });
});

app.Run();

static async Task JoinQuickPlayQueueAsync(
    PlayerConnectionContext connection,
    ClientMessage request,
    List<QueueEntry> queueTwo,
    List<QueueEntry> queueThree,
    List<QueueEntry> queueFour,
    object queueLock,
    ConcurrentDictionary<string, MatchSession> matches)
{
    int capacity = request.queueKind == GameProtocol.QuickPlayTwo ? 2 :
                   request.queueKind == GameProtocol.QuickPlayThree ? 3 :
                   request.queueKind == GameProtocol.QuickPlayFour ? 4 : 0;
    if (capacity == 0)
    {
        await SendErrorAsync(connection.Socket, "Choose a 2, 3, or 4-player Quick Play queue.", JsonOptions(), CancellationToken.None);
        return;
    }

    if (!GameProtocol.IsDefaultQuickPlayBagSet(request.bagSetId))
    {
        await SendErrorAsync(connection.Socket, "Quick Play requires one of the default bag sets.", JsonOptions(), CancellationToken.None);
        return;
    }

    if (!PlayModeStateValidator.ValidateSharedBoardAndBag(
            request.initialSharedBoard, request.initialBag, out string bagError))
    {
        await SendErrorAsync(connection.Socket, "Invalid Quick Play bag set: " + bagError, JsonOptions(), CancellationToken.None);
        return;
    }

    var entry = new QueueEntry(connection, request, capacity);
    List<QueueEntry> queue = capacity == 2 ? queueTwo : capacity == 3 ? queueThree : queueFour;
    List<QueueEntry>? group;

    lock (queueLock)
    {
        queue.Add(entry);
        connection.QueueEntry = entry;
        group = queue.Where(item => item.BagSetId == entry.BagSetId).Take(capacity).ToList();
        if (group.Count == capacity)
        {
            foreach (QueueEntry item in group)
            {
                queue.Remove(item);
                item.Connection.QueueEntry = null;
            }
        }
        else group = null;
    }

    if (group == null)
    {
        await SendQueueStateAsync(connection.Socket, request.queueKind, "searching",
            "Searching for " + capacity + " players using " + request.bagSetName + ".", capacity);
        return;
    }

    while (true)
    {
        var activeGroup = group
            .Where(item => item.Connection.Socket.State == WebSocketState.Open)
            .ToList();

        if (activeGroup.Count == capacity)
        {
            group = activeGroup;
            break;
        }

        lock (queueLock)
        {
            foreach (QueueEntry item in activeGroup)
            {
                if (!queue.Contains(item))
                {
                    queue.Add(item);
                    item.Connection.QueueEntry = item;
                }
            }

            group = queue.Where(item => item.BagSetId == entry.BagSetId).Take(capacity).ToList();
            if (group.Count == capacity)
            {
                foreach (QueueEntry item in group)
                {
                    queue.Remove(item);
                    item.Connection.QueueEntry = null;
                }
            }
            else group = null;
        }

        if (group == null)
        {
            foreach (QueueEntry item in activeGroup)
            {
                if (item.Connection.Socket.State == WebSocketState.Open)
                    await SendQueueStateAsync(item.Connection.Socket,
                        item.Capacity == 2 ? GameProtocol.QuickPlayTwo :
                        item.Capacity == 3 ? GameProtocol.QuickPlayThree : GameProtocol.QuickPlayFour,
                        "searching", "Searching for " + capacity + " players using " +
                        item.Request.bagSetName + ".", capacity);
            }
            return;
        }
    }

    var first = group[0].Request;
    string matchId = Guid.NewGuid().ToString("N");
    MatchSession session;
    try
    {
        session = new MatchSession(
            matchId,
            first.initialSharedBoard,
            first.initialBag,
            capacity,
            requireLobby: false,
            bagSetId: first.bagSetId,
            bagSetName: first.bagSetName);
        matches.TryAdd(matchId, session);
    }
    catch (Exception ex)
    {
        foreach (var item in group)
        {
            await SendErrorAsync(item.Connection.Socket,
                "Could not create Quick Play match: " + ex.Message,
                JsonOptions(), CancellationToken.None);
        }
        return;
    }

    foreach (var item in group)
    {
        bool joined = await session.JoinAsync(
            item.Connection.PlayerId,
            item.Request.playerName,
            item.Connection.Socket,
            item.Request.initialPrivatePlayerState);

        if (joined)
        {
            item.Connection.Session = session;
            await SendQueueStateAsync(item.Connection.Socket,
                item.Capacity == 2 ? GameProtocol.QuickPlayTwo :
                item.Capacity == 3 ? GameProtocol.QuickPlayThree : GameProtocol.QuickPlayFour,
                "matched", "Match found. Joining game...", capacity);
        }
        else
        {
            await SendErrorAsync(item.Connection.Socket,
                "Could not join the Quick Play match.",
                JsonOptions(), CancellationToken.None);
        }
    }
}

static async Task LeaveQuickPlayQueueAsync(
    PlayerConnectionContext connection,
    List<QueueEntry> queueTwo,
    List<QueueEntry> queueThree,
    List<QueueEntry> queueFour,
    object queueLock)
{
    QueueEntry? entry = connection.QueueEntry;
    if (entry == null) return;

    bool removed;
    lock (queueLock)
    {
        List<QueueEntry> queue = entry.Capacity == 2 ? queueTwo : entry.Capacity == 3 ? queueThree : queueFour;
        removed = queue.Remove(entry);
        if (ReferenceEquals(connection.QueueEntry, entry))
            connection.QueueEntry = null;
    }

    if (removed && connection.Socket.State == WebSocketState.Open)
        await SendQueueStateAsync(connection.Socket,
            entry.Capacity == 2 ? GameProtocol.QuickPlayTwo : entry.Capacity == 3 ? GameProtocol.QuickPlayThree : GameProtocol.QuickPlayFour,
            "cancelled", "You left the Quick Play queue.", entry.Capacity);
}

static Task SendQueueStateAsync(
    WebSocket socket, string queueKind, string status, string message, int capacity)
{
    return SendDirectAsync(socket, new ServerMessage
    {
        type = GameProtocol.QueueState,
        queueKind = queueKind,
        lobbyStatus = status,
        maxPlayers = capacity,
        message = message
    });
}

static string CreateInviteCode(ConcurrentDictionary<string, MatchSession> matches)
{
    const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    for (int attempt = 0; attempt < 100; attempt++)
    {
        var chars = new char[6];
        for (int i = 0; i < chars.Length; i++)
            chars[i] = alphabet[System.Security.Cryptography.RandomNumberGenerator.GetInt32(alphabet.Length)];
        string code = new(chars);
        if (!matches.ContainsKey(code))
            return code;
    }
    throw new InvalidOperationException("Could not allocate a unique match invitation code.");
}

static JsonSerializerOptions JsonOptions() => new()
{
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    IncludeFields = true
};

static async Task<string?> ReceiveTextAsync(WebSocket socket, CancellationToken cancellationToken)
{
    var buffer = new byte[4096];
    using var stream = new MemoryStream();
    while (true)
    {
        var result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);
        if (result.MessageType == WebSocketMessageType.Close)
            return null;
        if (result.MessageType != WebSocketMessageType.Text)
            throw new WebSocketException("Only text messages are supported.");
        stream.Write(buffer, 0, result.Count);
        if (stream.Length > 64 * 1024)
            throw new WebSocketException("Message exceeds the 64 KB limit.");
        if (result.EndOfMessage)
            return Encoding.UTF8.GetString(stream.ToArray());
    }
}

static Task SendErrorAsync(
    WebSocket socket, string message, JsonSerializerOptions options, CancellationToken cancellationToken)
{
    return SendDirectAsync(socket, new ServerMessage
    {
        type = GameProtocol.Error,
        message = message
    }, cancellationToken);
}

static async Task SendDirectAsync(
    WebSocket socket, ServerMessage message, CancellationToken cancellationToken = default)
{
    if (socket.State != WebSocketState.Open) return;
    var bytes = JsonSerializer.SerializeToUtf8Bytes(message, JsonOptions());
    await socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, cancellationToken);
}

sealed class PlayerConnectionContext
{
    public string PlayerId { get; set; }
    public WebSocket Socket { get; }
    public MatchSession? Session { get; set; }
    public QueueEntry? QueueEntry { get; set; }

    public PlayerConnectionContext(string playerId, WebSocket socket)
    {
        PlayerId = playerId;
        Socket = socket;
    }
}

sealed class QueueEntry
{
    public PlayerConnectionContext Connection { get; }
    public ClientMessage Request { get; }
    public int Capacity { get; }
    public string BagSetId => Request.bagSetId;

    public QueueEntry(PlayerConnectionContext connection, ClientMessage request, int capacity)
    {
        Connection = connection;
        Request = request;
        Capacity = capacity;
    }
}
