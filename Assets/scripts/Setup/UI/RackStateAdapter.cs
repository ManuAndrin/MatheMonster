using System;
using System.Collections.Generic;
using MatheMonster.GameCore;

/// <summary>
/// Converts the live Play Mode rack UI to and from the Unity-independent
/// player rack data used by local and network game sessions.
/// </summary>
public static class RackStateAdapter
{
    public static RackTileState[] Capture(TileRackUI rack)
    {
        if (rack == null) return Array.Empty<RackTileState>();

        IReadOnlyList<TileRackUI.RackEntry?> entries = rack.GetAllTiles();
        var result = new List<RackTileState>(entries.Count);

        for (int i = 0; i < entries.Count; i++)
        {
            if (!entries[i].HasValue) continue;

            TileRackUI.RackEntry entry = entries[i].Value;
            result.Add(new RackTileState(
                entry.Id,
                entry.Content,
                entry.IsBagBall,
                entry.IsMonster,
                entry.IsMultiBall));
        }

        return result.ToArray();
    }

    public static void Restore(TileRackUI rack, RackTileState[] state)
    {
        if (rack == null) throw new ArgumentNullException(nameof(rack));

        if (state == null)
            state = Array.Empty<RackTileState>();

        if (state.Length > TileRackUI.MaxHandSize)
            throw new InvalidOperationException("Rack snapshot exceeds the maximum hand size.");

        var ids = new HashSet<string>();
        foreach (RackTileState tile in state)
        {
            if (tile == null || string.IsNullOrWhiteSpace(tile.id))
                throw new InvalidOperationException("Rack snapshot contains a tile without an ID.");
            if (!ids.Add(tile.id))
                throw new InvalidOperationException("Rack snapshot contains duplicate tile ID: " + tile.id);
            if (tile.isMultiBall ||
                (tile.isMonster && MultiBallMonsterFactory.FindDefinition(tile.content) != null))
                throw new InvalidOperationException("Multi-ball monsters are not supported in multiplayer yet.");
            if (GameModeHost.CurrentMode is PlayMode && !tile.isBagBall)
                throw new InvalidOperationException("Play Mode rack snapshots may only contain bag balls.");
        }

        rack.ClearAllTiles(false);

        for (int i = 0; i < state.Length; i++)
        {
            RackTileState tile = state[i];
            if (!rack.AddTile(tile.content, tile.isBagBall, tile.isMonster, tile.id, i))
            {
                rack.ClearAllTiles(false);
                throw new InvalidOperationException("Could not restore rack tile: " + tile.id);
            }
        }
    }
}
