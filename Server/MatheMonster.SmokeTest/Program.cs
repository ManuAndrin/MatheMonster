using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using MatheMonster.Multiplayer;
using MatheMonster.GameCore;
using MatheMonster.Server;

// Exercise the Unity-independent bag model before connecting to the server.
var bagState = new GameBagState
{
    regularEntries = new[]
    {
        new BagEntryState("2", 2),
        new BagEntryState("+", 1)
    }
};
Require(bagState.GetRemainingCount(GameBagKind.Regular) == 3, "Bag count was incorrect.");
Require(bagState.TryDraw(GameBagKind.Regular, 2, out string drawn) && drawn == "+",
    "Bag draw did not select the expected entry.");
Require(bagState.GetRemainingCount(GameBagKind.Regular) == 2, "Bag draw did not consume one entry.");
bagState.Return(GameBagKind.Regular, "+");
Require(bagState.GetRemainingCount(GameBagKind.Regular) == 3, "Returning a ball did not restore the bag count.");
Require(bagState.Clone().GetRemainingCount(GameBagKind.Regular) == 3, "Bag clone did not preserve its contents.");
Console.WriteLine("Bag state draw, return, count, and clone checks passed.");

var customBagSnapshot = new GameBagState
{
    regularEntries = new[] { new BagEntryState("custom-token", 12) },
    monsterEntries = new[] { new BagEntryState("custom-monster", 3) }
};
Require(PlayModeStateValidator.ValidateSharedBoardAndBag(
    new GameBoardState(), customBagSnapshot, out string customBagError),
    "A valid custom bag snapshot was rejected: " + customBagError);

var oversizedCustomBag = new GameBagState
{
    regularEntries = new[] { new BagEntryState("custom-token", 10000) }
};
Require(!PlayModeStateValidator.ValidateSharedBoardAndBag(
    new GameBoardState(), oversizedCustomBag, out _),
    "An oversized custom bag entry was accepted.");
Console.WriteLine("Custom bag snapshot validation checks passed.");

const string endpoint = "ws://localhost:5080/ws";

using var playerA = new ClientWebSocket();
using var playerB = new ClientWebSocket();

Console.WriteLine("Connecting two test clients...");
await playerA.ConnectAsync(new Uri(endpoint), CancellationToken.None);
await playerB.ConnectAsync(new Uri(endpoint), CancellationToken.None);

await SendAsync(playerA, new ClientMessage
{
    type = GameProtocol.CreateMatch,
    playerName = "Test Player A",
    initialSharedBoard = new GameBoardState
    {
        balls = new[]
        {
            new GameBallState("ball-1", "2", 0, 0) { isBagBall = true },
            new GameBallState("ball-2", "+", 1, 0) { isBagBall = true },
            new GameBallState("ball-3", "3", 2, 0) { isBagBall = true }
        }
    },
    initialPrivatePlayerState = new GamePlayerState
    {
        rack = new[]
        {
            new RackTileState("rack-a-1", "5", true, false, false)
        },
        miniBoard = new GameBoardState
        {
            balls = new[] { new GameBallState("mini-a-1", "x", 4, 2) }
        }
    },
    initialBag = new GameBagState
    {
        regularEntries = new[] { new BagEntryState("5", 3) },
        monsterEntries = new[] { new BagEntryState("Goblin", 2) }
    }
});
var initial = await ReadAsync(playerA);
Require(initial.type == GameProtocol.State, "Player A did not receive the created match.");
Console.WriteLine($"Match created: {initial.matchId}");

await SendAsync(playerB, new ClientMessage
{
    type = GameProtocol.JoinMatch,
    matchId = initial.matchId,
    playerName = "Test Player B",
    initialPrivatePlayerState = new GamePlayerState
    {
        rack = new[]
        {
            new RackTileState("rack-b-1", "7", true, false, false),
            new RackTileState("rack-b-2", "8", true, false, false)
        },
        miniBoard = new GameBoardState
        {
            balls = new[] { new GameBallState("mini-b-1", "y", 0, 0) }
        }
    }
});

var aJoined = await ReadAsync(playerA);
var bJoined = await ReadAsync(playerB);
Require(aJoined.players.Length == 2 && bJoined.players.Length == 2, "Both clients did not receive the two-player state.");
Require(aJoined.regularBagRemaining == 3 && aJoined.monsterBagRemaining == 2 &&
        bJoined.regularBagRemaining == 3 && bJoined.monsterBagRemaining == 2,
    "The host's bag snapshot was not shared with the joining player.");
