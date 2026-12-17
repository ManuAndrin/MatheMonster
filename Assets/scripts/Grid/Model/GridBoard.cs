using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pure data model for one grid board (main board or mini-board).
/// Holds balls in cells. No rendering, no events, no networking.
/// </summary>
public class GridBoard
{
    // Shared world-space cell size. GameSceneSetup converts its pixel setting
    // using the active camera's orthographic size and pixel height.
    public static float CellSize { get; private set; } = 8.58f;

    public static void SetCellSize(float worldUnits)
    {
        if (worldUnits > 0f && !float.IsNaN(worldUnits) && !float.IsInfinity(worldUnits))
            CellSize = worldUnits;
    }

    private readonly Dictionary<Vector2Int, BallNumber> _cells =
        new Dictionary<Vector2Int, BallNumber>();

        // ---- Bracket levels (per cell) ----
    // 0 = none, 1..3 = nested bracket depth. Only cells with balls can be
    // bracketed. Levels cycle 0 -> 1 -> 2 -> 3 -> 0 on Tab.

    private readonly Dictionary<Vector2Int, int> _bracketLevels =
        new Dictionary<Vector2Int, int>();

    public int GetBracketLevel(Vector2Int cell)
        => _bracketLevels.TryGetValue(cell, out int lvl) ? lvl : 0;

    public void SetBracketLevel(Vector2Int cell, int level)
    {
        level = Mathf.Clamp(level, 0, 3);
        int previous = GetBracketLevel(cell);
        if (previous == level) return;

        if (level == 0)
            _bracketLevels.Remove(cell);
        else
            _bracketLevels[cell] = level;

        BracketChanged?.Invoke(cell, level);
    }

    public void ClearBracket(Vector2Int cell) => SetBracketLevel(cell, 0);

    public IEnumerable<KeyValuePair<Vector2Int, int>> AllBracketCells
        => _bracketLevels;

    /// <summary>Fired when a cell's bracket level changes. (cell, newLevel)</summary>
    public event Action<Vector2Int, int> BracketChanged;

    public int Count => _cells.Count;

    public IEnumerable<KeyValuePair<Vector2Int, BallNumber>> AllCells => _cells;

    // ---- Query ----

    public bool TryGet(Vector2Int cell, out BallNumber ball)
        => _cells.TryGetValue(cell, out ball);

    public bool IsOccupied(Vector2Int cell)
        => _cells.ContainsKey(cell);

    public BallNumber GetOrNull(Vector2Int cell)
        => _cells.TryGetValue(cell, out var b) ? b : null;

    public Vector2Int? CellOf(BallNumber ball)
    {
        if (ball == null) return null;
        foreach (var kv in _cells)
            if (kv.Value == ball) return kv.Key;
        return null;
    }

    // ---- Mutation ----

    /// <summary>
    /// Place a ball at a cell. Returns the ball that was previously there
    /// (or null if empty). Caller is responsible for updating that ball's
    /// container registration if it was displaced.
    /// </summary>
    public BallNumber Place(Vector2Int cell, BallNumber ball)
    {
        if (ball == null) return null;
        _cells.TryGetValue(cell, out var previous);
        _cells[cell] = ball;
        return previous;
    }

    /// <summary>
    /// Remove whatever ball is at the cell. Returns the removed ball or null.
    /// </summary>
    public BallNumber Remove(Vector2Int cell)
    {
        if (_cells.TryGetValue(cell, out var b))
        {
            _cells.Remove(cell);
            return b;
        }
        return null;
    }

    /// <summary>
    /// Swap the contents of two cells. Both must already be occupied or
    /// the caller should use Place instead.
    /// </summary>
    public void Swap(Vector2Int a, Vector2Int b)
    {
        if (a == b) return;
        _cells.TryGetValue(a, out var ballA);
        _cells.TryGetValue(b, out var ballB);
        if (ballA == null && ballB == null) return;

        if (ballB != null) _cells[a] = ballB; else _cells.Remove(a);
        if (ballA != null) _cells[b] = ballA; else _cells.Remove(b);
    }

        public void Clear()
    {
        _cells.Clear();
        _bracketLevels.Clear();
    }

    // ---- Adjacency ----

    public static readonly Vector2Int[] FourNeighbors =
    {
        new Vector2Int( 0,  1),  // N
        new Vector2Int( 1,  0),  // E
        new Vector2Int( 0, -1),  // S
        new Vector2Int(-1,  0),  // W
    };

    public IEnumerable<BallNumber> FourAdjacentBalls(Vector2Int cell)
    {
        foreach (var d in FourNeighbors)
            if (_cells.TryGetValue(cell + d, out var b))
                yield return b;
    }
}