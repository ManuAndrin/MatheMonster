
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Calculates groups from explicit operator connections.
/// Physical adjacency alone does not create a connection.
/// </summary>
public static class LockedGroup
{
    public static List<BallNumber> Collect(
        GridBoardManager board, BallNumber start)
    {
        var result = new List<BallNumber>();

        if (board == null || start == null)
            return result;

        var visited = new HashSet<BallNumber>();
        var queue = new Queue<BallNumber>();

        visited.Add(start);
        queue.Enqueue(start);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            result.Add(current);

            var currentCell = board.CellOf(current);
            if (currentCell == null) continue;

            foreach (var d in GridBoard.FourNeighbors)
            {
                var neighbour = board.GetOrNull(currentCell.Value + d);
                if (neighbour == null || visited.Contains(neighbour))
                    continue;

                if (!AreConnected(board, current, neighbour))
                    continue;

                visited.Add(neighbour);
                queue.Enqueue(neighbour);
            }
        }

        return result;
    }

    private static bool AreConnected(
        GridBoardManager board, BallNumber a, BallNumber b)
    {
        var cellA = board.CellOf(a);
        var cellB = board.CellOf(b);

        if (cellA == null || cellB == null)
            return false;

        var opA = a.GetComponent<SquareOperator>();
        if (opA != null &&
            opA.CreatesConnectionTo(board, cellB.Value))
            return true;

        var opB = b.GetComponent<SquareOperator>();
        if (opB != null &&
            opB.CreatesConnectionTo(board, cellA.Value))
            return true;

        return false;
    }

    
public static bool CanMoveGroup(
    GridBoardManager board,
    List<BallNumber> group,
    Vector2Int delta)
{
    if (board == null || group == null || group.Count == 0)
        return false;

    if (delta == Vector2Int.zero)
        return false;

    var sourceCells = new HashSet<Vector2Int>();

    foreach (var ball in group)
    {
        if (ball == null || ball.IsLockedByPlayer)
            return false;

        var cell = board.CellOf(ball);
        if (!cell.HasValue) return false;

        string content = BallShapes.Normalize(ball.GetMathContent());
        if (content == "stop" || content == "pause" ||
            content == "immovable")
            return false;

        sourceCells.Add(cell.Value);
    }

    int steps = Mathf.Abs(delta.x) + Mathf.Abs(delta.y);

    Vector2Int stepDirection = new Vector2Int(
        delta.x == 0 ? 0 : delta.x / Mathf.Abs(delta.x),
        delta.y == 0 ? 0 : delta.y / Mathf.Abs(delta.y));

    foreach (var ball in group)
    {
        Vector2Int from = board.CellOf(ball).Value;

        for (int step = 1; step <= steps; step++)
        {
            Vector2Int cell = from + stepDirection * step;

            if (sourceCells.Contains(cell))
                continue;

            if (board.IsOccupied(cell))
                return false;
        }
    }

    return true;
}


    public static bool TryMoveGroup(
        GridBoardManager board,
        List<BallNumber> group,
        Vector2Int delta)
    {
        if (!CanMoveGroup(board, group, delta))
            return false;

        var moves = new List<(BallNumber ball, Vector2Int from, Vector2Int to)>();

        foreach (var ball in group)
        {
            Vector2Int from = board.CellOf(ball).Value;
            moves.Add((ball, from, from + delta));
        }

        foreach (var move in moves)
            board.Remove(move.from);

        foreach (var move in moves)
        {
            board.Place(move.to, move.ball);

            var gridBall = move.ball.GetComponent<GridBall>();
            if (gridBall != null)
                gridBall.SetPlacement(board, move.to);
            else
                move.ball.transform.position = board.CellToWorld(move.to);
        }

        return true;
    }
}