Require(aJoined.sharedBoard.balls.Length == 3 && bJoined.sharedBoard.balls.Length == 3, "Shared board snapshot was not sent to both players.");
Require(aJoined.privatePlayerState.playerId == aJoined.playerId, "Player A received another player's private state.");
Require(bJoined.privatePlayerState.playerId == bJoined.playerId, "Player B received another player's private state.");
Require(aJoined.privatePlayerState.rack.Length == 1, "The host's initial rack was not loaded.");
Require(bJoined.privatePlayerState.rack.Length == 2 && bJoined.privatePlayerState.rack[0].id == "rack-b-1", "Player B's own initial rack was not loaded.");
Require(aJoined.privatePlayerState.miniBoard.balls.Length == 1, "The host's mini board was not loaded.");
Require(bJoined.privatePlayerState.miniBoard.balls.Length == 1 && bJoined.privatePlayerState.miniBoard.balls[0].id == "mini-b-1", "Player B's own mini board was not loaded.");
Require(aJoined.playerId != bJoined.playerId, "The two test clients received the same player identity.");
Console.WriteLine("Both clients joined, received the shared board, and received only their own private player state.");

var firstPlayerId = aJoined.activePlayerId;
long revision = aJoined.revision;
long privateRevision = aJoined.privateRevision;

// Player B is not active yet, but private rack/mini-board organization
// should still be accepted and must not change the public match revision.
long bPrivateRevision = bJoined.privateRevision;
await SendAsync(playerB, new ClientMessage
{
    type = GameProtocol.ReorderRack,
    expectedRevision = revision,
    expectedPrivateRevision = bPrivateRevision,
    rackTileId = "rack-b-2",
    rackIndex = 0
});
var bReorderedOutOfTurn = await ReadAsync(playerB);
bPrivateRevision = bReorderedOutOfTurn.privateRevision;
Require(bReorderedOutOfTurn.activePlayerId == firstPlayerId,
    "A private rack reorder unexpectedly changed the active player.");
Require(bReorderedOutOfTurn.revision == revision,
    "An out-of-turn private rack reorder changed the public revision.");
Require(bReorderedOutOfTurn.privatePlayerState.rack[0].id == "rack-b-2",
    "Out-of-turn rack reorder was not applied.");

await SendAsync(playerB, new ClientMessage
{
    type = GameProtocol.MoveBoardBall,
    expectedRevision = revision,
    expectedPrivateRevision = bPrivateRevision,
    sourceBoardId = "mini",
    targetBoardId = "mini",
    ballId = "mini-b-1",
    x = 1,
    y = 0
});
var bMovedMiniOutOfTurn = await ReadAsync(playerB);
Require(bMovedMiniOutOfTurn.activePlayerId == firstPlayerId,
    "An out-of-turn mini-board move unexpectedly changed the active player.");
Require(bMovedMiniOutOfTurn.revision == revision,
    "An out-of-turn mini-board move changed the public revision.");
Require(bMovedMiniOutOfTurn.privatePlayerState.miniBoard.TryGetBall(
            "mini-b-1", out GameBallState bMiniMoved) &&
        bMiniMoved.x == 1 && bMiniMoved.y == 0,
    "Out-of-turn mini-board movement was not applied.");
Console.WriteLine("Out-of-turn rack and mini-board organization was accepted privately.");

// The same inactive player must still be blocked from touching the shared board.
await SendAsync(playerB, new ClientMessage
{
    type = GameProtocol.MoveBoardBall,
    expectedRevision = revision,
    expectedPrivateRevision = bMovedMiniOutOfTurn.privateRevision,
    sourceBoardId = "shared",
    targetBoardId = "shared",
    ballId = "ball-1",
    x = 0,
    y = 2
});
bool mainBoardMoveRejected = false;
try
{
    await ReadAsync(playerB);
}
catch (InvalidOperationException exception) when (
    exception.Message.Contains("It is not your turn.", StringComparison.Ordinal))
{
    mainBoardMoveRejected = true;
}
Require(mainBoardMoveRejected, "An inactive player was allowed to move a main-board ball.");

