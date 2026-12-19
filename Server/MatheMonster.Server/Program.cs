using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using MatheMonster.Multiplayer;
using MatheMonster.Server;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://0.0.0.0:5080");

var app = builder.Build();
app.UseWebSockets();

var matches = new Dictionary<string, MatchSession>();
var matchesLock = new object();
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
    var playerId = Guid.NewGuid().ToString("N");
    MatchSession? session = null;

    try
    {
        while (socket.State == WebSocketState.Open)
        {
            var text = await ReceiveTextAsync(socket, context.RequestAborted);
            if (text == null)
            {
                // Complete the WebSocket close handshake before disposing the connection.
                if (socket.State == WebSocketState.CloseReceived)
                {
                    await socket.CloseOutputAsync(
                        socket.CloseStatus ?? WebSocketCloseStatus.NormalClosure,
                        socket.CloseStatusDescription,
                        CancellationToken.None);
                }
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
                case GameProtocol.CreateMatch:
                    if (session != null)
                    {
                        await SendErrorAsync(socket, "This connection already belongs to a match.", jsonOptions, context.RequestAborted);
                        break;
                    }

                    MatchSession createdSession;
                    try
                    {
                        string inviteCode = CreateInviteCode(matches, matchesLock);
                        createdSession = new MatchSession(
                            inviteCode,
                            message.initialSharedBoard,
                            message.initialBag,
                            message.maxPlayers,
                            requireLobby: true);
                    }
                    catch (ArgumentException ex)
                    {
                        await SendErrorAsync(socket, ex.Message, jsonOptions, context.RequestAborted);
                        break;
                    }

                    lock (matchesLock) matches.Add(createdSession.MatchId, createdSession);
                    if (await createdSession.JoinAsync(
                            playerId, message.playerName, socket,
                            message.initialPrivatePlayerState))
                    {
                        session = createdSession;
                    }
                    else
                    {
                        lock (matchesLock) matches.Remove(createdSession.MatchId);
                    }
                    break;

                case GameProtocol.JoinMatch:
                    if (session != null)
                    {
                        await SendErrorAsync(socket, "This connection already belongs to a match.", jsonOptions, context.RequestAborted);
                        break;
                    }

                    lock (matchesLock)
                        matches.TryGetValue((message.matchId ?? "").Trim().ToUpperInvariant(), out session);

                    if (session == null)
                    {
                        await SendErrorAsync(socket, "Match not found.", jsonOptions, context.RequestAborted);
                        break;
                    }

                    if (!await session.JoinAsync(
                            playerId, message.playerName, socket,
                            message.initialPrivatePlayerState))
                        session = null;
                    break;

                default:
                    if (session == null)
                    {
                        await SendErrorAsync(socket, "Create or join a match first.", jsonOptions, context.RequestAborted);
                    }
                    else
                    {
                        await session.HandleCommandAsync(playerId, message);
                        if (message.type == GameProtocol.LeaveMatch)
                            session = null;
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
        // The connection was interrupted. The session keeps its match state in memory.
    }
    finally
    {
        if (session != null)
            await session.DisconnectAsync(playerId);
    }
});

app.Run();

static string CreateInviteCode(Dictionary<string, MatchSession> matches, object matchesLock)
{
    const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    lock (matchesLock)
    {
        for (int attempt = 0; attempt < 100; attempt++)
        {
            var chars = new char[6];
            for (int i = 0; i < chars.Length; i++)
                chars[i] = alphabet[System.Security.Cryptography.RandomNumberGenerator.GetInt32(alphabet.Length)];
            string code = new(chars);
            if (!matches.ContainsKey(code))
                return code;
        }
    }

    throw new InvalidOperationException("Could not allocate a unique match invitation code.");
}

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
    WebSocket socket,
    string message,
    JsonSerializerOptions options,
    CancellationToken cancellationToken)
{
    var response = new ServerMessage
    {
        type = GameProtocol.Error,
        message = message
    };
    var bytes = JsonSerializer.SerializeToUtf8Bytes(response, options);
    return socket.SendAsync(
        new ArraySegment<byte>(bytes),
        WebSocketMessageType.Text,
        true,
        cancellationToken);
}