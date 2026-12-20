using System;
using System.Collections.Generic;
using MatheMonster.GameCore;

namespace MatheMonster.Server;

/// <summary>
/// Validates the host's initial Play Mode snapshot before it becomes
/// authoritative server state. This prevents malformed or unsupported
/// client-provided data from bypassing normal gameplay command checks.
/// </summary>
public static class PlayModeStateValidator
{
    public static bool ValidateSharedBoardAndBag(
        GameBoardState? sharedBoard, GameBagState? bag, out string error)
    {
        var ids = new HashSet<string>();
        if (!ValidateBoard(sharedBoard, ids, requireBagBalls: true, "shared board", out error))
            return false;
        return ValidateBag(bag, out error);
    }

    public static bool ValidatePlayerState(
        GamePlayerState? player,
        GameBoardState? sharedBoard,
        IEnumerable<GamePlayerState> existingPlayers,
        out string error)
    {
        error = "";
        if (player == null)
        {
            error = "Initial player state is missing.";
            return false;
        }

        var ids = new HashSet<string>();
        if (!ValidateBoard(sharedBoard, ids, requireBagBalls: true, "shared board", out error))
            return false;

        foreach (GamePlayerState existing in existingPlayers ?? Array.Empty<GamePlayerState>())
        {
            if (existing == null) continue;
            if (!ValidateRack(existing.rack, ids, out error) ||
                !ValidateBoard(existing.miniBoard, ids, requireBagBalls: false, "another player's mini board", out error))
                return false;
        }

        return ValidateRack(player.rack, ids, out error) &&
               ValidateBoard(player.miniBoard, ids, requireBagBalls: false, "mini board", out error);
    }

    private static bool ValidateBoard(
        GameBoardState? board,
        HashSet<string> ids,
        bool requireBagBalls,
        string label,
        out string error)
    {
        error = "";
        var cells = new HashSet<(int x, int y)>();
        foreach (GameBallState? ball in board?.balls ?? Array.Empty<GameBallState>())
        {
            if (ball == null || string.IsNullOrWhiteSpace(ball.id) ||
                (requireBagBalls && string.IsNullOrEmpty(ball.content)) ||
                !ids.Add(ball.id) || !cells.Add((ball.x, ball.y)))
            {
                error = $"The {label} contains a missing/duplicate ID, empty content, or occupied cell.";
                return false;
            }

            if (ball.isMultiBallMonsterPart || (requireBagBalls && !ball.isBagBall))
            {
                error = $"The {label} contains a ball that is not supported in Play Mode multiplayer.";
                return false;
            }
        }

        return true;
    }

    private static bool ValidateRack(
        RackTileState[]? rack, HashSet<string> ids, out string error)
    {
        error = "";
        rack ??= Array.Empty<RackTileState>();
        if (rack.Length > PlayModeCommandProcessor.MaxRackSize)
        {
            error = "The initial rack exceeds the maximum size.";
            return false;
        }

        foreach (RackTileState? tile in rack)
        {
            if (tile == null || string.IsNullOrWhiteSpace(tile.id) ||
                string.IsNullOrEmpty(tile.content) || !ids.Add(tile.id))
            {
                error = "The initial rack contains a missing/duplicate ID or empty content.";
                return false;
            }

            if (!tile.isBagBall || tile.isMultiBall)
            {
                error = "Play Mode multiplayer racks may only contain supported bag balls.";
                return false;
            }
        }

        return true;
    }

    private static bool ValidateBag(GameBagState? bag, out string error)
    {
        error = "";
        if (bag == null)
        {
            error = "The initial bag configuration is missing.";
            return false;
        }

        return ValidateBagEntries(bag.regularEntries, "regular", out error) &&
               ValidateBagEntries(bag.monsterEntries, "monster", out error);
    }

    private static bool ValidateBagEntries(
        BagEntryState?[]? entries, string label, out string error)
    {
        error = "";
        entries ??= Array.Empty<BagEntryState>();
        if (entries.Length > 256)
        {
            error = $"The {label} bag contains too many different entry types.";
            return false;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        int total = 0;
        foreach (BagEntryState? entry in entries)
        {
            if (entry == null || string.IsNullOrWhiteSpace(entry.content) ||
                entry.content.Length > 32 || entry.count < 0 || entry.count > 9999 ||
                !seen.Add(entry.content))
            {
                error = $"The {label} bag contains an invalid or duplicate entry.";
                return false;
            }

            total += entry.count;
            if (total > 50000)
            {
                error = $"The {label} bag exceeds the maximum total quantity.";
                return false;
            }
        }

        return true;
    }
}
