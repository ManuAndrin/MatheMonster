using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Spawns predefined grid test arrangements via GridBallFactory.
/// Position offsets are in cell units (not world units).
/// </summary>
public class TestSpawner : MonoBehaviour
{
    [Serializable]
    public class BallPlacement
    {
        public Vector2Int offset;
        public string content;

        [Tooltip("Optional facing override for directional operators (-, /, ^). " +
                 "If null, defaults to West (flat side toward the previous ball).")]
        public DirectionalOperator.Facing? facing;

        [Tooltip("Optional bracket level for this cell. 0 = none, 1..3 = nested. " +
                 "Stage 3.1 only uses level 1.")]
        public int bracketLevel = 0;

        public BallPlacement(int x, int y, string content,
                             DirectionalOperator.Facing? facing = null,
                             int bracketLevel = 0)
        {
            offset  = new Vector2Int(x, y);
            this.content = content;
            this.facing  = facing;
            this.bracketLevel = bracketLevel;
        }
    }

    [Serializable]
    public class TestSetup
    {
        public string category;
        public string name;
        public string expected;
        public BallPlacement[] balls;

        public TestSetup(string category, string name, string expected,
                         params BallPlacement[] balls)
        {
            this.category = category;
            this.name     = name;
            this.expected = expected;
            this.balls    = balls;
        }
    }

    [Min(1)]
    [Tooltip("Vertical cell gap between stacked tests when spawning a whole " +
             "category or all tests.")]
    public int StackRows = 4;

    private GridBoardManager _fallbackBoard;
    private readonly List<TestSetup> tests = new List<TestSetup>();

    public IReadOnlyList<TestSetup> Tests => tests;

    private void Awake()
    {
        if (_fallbackBoard == null)
            _fallbackBoard = FindFirstObjectByType<GridBoardManager>();
        BuildTests();
    }

    private GridBoardManager ResolveBoard(GridBoardManager board)
        => board != null ? board : _fallbackBoard;

    // ============================================================
    // Collision query (used by the menu to prompt Replace/Cancel)
    // ============================================================

    /// <summary>
    /// Returns every cell (board-space) that would be written by this test
    /// at the given origin, that is currently occupied.
    /// </summary>
    public List<Vector2Int> GetOccupiedCells(TestSetup setup,
                                             GridBoardManager board,
                                             Vector2Int origin)
    {
        var hits = new List<Vector2Int>();
        board = ResolveBoard(board);
        if (setup?.balls == null || board == null) return hits;

        foreach (var ball in setup.balls)
        {
            if (ball == null || ball.content == null) continue;
            Vector2Int cell = origin + ball.offset;
            if (board.IsOccupied(cell)) hits.Add(cell);
        }
        return hits;
    }

    public List<Vector2Int> GetOccupiedCells(IReadOnlyList<TestSetup> setups,
                                             GridBoardManager board,
                                             Vector2Int origin)
    {
        var hits = new List<Vector2Int>();
        board = ResolveBoard(board);
        if (setups == null || board == null) return hits;

        var seen = new HashSet<Vector2Int>();
        ComputeStackedOrigins(setups, origin, (setup, testOrigin) =>
        {
            foreach (var ball in setup.balls)
            {
                if (ball == null || ball.content == null) continue;
                Vector2Int cell = testOrigin + ball.offset;
                if (!board.IsOccupied(cell)) continue;
                if (seen.Add(cell)) hits.Add(cell);
            }
        });
        return hits;
    }

    // ============================================================
    // Spawning
    // ============================================================

    public void SpawnTest(TestSetup setup, GridBoardManager board, Vector2Int origin)
    {
        board = ResolveBoard(board);
        if (board == null || setup == null) return;
        SpawnTestAt(setup, board, origin, parentOverride: null);
    }

    public void SpawnCategoryTests(string category, GridBoardManager board,
                                   Vector2Int origin, Transform parentOverride = null)
    {
        var list = new List<TestSetup>();
        foreach (var s in tests) if (s.category == category) list.Add(s);
        SpawnStacked(list, board, origin, parentOverride);
    }

    public void SpawnAllTests(GridBoardManager board, Vector2Int origin,
                              Transform parentOverride = null)
    {
        SpawnStacked(tests, board, origin, parentOverride);
    }

    