await SendAsync(playerA, new ClientMessage
{
    type = GameProtocol.DrawFromBag,
    expectedRevision = revision,
    expectedPrivateRevision = privateRevision,
    bagKind = (int)GameBagKind.Regular
});
var aDrew = await ReadAsync(playerA);
var bSawDraw = await ReadAsync(playerB);
revision = aDrew.revision;
privateRevision = aDrew.privateRevision;
Require(aDrew.regularBagRemaining == 2 && bSawDraw.regularBagRemaining == 2,
    "Public regular bag count did not update for both players.");
Require(aDrew.privatePlayerState.rack.Length == 2, "The drawn ball was not added to the owner's rack.");
Require(bSawDraw.privatePlayerState.rack.Length == 2 && bSawDraw.privatePlayerState.rack.All(tile => tile.id == "rack-b-1" || tile.id == "rack-b-2"), "Player B's own rack changed or received Player A's private rack after the draw.");
Console.WriteLine("Server-authoritative bag draw updated public counts and kept the drawn tile private.");

string drawnTileId = aDrew.privatePlayerState.rack[1].id;
await SendAsync(playerA, new ClientMessage
{
    type = GameProtocol.ReorderRack,
    expectedRevision = revision,
    expectedPrivateRevision = privateRevision,
    rackTileId = drawnTileId,
    rackIndex = 0
});
var aReordered = await ReadAsync(playerA);
revision = aReordered.revision;
privateRevision = aReordered.privateRevision;
Require(aReordered.revision == aDrew.revision,
    "A private rack reorder incorrectly advanced the public match revision.");
Require(aReordered.privatePlayerState.rack[0].id == drawnTileId,
    "Rack reorder did not move the selected tile to the requested index.");
Console.WriteLine("Rack reorder was applied privately.");

await SendAsync(playerA, new ClientMessage
{
    type = GameProtocol.MoveBallGroup,
    expectedRevision = revision,
    expectedPrivateRevision = privateRevision,
    sourceBoardId = "shared",
    targetBoardId = "shared",
    ballIds = new[] { "ball-1", "ball-2" },
    x = 0,
    y = 1
});
var aGroupMoved = await ReadAsync(playerA);
var bSawGroupMove = await ReadAsync(playerB);
revision = aGroupMoved.revision;
privateRevision = aGroupMoved.privateRevision;
Require(aGroupMoved.sharedBoard.TryGetBall("ball-1", out GameBallState groupOne) &&
        groupOne.x == 0 && groupOne.y == 1,
    "The group anchor did not move to the requested location.");
Require(aGroupMoved.sharedBoard.TryGetBall("ball-2", out GameBallState groupTwo) &&
        groupTwo.x == 1 && groupTwo.y == 1,
    "The group did not preserve the second ball's relative offset.");
Require(aGroupMoved.revision == bSawGroupMove.revision,
    "Group movement was not synchronized to the opponent.");
Console.WriteLine("Group movement was applied atomically with relative offsets preserved.");

await SendAsync(playerA, new ClientMessage
{
    type = GameProtocol.PlaceRackBall,
    expectedRevision = revision,
    expectedPrivateRevision = privateRevision,
    rackTileId = "rack-a-1",
    targetBoardId = "shared",
    x = 3,
    y = 0
});
var aPlaced = await ReadAsync(playerA);
var bSawPlacement = await ReadAsync(playerB);
revision = aPlaced.revision;
privateRevision = aPlaced.privateRevision;
Require(aPlaced.sharedBoard.TryGetBall("rack-a-1", out GameBallState placed) &&
        placed.x == 3 && placed.y == 0,
    "Rack-to-main-board placement was not applied.");
Require(aPlaced.privatePlayerState.rack.Length == 1,
    "Placed rack tile was not removed from the owner's rack.");
Require(bSawPlacement.privatePlayerState.rack.Length == 2 &&
        bSawPlacement.privatePlayerState.rack.All(tile => tile.id == "rack-b-1" || tile.id == "rack-b-2"),
    "Player B's own rack changed or received Player A's private rack after placement.");
Console.WriteLine("Rack-to-shared-board placement was validated and synchronized.");

