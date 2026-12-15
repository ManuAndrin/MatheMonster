using System.Collections.Generic;
using UnityEngine;

/// <summary>Operations shared by the component balls of a multi-ball monster.</summary>
public static class MultiBallMonsterRuntime
{
    public static List<Vector2Int> GetGroupCells(GridBoardManager board, string groupId)
    {
        var cells = new List<Vector2Int>();
        if (board == null || string.IsNullOrEmpty(groupId)) return cells;
        foreach (var kv in board.Board.AllCells)
        {
            var part = kv.Value != null ? kv.Value.GetComponent<MultiBallMonsterPart>() : null;
            if (part != null && part.GroupId == groupId)
                cells.Add(kv.Key);
        }
        return cells;
    }

    public static void DeleteGroup(GridBoardManager board, string groupId)
    {
        foreach (var cell in GetGroupCells(board, groupId))
        {
            var ball = board.GetOrNull(cell);
            if (ball == null) continue;
            board.ClearBracket(cell);
            board.Remove(cell);
            if (ball.gameObject != null) Object.Destroy(ball.gameObject);
        }
    }
}
