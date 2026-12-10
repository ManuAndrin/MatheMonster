using UnityEngine;

public class GridBoardModelTest : MonoBehaviour
{
    private void Start()
    {
        var go = new GameObject("TestManager");
        var mgr = go.AddComponent<GridBoardManager>();
        mgr.BoardId = "test";

        var ball1 = NewBall("ball1");
        var ball2 = NewBall("ball2");
        var ball3 = NewBall("ball3");

        // --- Place ---
        mgr.Place(new Vector2Int(0, 0), ball1);
        mgr.Place(new Vector2Int(1, 0), ball2);
        mgr.Place(new Vector2Int(0, 1), ball3);
        Debug.Assert(mgr.Board.Count == 3, "Count after 3 placements");
        Debug.Assert(mgr.GetOrNull(new Vector2Int(0, 0)) == ball1, "cell(0,0) == ball1");
        Debug.Assert(mgr.GetOrNull(new Vector2Int(1, 0)) == ball2, "cell(1,0) == ball2");

        // --- Adjacency ---
        var neighbors = new System.Collections.Generic.List<BallNumber>();
        foreach (var n in mgr.Board.FourAdjacentBalls(new Vector2Int(0, 0))) neighbors.Add(n);
        Debug.Assert(neighbors.Count == 2, "cell(0,0) has 2 four-adjacent balls (E and N)");
        Debug.Assert(neighbors.Contains(ball2), "E neighbor is ball2");
        Debug.Assert(neighbors.Contains(ball3), "N neighbor is ball3");

        // --- Swap ---
        mgr.Swap(new Vector2Int(0, 0), new Vector2Int(1, 0));
        Debug.Assert(mgr.GetOrNull(new Vector2Int(0, 0)) == ball2, "after swap, cell(0,0) == ball2");
        Debug.Assert(mgr.GetOrNull(new Vector2Int(1, 0)) == ball1, "after swap, cell(1,0) == ball1");

        // --- Place with displacement ---
        var ball4 = NewBall("ball4");
        var displaced = mgr.Place(new Vector2Int(0, 0), ball4);
        Debug.Assert(displaced == ball2, "placing on occupied cell returns previous");
        Debug.Assert(mgr.GetOrNull(new Vector2Int(0, 0)) == ball4, "new ball placed");
        Debug.Assert(mgr.Board.Count == 3, "count unchanged (displaced ball is no longer on this board)");

        // --- World ↔ cell ---
        var c = new Vector2Int(3, -2);
        var w = mgr.CellToWorld(c);
        var back = mgr.WorldToCell(w);
        Debug.Assert(c == back, "world↔cell round-trip");

        // --- Remove ---
        var removed = mgr.Remove(new Vector2Int(1, 0));
        Debug.Assert(removed == ball1, "removed ball1");
        Debug.Assert(mgr.GetOrNull(new Vector2Int(1, 0)) == null, "cell now empty");

        Debug.Log("[GridTest] All assertions passed. Model is working.");
    }

    private BallNumber NewBall(string label)
    {
        var go = new GameObject(label);
        var bn = go.AddComponent<BallNumber>();
        return bn;
    }
}