await SendAsync(playerA, new ClientMessage
{
    type = GameProtocol.PlaceRackBall,
    expectedRevision = revision,
    expectedPrivateRevision = privateRevision,
    rackTileId = drawnTileId,
    targetBoardId = "mini",
    x = 2,
    y = 0
});
var aPlacedOnMini = await ReadAsync(playerA);
revision = aPlacedOnMini.revision;
privateRevision = aPlacedOnMini.privateRevision;
Require(aPlacedOnMini.revision == aPlaced.revision,
    "A private mini-board copy incorrectly advanced the public match revision.");
Require(aPlacedOnMini.privatePlayerState.rack.Length == 1,
    "Dropping a rack tile onto the mini board should leave the original in the rack.");
Require(aPlacedOnMini.privatePlayerState.miniBoard.balls.Length == 2,
    "Rack-to-mini-board placement did not create a private copy.");
Require(aPlacedOnMini.privatePlayerState.miniBoardRevision == aPlaced.privatePlayerState.miniBoardRevision + 1,
    "Rack-to-mini-board placement did not advance only the mini-board revision.");
GameBallState rackMiniCopy = aPlacedOnMini.privatePlayerState.miniBoard.balls[1];
Require(!rackMiniCopy.isBagBall && !rackMiniCopy.isMonster,
    "Rack-to-mini-board copy should be an ordinary non-bag ball.");
Console.WriteLine("Rack-to-mini-board placement copied an ordinary ball and preserved the rack original.");

await SendAsync(playerA, new ClientMessage
{
    type = GameProtocol.MoveBoardBall,
    expectedRevision = revision,
    expectedPrivateRevision = privateRevision,
    sourceBoardId = "shared",
    targetBoardId = "mini",
    ballId = "rack-a-1",
    x = 0,
    y = 0
});
var aCopiedToMini = await ReadAsync(playerA);
revision = aCopiedToMini.revision;
privateRevision = aCopiedToMini.privateRevision;
Require(aCopiedToMini.revision == aPlacedOnMini.revision,
    "A shared-to-mini copy incorrectly advanced the public match revision.");
Require(aCopiedToMini.sharedBoard.TryGetBall("rack-a-1", out _),
    "Copying a shared bag ball to the mini board removed the shared original.");
Require(aCopiedToMini.privatePlayerState.miniBoard.balls.Length == 3,
    "Shared bag ball was not copied to the owner's mini board.");
GameBallState sharedMiniCopy = aCopiedToMini.privatePlayerState.miniBoard.balls[2];
Require(!sharedMiniCopy.isBagBall && !sharedMiniCopy.isMonster,
    "Shared-to-mini copy should be an ordinary non-bag ball.");
Console.WriteLine("Shared-to-mini copy preserved the original and created a normal private ball.");

await SendAsync(playerA, new ClientMessage
{
    type = GameProtocol.MoveBoardBall,
    expectedRevision = revision,
    expectedPrivateRevision = privateRevision,
    sourceBoardId = "mini",
    targetBoardId = "mini",
    ballId = "mini-a-1",
    x = 5,
    y = 2
});
var aMovedMini = await ReadAsync(playerA);
revision = aMovedMini.revision;
privateRevision = aMovedMini.privateRevision;
Require(aMovedMini.privatePlayerState.miniBoard.TryGetBall("mini-a-1", out GameBallState movedMini) &&
        movedMini.x == 5 && movedMini.y == 2,
    "Mini-board ball movement was not applied.");
Require(aMovedMini.revision == aCopiedToMini.revision,
    "Private mini-board movement incorrectly advanced the public revision.");
Require(aMovedMini.privatePlayerState.miniBoardRevision == aCopiedToMini.privatePlayerState.miniBoardRevision + 1,
    "Private mini-board movement did not advance the mini-board revision.");
Console.WriteLine("Private mini-board movement was accepted and its own revision advanced.");

await SendAsync(playerA, new ClientMessage
{
    type = GameProtocol.MoveBoardBall,
    expectedRevision = revision,
    expectedPrivateRevision = privateRevision,
    sourceBoardId = "shared",
    targetBoardId = "shared",
    ballId = "rack-a-1",
    x = 3,
    y = 1
});
var aMoved = await ReadAsync(playerA);
var bMoved = await ReadAsync(playerB);
revision = aMoved.revision;
privateRevision = aMoved.privateRevision;
Require(aMoved.sharedBoard.TryGetBall("rack-a-1", out GameBallState moved) &&
        moved.x == 3 && moved.y == 1,
    "Board movement was not applied.");
