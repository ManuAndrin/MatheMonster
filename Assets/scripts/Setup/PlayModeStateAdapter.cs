using System;
using MatheMonster.GameCore;

/// <summary>
/// Captures and restores the real Unity Play Mode boards and rack through the
/// shared data model. This is the bridge used by both local and network sessions.
/// </summary>
public static class PlayModeStateAdapter
{
    public static void CaptureInto(
        GameMatchState match,
        string playerId,
        GridBoardManager mainBoard,
        GridBoardManager miniBoard,
        TileRackUI rack)
    {
        EnsurePlayMode();
        if (match == null) throw new ArgumentNullException(nameof(match));
        if (mainBoard == null) throw new ArgumentNullException(nameof(mainBoard));
        if (miniBoard == null) throw new ArgumentNullException(nameof(miniBoard));
        if (rack == null) throw new ArgumentNullException(nameof(rack));

        if (!match.TryGetPlayer(playerId, out GamePlayerState player))
            throw new InvalidOperationException("Player state not found: " + playerId);

        GameBoardState sharedSnapshot = GridBoardStateAdapter.Capture(mainBoard);
        GameBoardState miniSnapshot = GridBoardStateAdapter.Capture(miniBoard);
        RackTileState[] rackSnapshot = RackStateAdapter.Capture(rack);

        ValidateNoMultiBall(sharedSnapshot, "main board");
        ValidateNoMultiBall(miniSnapshot, "mini board");
        foreach (RackTileState tile in rackSnapshot)
            if (tile != null && (tile.isMultiBall ||
                (tile.isMonster && MultiBallMonsterFactory.FindDefinition(tile.content) != null)))
                throw new InvalidOperationException("Multi-ball monsters are not supported in multiplayer yet.");

        ValidateUniqueIds(sharedSnapshot, miniSnapshot, rackSnapshot);

        // Assign only after every part has been captured and validated.
        match.sharedBoard = sharedSnapshot;
        player.rack = rackSnapshot;
        player.miniBoard = miniSnapshot;
    }

    public static void RestoreFrom(
        GameMatchState match,
        string playerId,
        GridBoardManager mainBoard,
        GridBoardManager miniBoard,
        TileRackUI rack,
        bool restoreMiniBoard = true)
    {
        EnsurePlayMode();
        if (match == null) throw new ArgumentNullException(nameof(match));
        if (mainBoard == null) throw new ArgumentNullException(nameof(mainBoard));
        if (miniBoard == null) throw new ArgumentNullException(nameof(miniBoard));
        if (rack == null) throw new ArgumentNullException(nameof(rack));

        if (!match.TryGetPlayer(playerId, out GamePlayerState player))
            throw new InvalidOperationException("Player state not found: " + playerId);

        // Validate the complete snapshot before mutating any live Unity objects.
        ValidateNoMultiBall(match.sharedBoard, "main board");
        ValidateNoMultiBall(player.miniBoard, "mini board");
        ValidateUniqueIds(match.sharedBoard, player.miniBoard, player.rack);

        // Rack and main-board updates are independent of the private mini board.
        // Only rebuild the mini board when its dedicated revision has changed.
        GridBoardStateAdapter.Restore(mainBoard, match.sharedBoard);
        RackStateAdapter.Restore(rack, player.rack);
        if (restoreMiniBoard)
            GridBoardStateAdapter.Restore(miniBoard, player.miniBoard);
    }

    private static void EnsurePlayMode()
    {
        if (!(GameModeHost.CurrentMode is PlayMode))
            throw new InvalidOperationException("Multiplayer state adapters can only be used in Play Mode.");
    }

    private static void ValidateUniqueIds(
        GameBoardState shared,
        GameBoardState mini,
        RackTileState[] rack)
    {
        var ids = new System.Collections.Generic.HashSet<string>();

        AddBoardIds(shared, ids);
        AddBoardIds(mini, ids);

        if (rack == null) return;
        foreach (RackTileState tile in rack)
        {
            if (tile == null || string.IsNullOrWhiteSpace(tile.id) || !ids.Add(tile.id))
                throw new InvalidOperationException("Match snapshot contains a missing or duplicate tile ID.");
        }
    }

    private static void AddBoardIds(
        GameBoardState board,
        System.Collections.Generic.HashSet<string> ids)
    {
        if (board == null || board.balls == null) return;
        foreach (GameBallState ball in board.balls)
        {
            if (ball == null || string.IsNullOrWhiteSpace(ball.id) || !ids.Add(ball.id))
                throw new InvalidOperationException("Match snapshot contains a missing or duplicate ball ID.");
        }
    }

    private static void ValidateNoMultiBall(GameBoardState board, string boardName)
    {
        if (board == null || board.balls == null) return;

        foreach (GameBallState ball in board.balls)
        {
            if (ball != null && ball.isMultiBallMonsterPart)
                throw new InvalidOperationException(
                    "Multi-ball monsters are not supported in multiplayer yet (" + boardName + ").");
        }
    }
}