        private void SpawnStacked(IReadOnlyList<TestSetup> setups,
                              GridBoardManager board, Vector2Int origin,
                              Transform parentOverride)
    {
        board = ResolveBoard(board);
        if (board == null || setups == null || setups.Count == 0) return;

        int rowCursor = 0;
        foreach (var setup in setups)
        {
            if (setup?.balls == null || setup.balls.Length == 0) continue;

            int minY = int.MaxValue, maxY = int.MinValue;
            foreach (var b in setup.balls)
            {
                if (b == null) continue;
                minY = Mathf.Min(minY, b.offset.y);
                maxY = Mathf.Max(maxY, b.offset.y);
            }
            if (minY == int.MaxValue) minY = maxY = 0;

            Vector2Int leftmost = LeftmostOffset(setup);
            Vector2Int testOrigin = new Vector2Int(
                origin.x - leftmost.x,
                origin.y - rowCursor - maxY);

            SpawnTestAt(setup, board, testOrigin, parentOverride);
            rowCursor += (maxY - minY) + StackRows;
        }
    }

    private void ComputeStackedOrigins(IReadOnlyList<TestSetup> setups,
                                       Vector2Int origin,
                                       Action<TestSetup, Vector2Int> visit)
    {
        int rowCursor = 0;
        foreach (var setup in setups)
        {
            if (setup?.balls == null || setup.balls.Length == 0) continue;

            int minY = int.MaxValue, maxY = int.MinValue;
            foreach (var b in setup.balls)
            {
                if (b == null) continue;
                minY = Mathf.Min(minY, b.offset.y);
                maxY = Mathf.Max(maxY, b.offset.y);
            }
            if (minY == int.MaxValue) minY = maxY = 0;

            Vector2Int leftmost = LeftmostOffset(setup);
            Vector2Int testOrigin = new Vector2Int(
                origin.x - leftmost.x,
                origin.y - rowCursor - maxY);

            visit(setup, testOrigin);
            rowCursor += (maxY - minY) + StackRows;
        }
    }

    private static Vector2Int LeftmostOffset(TestSetup setup)
    {
        Vector2Int best = new Vector2Int(int.MaxValue, int.MaxValue);
        foreach (var b in setup.balls)
        {
            if (b == null) continue;
            if (b.offset.x < best.x ||
                (b.offset.x == best.x && b.offset.y < best.y))
                best = b.offset;
        }
        if (best.x == int.MaxValue) best = Vector2Int.zero;
        return best;
    }

    private void SpawnTestAt(TestSetup setup, GridBoardManager board,
                             Vector2Int worldOrigin, Transform parentOverride)
    {
        if (setup?.balls == null) return;

        Transform parent = parentOverride;
        var dc = FindFirstObjectByType<GridDragController>();
        if (parent == null && dc != null)
            parent = dc.transform;

        int layerIndex = 0;
        if (dc != null && dc.Boards != null)
        {
            foreach (var ctx in dc.Boards)
            {
                if (ctx.Board == board) { layerIndex = ctx.LayerIndex; break; }
            }
        }

        foreach (var ball in setup.balls)
        {
            if (ball == null || ball.content == null) continue;

            Vector2Int cell = worldOrigin + ball.offset;
            if (board.IsOccupied(cell)) continue;   // replaced by caller if desired

            var go = GridBallFactory.SpawnBall(
                board, cell, ball.content, false, parent, layerIndex);
            if (go == null) continue;

            var bn = go.GetComponent<BallNumber>();
            if (bn != null)
            {
                bn.SetInputMode(BallInputMode.DisplayKey);
                if (!string.IsNullOrEmpty(ball.content))
                {
                    bn.ApplyTextInput(ball.content, false);
                    bn.RefreshDisplay();
                }
            }

            // Directional operators get a default facing so the prefab's
            // geometry is meaningful the moment it lands.
            {
                var dop = go.GetComponent<DirectionalOperator>();
                if (dop != null && dop.IsActive)
                {
                    var facing = ball.facing ?? DirectionalOperator.Facing.West;
                    dop.SetFacing(facing);
                }
            }

             // Apply bracket level if this placement wants one.
            if (ball.bracketLevel > 0)
                board.SetBracketLevel(cell, ball.bracketLevel);
        }
    }

    private void BuildTests() => tests.AddRange(TestCaseCatalog.CreateAll());
}