Require(aMoved.revision == bMoved.revision, "Clients received different revisions.");
Console.WriteLine($"Board movement accepted and broadcast to both clients (revision {revision}).");

await SendAsync(playerA, new ClientMessage
{
    type = GameProtocol.ReturnBoardBallToRack,
    expectedRevision = revision,
    expectedPrivateRevision = privateRevision,
    boardId = "shared",
    ballId = "rack-a-1"
});
var aReturned = await ReadAsync(playerA);
var bSawReturn = await ReadAsync(playerB);
revision = aReturned.revision;
privateRevision = aReturned.privateRevision;
Require(!aReturned.sharedBoard.TryGetBall("rack-a-1", out _),
    "Returned board ball remained on the shared board.");
Require(aReturned.privatePlayerState.rack.Length == 2,
    "Returned board ball was not restored to the owner's rack.");
Require(bSawReturn.privatePlayerState.rack.Length == 2 &&
        bSawReturn.privatePlayerState.rack.All(tile => tile.id == "rack-b-1" || tile.id == "rack-b-2"),
    "Player B's own rack changed or received Player A's returned rack tile.");
Console.WriteLine("Board-to-rack transfer preserved the private rack boundary.");

await SendAsync(playerA, new ClientMessage
{
    type = GameProtocol.ReturnBallToBag,
    expectedRevision = revision,
    expectedPrivateRevision = privateRevision,
    rackTileId = "rack-a-1"
});
var aReturnedToBag = await ReadAsync(playerA);
var bSawBagReturn = await ReadAsync(playerB);
revision = aReturnedToBag.revision;
privateRevision = aReturnedToBag.privateRevision;
Require(aReturnedToBag.regularBagRemaining == 3 &&
        bSawBagReturn.regularBagRemaining == 3,
    "Returning a rack tile did not update the public bag count.");
Require(aReturnedToBag.privatePlayerState.rack.Length == 1,
    "Returning a rack tile to the bag did not remove it from the owner's rack.");
Console.WriteLine("Returning a rack tile restored the server-owned bag count.");

await SendAsync(playerA, new ClientMessage
{
    type = GameProtocol.EndTurn,
    expectedRevision = revision,
    expectedPrivateRevision = privateRevision
});

var aTurnEnded = await ReadAsync(playerA);
var bTurnEnded = await ReadAsync(playerB);
Require(aTurnEnded.activePlayerId != firstPlayerId, "The active player did not change.");
Require(aTurnEnded.revision == bTurnEnded.revision, "Turn update was not synchronized.");
revision = aTurnEnded.revision;
Console.WriteLine("Turn passed and both clients received the new active player.");

// Returning a tile from the shared main board to a bag is still a main-board
// action, so the previous player must not be able to do it out of turn.
await SendAsync(playerA, new ClientMessage
{
    type = GameProtocol.ReturnBallToBag,
    expectedRevision = revision,
    expectedPrivateRevision = aTurnEnded.privateRevision,
    boardId = "shared",
    ballId = "ball-2"
});
await RequireErrorAsync(playerA, "It is not your turn.");
Console.WriteLine("Out-of-turn shared-board return-to-bag was rejected.");

// The active player can return a shared-board bag ball to its bag.
await SendAsync(playerB, new ClientMessage
{
    type = GameProtocol.ReturnBallToBag,
    expectedRevision = revision,
    expectedPrivateRevision = bTurnEnded.privateRevision,
    boardId = "shared",
    ballId = "ball-2"
});
var bReturnedSharedBallToBag = await ReadAsync(playerB);
var aSawSharedBallReturnedToBag = await ReadAsync(playerA);
revision = bReturnedSharedBallToBag.revision;
Require(!bReturnedSharedBallToBag.sharedBoard.TryGetBall("ball-2", out _) &&
        bReturnedSharedBallToBag.regularBagRemaining == aSawSharedBallReturnedToBag.regularBagRemaining,
    "Active-player shared-board return-to-bag was not applied and synchronized.");
Console.WriteLine("Active-player shared-board return-to-bag was accepted and broadcast.");

// Invalid commands must return an error without changing state or notifying
// the other player.
long bPrivateRevisionAfterTurn = bReturnedSharedBallToBag.privateRevision;

