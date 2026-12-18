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
        if (match == null) throw new ArgumentNullException(nameof(match));
        if (mainBoard == null) throw new ArgumentNullException(nameof(mainBoard));
        if (miniBoard == null) throw new ArgumentNullException(nameof(miniBoard));
        if (rack == null) throw new ArgumentNullException(nameof(rack));

        if (!match.TryGetPlayer(playerId, out GamePlayerState player))
            throw new InvalidOperationException("Player state not found: " + playerId);

        match.sharedBoard = GridBoardStateAdapter.Capture(mainBoard);
        player.rack = RackStateAdapter.Capture(rack);
        player.miniBoard = GridBoardStateAdapter.Capture(miniBoard);
    }

    public static void RestoreFrom(
        GameMatchState match,
        string playerId,
        GridBoardManager mainBoard,
        GridBoardManager miniBoard,
        TileRackUI rack)
    {
        if (match == null) throw new ArgumentNullException(nameof(match));
        if (mainBoard == null) throw new ArgumentNullException(nameof(mainBoard));
        if (miniBoard == null) throw new ArgumentNullException(nameof(miniBoard));
        if (rack == null) throw new ArgumentNullException(nameof(rack));

        if (!match.TryGetPlayer(playerId, out GamePlayerState player))
            throw new InvalidOperationException("Player state not found: " + playerId);

        // The main board is public and identical for both players. The rack
        // and mini board are restored only from the requesting player's state.
        GridBoardStateAdapter.Restore(mainBoard, match.sharedBoard);
        RackStateAdapter.Restore(rack, player.rack);
        GridBoardStateAdapter.Restore(miniBoard, player.miniBoard);
    }
}
