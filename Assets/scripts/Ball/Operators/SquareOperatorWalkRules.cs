using UnityEngine;

internal static class SquareOperatorWalkRules
{
    internal static bool HasFreeDestination(
        GridBoardManager board, Vector2Int center)
    {
        var self = board.GetOrNull(center);
        if (self == null) return false;

        if (!TryGetWalkPipe(
                board, center, out Vector2Int direction, out _))
            return false;

        var group = LockedGroup.Collect(board, self);
        return LockedGroup.CanMoveGroup(board, group, direction);
    }

    internal static void ExecuteWalk(
        GridBoardManager board, Vector2Int center)
    {
        var self = board.GetOrNull(center);
        if (self == null) return;

        if (!TryGetWalkPipe(
                board, center, out Vector2Int direction, out _))
            return;

        var group = LockedGroup.Collect(board, self);

        foreach (var member in group)
        {
            var op = member.GetComponent<SquareOperator>();
            if (op == null || !op.IsActive || !op.IsOn)
                continue;

            string norm = BallShapes.Normalize(member.GetMathContent());
            if (norm != "walk" && norm != "walker")
                continue;

            var memberGrid = member.GetComponent<GridBall>();
            if (memberGrid == null || !memberGrid.IsPlaced)
                return;

            int pipeCount = CountWalkPipes(board, memberGrid.Cell);
            if (pipeCount == 0)
                continue;
            if (pipeCount > 1)
                return;

            if (!TryGetWalkPipe(
                    board, memberGrid.Cell,
                    out Vector2Int memberDirection, out _))
                return;

            if (memberDirection != direction)
                return;
        }

        LockedGroup.TryMoveGroup(board, group, direction);
    }

    internal static bool ConnectsTo(
        GridBoardManager board,
        Vector2Int center,
        Vector2Int otherCell,
        bool isOn)
    {
        if (!isOn)
            return false;

        if (!TryGetWalkPipe(
                board, center, out _, out BallNumber pipe))
            return false;

        var pipeCell = board.CellOf(pipe);
        return pipeCell.HasValue && pipeCell.Value == otherCell;
    }

    private static int CountWalkPipes(
        GridBoardManager board, Vector2Int center)
    {
        if (board == null) return 0;

        int count = 0;
        foreach (var d in GridBoard.FourNeighbors)
        {
            var candidate = board.GetOrNull(center + d);
            if (candidate == null) continue;
            if (!DirectionalTransferRules.IsPipeContent(candidate))
                continue;

            var dop = candidate.GetComponent<DirectionalOperator>();
            if (dop == null || !dop.IsActive)
                continue;

            if (dop.BaseDirection == -d && dop.TipDirection == d)
                count++;
        }
        return count;
    }

    internal static bool TryGetWalkPipe(
        GridBoardManager board,
        Vector2Int center,
        out Vector2Int direction,
        out BallNumber pipe)
    {
        direction = Vector2Int.zero;
        pipe = null;
        if (board == null) return false;

        int matches = 0;
        foreach (var d in GridBoard.FourNeighbors)
        {
            var candidate = board.GetOrNull(center + d);
            if (candidate == null) continue;
            if (!DirectionalTransferRules.IsPipeContent(candidate))
                continue;

            var dop = candidate.GetComponent<DirectionalOperator>();
            if (dop == null || !dop.IsActive)
                continue;

            if (dop.BaseDirection != -d || dop.TipDirection != d)
                continue;

            matches++;
            direction = d;
            pipe = candidate;
        }
        return matches == 1;
    }
}