await SendAsync(playerB, new ClientMessage
{
    type = GameProtocol.PlaceRackBall,
    expectedRevision = revision,
    expectedPrivateRevision = bPrivateRevisionAfterTurn,
    rackTileId = "rack-b-1",
    targetBoardId = "mini",
    x = 1,
    y = 0
});
await RequireErrorAsync(playerB, "mini-board destination is occupied");
Console.WriteLine("Occupied mini-board placement was rejected without changing or broadcasting state.");

await SendAsync(playerB, new ClientMessage
{
    type = GameProtocol.MoveBoardBall,
    expectedRevision = revision,
    expectedPrivateRevision = bPrivateRevisionAfterTurn,
    sourceBoardId = "shared",
    targetBoardId = "shared",
    ballId = "missing-ball",
    x = 9,
    y = 9
});
await RequireErrorAsync(playerB, "Ball not found on the source board");

await SendAsync(playerB, new ClientMessage
{
    type = GameProtocol.MoveBoardBall,
    expectedRevision = revision,
    expectedPrivateRevision = bPrivateRevisionAfterTurn,
    sourceBoardId = "mini",
    targetBoardId = "mini",
    ballId = "mini-a-1",
    x = 8,
    y = 8
});
await RequireErrorAsync(playerB, "Ball not found on the source board");
Console.WriteLine("Nonexistent and other-player private balls were rejected.");

await SendAsync(playerB, new ClientMessage
{
    type = GameProtocol.MoveBoardBall,
    expectedRevision = revision - 1,
    expectedPrivateRevision = bPrivateRevisionAfterTurn,
    sourceBoardId = "shared",
    targetBoardId = "shared",
    ballId = "ball-1",
    x = 8,
    y = 8
});
await RequireErrorAsync(playerB, "Outdated match revision");

// Request a private snapshot through a harmless same-position rack reorder.
// It proves the rejected commands did not alter either board or the rack.
await SendAsync(playerB, new ClientMessage
{
    type = GameProtocol.ReorderRack,
    expectedRevision = revision,
    expectedPrivateRevision = bPrivateRevisionAfterTurn,
    rackTileId = "rack-b-2",
    rackIndex = 0
});
var bAfterRejectedActions = await ReadAsync(playerB);
bPrivateRevisionAfterTurn = bAfterRejectedActions.privateRevision;
Require(bAfterRejectedActions.revision == revision &&
        bAfterRejectedActions.sharedBoard.TryGetBall("ball-1", out GameBallState unchangedSharedBall) &&
        unchangedSharedBall.x == 0 && unchangedSharedBall.y == 1 &&
        bAfterRejectedActions.privatePlayerState.miniBoard.TryGetBall(
            "mini-b-1", out GameBallState unchangedMiniBall) &&
        unchangedMiniBall.x == 1 && unchangedMiniBall.y == 0 &&
        bAfterRejectedActions.privatePlayerState.rack.Length == 2 &&
        bAfterRejectedActions.privatePlayerState.rack[0].id == "rack-b-2",
    "One of the rejected commands changed the match or private player state.");
Console.WriteLine("Rejected commands left the shared board, mini board, and rack unchanged.");

for (int drawIndex = 0; drawIndex < 3; drawIndex++)
{
    await SendAsync(playerB, new ClientMessage
    {
        type = GameProtocol.DrawFromBag,
        expectedRevision = revision,
        expectedPrivateRevision = bPrivateRevisionAfterTurn,
        bagKind = (int)GameBagKind.Regular
    });

    var aSawEmptyBagDraw = await ReadAsync(playerA);
    var bDrewForEmptyBag = await ReadAsync(playerB);
    revision = bDrewForEmptyBag.revision;
    bPrivateRevisionAfterTurn = bDrewForEmptyBag.privateRevision;
    Require(bDrewForEmptyBag.regularBagRemaining == 2 - drawIndex &&
            aSawEmptyBagDraw.regularBagRemaining == 2 - drawIndex &&
            aSawEmptyBagDraw.revision == bDrewForEmptyBag.revision,
        "The regular bag count or public revision did not synchronize consistently while emptying it.");
    Require(bDrewForEmptyBag.privatePlayerState.miniBoardRevision == 0 &&
            bDrewForEmptyBag.privatePlayerState.miniBoard.TryGetBall(
                "mini-b-1", out GameBallState miniBoardSurvivor) &&
            miniBoardSurvivor.x == 1 && miniBoardSurvivor.y == 0,
        "Drawing from the bag changed or erased the player's unchanged mini board.");
}

