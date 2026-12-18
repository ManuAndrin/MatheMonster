using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using MatheMonster.Multiplayer;

const string endpoint = "ws://localhost:5080/ws";
var jsonOptions = new JsonSerializerOptions
{
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    IncludeFields = true
};

using var playerA = new ClientWebSocket();
using var playerB = new ClientWebSocket();

Console.WriteLine("Connecting two test clients...");
await playerA.ConnectAsync(new Uri(endpoint), CancellationToken.None);
await playerB.ConnectAsync(new Uri(endpoint), CancellationToken.None);

await SendAsync(playerA, new ClientMessage
{
    type = GameProtocol.CreateMatch,
    playerName = "Test Player A"
});
var initial = await ReadAsync(playerA);
Require(initial.type == GameProtocol.State, "Player A did not receive the created match.");
Console.WriteLine($"Match created: {initial.matchId}");

await SendAsync(playerB, new ClientMessage
{
    type = GameProtocol.JoinMatch,
    matchId = initial.matchId,
    playerName = "Test Player B"
});

var aJoined = await ReadAsync(playerA);
var bJoined = await ReadAsync(playerB);
Require(aJoined.players.Length == 2 && bJoined.players.Length == 2, "Both clients did not receive the two-player state.");
Console.WriteLine("Both clients joined and received the same initial board.");

var activePlayerId = aJoined.activePlayerId;
var playerAId = initial.playerId;
if (string.IsNullOrEmpty(playerAId))
{
    // The initial join snapshot is also sent to the joining client; identify
    // the first player as the active player from the server's authoritative state.
    playerAId = activePlayerId;
}

await SendAsync(playerA, new ClientMessage
{
    type = GameProtocol.MoveBall,
    expectedRevision = aJoined.revision,
    ballId = "ball-1",
    x = 0,
    y = 1
});

var aMoved = await ReadAsync(playerA);
var bMoved = await ReadAsync(playerB);
Require(aMoved.revision == bMoved.revision, "Clients received different revisions.");
Require(aMoved.balls.Any(b => b.id == "ball-1" && b.x == 0 && b.y == 1), "The accepted move was not present in the state.");
Console.WriteLine($"Move accepted and broadcast to both clients (revision {aMoved.revision}).");

await SendAsync(playerA, new ClientMessage
{
    type = GameProtocol.EndTurn,
    expectedRevision = aMoved.revision
});

var aTurnEnded = await ReadAsync(playerA);
var bTurnEnded = await ReadAsync(playerB);
Require(aTurnEnded.activePlayerId != activePlayerId, "The active player did not change.");
Require(aTurnEnded.revision == bTurnEnded.revision, "Turn update was not synchronized.");
Console.WriteLine("Turn passed and both clients received the new active player.");

Console.WriteLine("PASS: basic two-client synchronization works.");
await playerA.CloseAsync(WebSocketCloseStatus.NormalClosure, "Test complete", CancellationToken.None);
await playerB.CloseAsync(WebSocketCloseStatus.NormalClosure, "Test complete", CancellationToken.None);

static async Task SendAsync(ClientWebSocket socket, ClientMessage message)
{
    var bytes = JsonSerializer.SerializeToUtf8Bytes(message, new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        IncludeFields = true
    });
    await socket.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None);
}

static async Task<ServerMessage> ReadAsync(ClientWebSocket socket)
{
    var buffer = new byte[8192];
    using var stream = new MemoryStream();
    while (true)
    {
        var result = await socket.ReceiveAsync(buffer, CancellationToken.None);
        if (result.MessageType == WebSocketMessageType.Close)
            throw new InvalidOperationException("Server closed the connection unexpectedly.");
        stream.Write(buffer, 0, result.Count);
        if (result.EndOfMessage) break;
    }

    var json = Encoding.UTF8.GetString(stream.ToArray());
    var message = JsonSerializer.Deserialize<ServerMessage>(json, new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        IncludeFields = true
    });

    if (message == null)
        throw new InvalidOperationException("Server sent an unreadable message.");

    if (message.type == GameProtocol.Error)
        throw new InvalidOperationException("Server error: " + message.message);

    return message;
}

static void Require(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}