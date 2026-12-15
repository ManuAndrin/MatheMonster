using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Decides whether two balls on a grid board are "connected" for math.
///
/// Rule: two 4-adjacent balls connect iff the sides they present to each
/// other are exactly one Out and one In.
///   Out  <-> In    connect
///   In   <-> In    ignore
///   Out  <-> Out   ignore at connection layer; BallSyntaxChecker flags red
///   Flat <-> any   ignore
///
/// Side profiles are owned by BallSides.
/// </summary>
public static class GridConnectionRules
{
    public static bool AreConnected(GridBoard board, BallNumber a, BallNumber b)
    {
        if (board == null || a == null || b == null || a == b) return false;
        // Text is not part of the mathematical graph. Functional balls keep
        // their existing board-side connection semantics in Build and Dev.
        if (a.IsTextBall || b.IsTextBall ||
            !a.IsModeContentValid || !b.IsModeContentValid) return false;

        var cellA = board.CellOf(a);
        var cellB = board.CellOf(b);
        if (cellA == null || cellB == null) return false;

        Vector2Int delta = cellB.Value - cellA.Value;

        if (IsWall(a) || IsWall(b)) return false;
        if (Mathf.Abs(delta.x) + Mathf.Abs(delta.y) != 1) return false;

        var aSides = a.GetComponent<BallSides>();
        var bSides = b.GetComponent<BallSides>();
        if (aSides == null || bSides == null) return false;

        var aSide = aSides.GetSide(delta);
        var bSide = bSides.GetSide(-delta);

        BallSideKind aPhysical = PhysicalSide(aSide);
        BallSideKind bPhysical = PhysicalSide(bSide);
        return (aPhysical == BallSideKind.Out && bPhysical == BallSideKind.In)
            || (aPhysical == BallSideKind.In && bPhysical == BallSideKind.Out);
    }

    public static IEnumerable<BallNumber> NeighborsOf(GridBoard board, BallNumber ball)
    {
        if (board == null || ball == null) yield break;

        var cell = board.CellOf(ball);
        if (cell == null) yield break;

        foreach (var d in GridBoard.FourNeighbors)
        {
            var neighborCell = cell.Value + d;
            if (!board.TryGet(neighborCell, out var neighbor)) continue;
            if (neighbor == null || neighbor == ball) continue;
            if (AreConnected(board, ball, neighbor)) yield return neighbor;
        }
    }

    public static Dictionary<BallNumber, List<BallNumber>> BuildNeighborMap(
        GridBoard board, IList<BallNumber> balls)
    {
        var map = new Dictionary<BallNumber, List<BallNumber>>();
        if (board == null || balls == null) return map;

        for (int i = 0; i < balls.Count; i++)
            map[balls[i]] = new List<BallNumber>();

        for (int i = 0; i < balls.Count; i++)
        {
            for (int j = i + 1; j < balls.Count; j++)
            {
                if (AreConnected(board, balls[i], balls[j]))
                {
                    map[balls[i]].Add(balls[j]);
                    map[balls[j]].Add(balls[i]);
                }
            }
        }
        return map;
    }

    /// <summary>
    /// True if the two 4-adjacent balls present Out to each other.
    /// This is a violation (two plugs can't mate), not a connection.
    /// Used by BallSyntaxChecker's red pass.
    /// </summary>
    public static bool IsOutOutViolation(
        GridBoard board, BallNumber a, BallNumber b)
    {
        if (board == null || a == null || b == null || a == b) return false;
        if (a.IsTextBall || b.IsTextBall ||
            !a.IsModeContentValid || !b.IsModeContentValid) return false;

        var cellA = board.CellOf(a);
        var cellB = board.CellOf(b);
        if (cellA == null || cellB == null) return false;

        Vector2Int delta = cellB.Value - cellA.Value;
        if (Mathf.Abs(delta.x) + Mathf.Abs(delta.y) != 1) return false;
        if (IsWall(a) || IsWall(b)) return false;

        var aSides = a.GetComponent<BallSides>();
        var bSides = b.GetComponent<BallSides>();
        if (aSides == null || bSides == null) return false;

        return PhysicalSide(aSides.GetSide(delta)) == BallSideKind.Out
            && PhysicalSide(bSides.GetSide(-delta)) == BallSideKind.Out;
    }

    private static BallSideKind PhysicalSide(BallSideKind side)
    {
        if (side == BallSideKind.DirectionalInput) return BallSideKind.In;
        if (side == BallSideKind.DirectionalOutput) return BallSideKind.Out;
        return side;
    }

    public static bool IsWall(BallNumber ball)
    {
        if (ball == null) return false;
        BallClassification interpretation = ball.Interpretation;
        if (interpretation.Category != BallCategory.FunctionalBalls ||
            interpretation.Subcategory != BallSubcategory.StateControl)
            return false;
        string t = BallShapes.Normalize(ball.GetMathContent());
        return t == "stop" || t == "immovable" || t == "pause";
    }
}