await SendAsync(playerB, new ClientMessage
{
    type = GameProtocol.DrawFromBag,
    expectedRevision = revision,
    expectedPrivateRevision = bPrivateRevisionAfterTurn,
    bagKind = (int)GameBagKind.Regular
});
await RequireErrorAsync(playerB, "That bag is empty");

await SendAsync(playerB, new ClientMessage
{
    type = GameProtocol.ReorderRack,
    expectedRevision = revision,
    expectedPrivateRevision = bPrivateRevisionAfterTurn,
    rackTileId = "rack-b-2",
    rackIndex = 0
});
var bAfterEmptyBagRejection = await ReadAsync(playerB);
bPrivateRevisionAfterTurn = bAfterEmptyBagRejection.privateRevision;
Require(bAfterEmptyBagRejection.regularBagRemaining == 0 &&
        bAfterEmptyBagRejection.privatePlayerState.rack.Length == 5,
    "The rejected empty-bag draw changed the bag count or rack.");

// A valid public action flushes the opponent's receive queue. If any rejected
// command incorrectly broadcast a state update, this read would receive that
// stale message instead of the expected turn update.
await SendAsync(playerB, new ClientMessage
{
    type = GameProtocol.EndTurn,
    expectedRevision = revision,
    expectedPrivateRevision = bPrivateRevisionAfterTurn
});
var aTurnAfterRejectedActions = await ReadAsync(playerA);
var bTurnAfterRejectedActions = await ReadAsync(playerB);
Require(aTurnAfterRejectedActions.revision == revision + 1 &&
        bTurnAfterRejectedActions.revision == aTurnAfterRejectedActions.revision &&
        aTurnAfterRejectedActions.activePlayerId == firstPlayerId,
    "A rejected action unexpectedly broadcast a state update or changed the turn.");
Console.WriteLine("Bag draws preserved the private mini board; drawing from an empty bag was rejected without changing state or notifying the opponent.");

RunDirectCommandRejectionChecks();
Console.WriteLine("Rack-limit and unsupported multi-ball commands were rejected without mutation.");

Console.WriteLine("PASS: two-client synchronization and invalid-action checks work.");
await playerA.CloseAsync(WebSocketCloseStatus.NormalClosure, "Test complete", CancellationToken.None);
await playerB.CloseAsync(WebSocketCloseStatus.NormalClosure, "Test complete", CancellationToken.None);

static async Task SendAsync(ClientWebSocket socket, ClientMessage message)
{
    var bytes = JsonSerializer.SerializeToUtf8Bytes(message, new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        IncludeFields = true
    });
    await socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None);
}

static async Task<ServerMessage> ReadAsync(ClientWebSocket socket)
{
    var message = await ReadRawAsync(socket, CancellationToken.None);
    if (message.type == GameProtocol.Error)
        throw new InvalidOperationException("Server error: " + message.message);
    return message;
}

