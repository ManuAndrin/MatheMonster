using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Static helpers for the destructive board/rack/bag actions exposed by
/// the in-game action strip (Clear Main, Clear Mini, Clear Rack, Reset Bag).
///
/// All of these mutate boards and rack directly, bypassing the drag
/// controller. GridBoardManager.Remove fires CellChanged and TileRackUI
/// destroys its tile GameObjects, so visuals refresh next frame.
/// </summary>
public static class BagActions
{
    private static bool IsMultiplayerActive()
        => PlayModeMultiplayerClient.Instance != null &&
           PlayModeMultiplayerClient.Instance.IsSessionActive;

    /// <summary>Delete every non-bag ball from the main board.</summary>
    public static void ClearMainBoard()
    {
        if (IsMultiplayerActive()) return;
        var ctx = GameModeHost.CurrentContext;
        if (ctx == null || ctx.MainBoard == null) return;
        RemoveBallsByBag(ctx.MainBoard, wantBag: false);
    }

    /// <summary>Delete every non-bag ball from the mini board.</summary>
    public static void ClearMiniBoard()
    {
        if (IsMultiplayerActive()) return;
        var ctx = GameModeHost.CurrentContext;
        if (ctx == null || ctx.MiniBoard == null) return;
        RemoveBallsByBag(ctx.MiniBoard, wantBag: false);
    }

    /// <summary>
    /// Clear the rack. Bag tiles are returned to the bag pool first,
    /// then every tile is destroyed.
    /// </summary>
    public static void ClearRack()
    {
        if (IsMultiplayerActive()) return;
        var rack = Object.FindFirstObjectByType<TileRackUI>();
        if (rack == null) return;
        rack.ClearAllTiles(returnBagBallsToBag: true);
    }

    /// <summary>
    /// Refill the bag from its definition, then delete every bag-marked
    /// ball on every board. Also empties the rack without returning
    /// bag tiles (the pool was just reset — returning would double-count).
    /// </summary>
    public static void ResetBag()
    {
        if (IsMultiplayerActive()) return;
        var bagManager = BagManager.Instance;
        var dc = GridDragController.InstanceOrNull;
        if (bagManager == null || dc == null || dc.Boards == null) return;

        bagManager.RequestReset();

        foreach (var ctx in dc.Boards)
            if (ctx.Board != null)
                RemoveBallsByBag(ctx.Board, wantBag: true);

        var rack = Object.FindFirstObjectByType<TileRackUI>();
        if (rack != null) rack.ClearAllTiles(returnBagBallsToBag: false);
    }

    private static void RemoveBallsByBag(GridBoardManager board, bool wantBag)
    {
        if (board == null) return;

        var toRemove = new List<Vector2Int>();
        foreach (var kv in board.Board.AllCells)
        {
            var ball = kv.Value;
            if (ball == null) continue;
            bool isBag = ball.GetComponent<BagBallMarker>() != null;
            if (isBag != wantBag) continue;
            toRemove.Add(kv.Key);
        }

        foreach (var cell in toRemove)
        {
            var ball = board.GetOrNull(cell);
            if (ball == null) continue;
            board.ClearBracket(cell);
            board.Remove(cell);
            if (ball.gameObject != null) Object.Destroy(ball.gameObject);
        }
    }
}