static async Task<ServerMessage> ReadRawAsync(
    ClientWebSocket socket, CancellationToken cancellationToken)
{
    var buffer = new byte[8192];
    using var stream = new MemoryStream();
    while (true)
    {
        var result = await socket.ReceiveAsync(
            new ArraySegment<byte>(buffer), cancellationToken);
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

    return message ?? throw new InvalidOperationException("Server sent an unreadable message.");
}

static async Task RequireErrorAsync(ClientWebSocket socket, string expectedText)
{
    var message = await ReadRawAsync(socket, CancellationToken.None);
    Require(message.type == GameProtocol.Error,
        $"Expected server error containing '{expectedText}', but received '{message.type}'.");
    Require(message.message.Contains(expectedText, StringComparison.OrdinalIgnoreCase),
        $"Expected error containing '{expectedText}', but received '{message.message}'.");
}

static void RunDirectCommandRejectionChecks()
{
    var fullRack = Enumerable.Range(0, PlayModeCommandProcessor.MaxRackSize)
        .Select(index => new RackTileState($"full-{index}", "4", true, false, false))
        .ToArray();
    var fullRackPlayer = new GamePlayerState("full-rack-player") { rack = fullRack };
    var fullRackState = new GameMatchState
    {
        players = new[] { fullRackPlayer },
        bag = new GameBagState
        {
            regularEntries = new[] { new BagEntryState("5", 1) }
        }
    };
    bool applied = PlayModeCommandProcessor.TryApply(
        fullRackState, fullRackPlayer.playerId,
        new ClientMessage { type = GameProtocol.DrawFromBag, bagKind = (int)GameBagKind.Regular },
        out bool publicChanged, out bool privateChanged, out string error);
    Require(!applied && error == "Your rack is full.",
        "A draw that exceeded the rack limit was not rejected.");
    Require(!publicChanged && !privateChanged &&
            fullRackPlayer.rack.Length == PlayModeCommandProcessor.MaxRackSize &&
            fullRackState.bag.GetRemainingCount(GameBagKind.Regular) == 1,
        "A rejected full-rack draw mutated the rack or bag.");

    var facingPlayer = new GamePlayerState("facing-player");
    var facingBall = new GameBallState("directional-1", "-", 2, 3) { facing = 0 };
    var facingState = new GameMatchState
    {
        sharedBoard = new GameBoardState { balls = new[] { facingBall } },
        players = new[] { facingPlayer }
    };
    applied = PlayModeCommandProcessor.TryApply(
        facingState, facingPlayer.playerId,
        new ClientMessage
        {
            type = GameProtocol.SetBallFacing,
            boardId = "shared",
            ballId = "directional-1",
            facing = 2
        },
        out publicChanged, out privateChanged, out error);
    Require(applied && publicChanged && !privateChanged && facingBall.facing == 2,
        "Directional facing command was not applied as a public board change.");

    var miniTransferPlayer = new GamePlayerState("mini-transfer-player")
    {
        miniBoard = new GameBoardState
        {
            balls = new[]
            {
                new GameBallState("mini-transfer-ball", "-", 4, 2)
                {
                    isBagBall = true,
                    facing = 0
                }
            }
        }
    };
    var miniTransferState = new GameMatchState
    {
        sharedBoard = new GameBoardState(),
        players = new[] { miniTransferPlayer }
    };
    var miniTransferCommand = new ClientMessage
    {
        type = GameProtocol.MoveBoardBall,
        sourceBoardId = "mini",
        targetBoardId = "shared",
        ballId = "mini-transfer-ball",
        x = 7,
        y = 3,
        facing = 2
    };
    applied = PlayModeCommandProcessor.TryApply(
        miniTransferState, miniTransferPlayer.playerId, miniTransferCommand,
        out publicChanged, out privateChanged, out error);
    Require(applied && publicChanged && privateChanged &&
            miniTransferState.sharedBoard.TryGetBall("mini-transfer-ball", out GameBallState transferred) &&
            transferred.x == 7 && transferred.y == 3 && transferred.facing == 2,
        "Mini-to-shared transfer did not preserve the submitted tile facing.");
    Require(!GameProtocol.IsMiniBoardAction(miniTransferCommand),
        "Mini-to-shared transfer incorrectly requested a private mini-board rebuild.");
    Console.WriteLine("Mini-to-shared transfer preserved local facing without advancing the mini-board revision.");

    var multiBallPlayer = new GamePlayerState("multi-ball-player")
    {
        rack = new[] { new RackTileState("multi-tile", "Monster", true, true, true) }
    };
    var multiBallState = new GameMatchState
    {
        players = new[] { multiBallPlayer },
        sharedBoard = new GameBoardState()
    };
    applied = PlayModeCommandProcessor.TryApply(
        multiBallState, multiBallPlayer.playerId,
        new ClientMessage
        {
            type = GameProtocol.PlaceRackBall,
            rackTileId = "multi-tile",
            targetBoardId = "shared",
            x = 0,
            y = 0
        },
        out publicChanged, out privateChanged, out error);
    Require(!applied && error.Contains("Multi-ball monsters are not supported", StringComparison.Ordinal),
        "An unsupported multi-ball tile was not rejected.");
    Require(!publicChanged && !privateChanged &&
            multiBallPlayer.rack.Length == 1 &&
            multiBallState.sharedBoard.balls.Length == 0,
        "A rejected multi-ball placement mutated the rack or board.");
}

static void Require(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}