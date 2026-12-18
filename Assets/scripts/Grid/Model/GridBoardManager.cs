using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// MonoBehaviour wrapper around a GridBoard. Owns the world↔cell mapping
/// for one board, broadcasts change events, and runs the solver.
/// </summary>
public class GridBoardManager : MonoBehaviour
{
    [Tooltip("Stable id so we can tell which board a ball lives in.")]
    public string BoardId = "main";

    public GridBoard Board { get; private set; } = new GridBoard();

    /// <summary>Fired when the cell contents change. (cell, newBallOrNull)</summary>
    public event Action<Vector2Int, BallNumber> CellChanged;

        public event Action<Vector2Int, int> BracketChanged
    {
        add { Board.BracketChanged += value; }
        remove { Board.BracketChanged -= value; }
    }

        private void Awake()
    {
        Board.BracketChanged += OnBracketChangedInternal;
    }

    private void OnDestroy()
    {
        if (Board != null)
            Board.BracketChanged -= OnBracketChangedInternal;
    }

    private void OnBracketChangedInternal(Vector2Int cell, int level)
    {
        // Bracket layout affects how the solver groups and substitutes cells,
        // so any change is a structural change from the solver's perspective.
        MarkDirty();
    }

    public int GetBracketLevel(Vector2Int cell) => Board.GetBracketLevel(cell);
    public void SetBracketLevel(Vector2Int cell, int level) => Board.SetBracketLevel(cell, level);
    public void ClearBracket(Vector2Int cell) => Board.ClearBracket(cell);


    /// <summary>Fired after every solve pass. Pass result for inspection / UI.</summary>
    public event Action<MathEquationBuilder.BuildResult> Solved;

    public IEnumerable<BallNumber> AllBalls()
    {
        foreach (var kv in Board.AllCells)
            if (kv.Value != null) yield return kv.Value;
    }

    public IReadOnlyList<MathEquationBuilder.ConnectedEquation> CurrentEquations { get; private set; }
        = new List<MathEquationBuilder.ConnectedEquation>();

    // ---- Solver state ----

    private int _lastStructuralVersion = -1;
    private long _lastContentVersion = -1;
    private bool _dirty = true;
    private List<MathEquationBuilder.ClusterProposal> _proposals = new();

    // ---- World ↔ cell ----

    public Vector2Int WorldToCell(Vector3 worldPos)
    {
        return new Vector2Int(
            Mathf.RoundToInt(worldPos.x / GridBoard.CellSize),
            Mathf.RoundToInt(worldPos.y / GridBoard.CellSize));
    }

    public Vector3 CellToWorld(Vector2Int cell)
    {
        return new Vector3(
            cell.x * (float)GridBoard.CellSize,
            cell.y * (float)GridBoard.CellSize,
            0f);
    }

    // ---- Query passthroughs ----

    public BallNumber GetOrNull(Vector2Int cell) => Board.GetOrNull(cell);
    public bool IsOccupied(Vector2Int cell) => Board.IsOccupied(cell);
    public Vector2Int? CellOf(BallNumber ball) => Board.CellOf(ball);

    // ---- Mutations ----

    public BallNumber Place(Vector2Int cell, BallNumber ball)
    {
        if (ball == null) return null;
        var previous = Board.Place(cell, ball);
        MarkDirty();
        CellChanged?.Invoke(cell, ball);
        return previous;
    }

    public BallNumber Remove(Vector2Int cell)
    {
        var removed = Board.Remove(cell);
        if (removed != null)
        {
            MarkDirty();
            CellChanged?.Invoke(cell, null);
        }
        return removed;
    }

    public void Swap(Vector2Int a, Vector2Int b)
    {
        if (a == b) return;
        Board.Swap(a, b);
        MarkDirty();
        CellChanged?.Invoke(a, Board.GetOrNull(a));
        CellChanged?.Invoke(b, Board.GetOrNull(b));
    }

    public void ClearAll()
    {
        var cells = new List<Vector2Int>();
        foreach (var kv in Board.AllCells) cells.Add(kv.Key);
        Board.Clear();
        MarkDirty();
        foreach (var c in cells) CellChanged?.Invoke(c, null);
    }


    private List<BallNumber> GetValidBallsForSolver()
    {
        var active = new List<BallNumber>();
        foreach (var ball in AllBalls())
            if (ball != null && ball.IsModeContentValid && !ball.IsTextBall)
                active.Add(ball);
        return active;
    }

    // ---- Dirty tracking + per-frame solve ----

    private void MarkDirty()
    {
        _dirty = true;
        MathEquationBuilder.MarkConnectionsChanged();
    }

    private void Update()
{
    int structural = MathEquationBuilder.CurrentStructuralVersion;
    bool structChanged = structural != _lastStructuralVersion;
    bool connectionChanged = MathEquationBuilder.IsConnectionDirty();
    bool contentChanged = MathEquationBuilder.IsContentDirty();

    long contentVersionSum = 0;
    foreach (var b in AllBalls())
        if (b != null) contentVersionSum += b.ChangeVersion;

    bool anyBallChanged = contentVersionSum != _lastContentVersion;
    _lastContentVersion = contentVersionSum;

    if (structChanged || connectionChanged) _dirty = true;

    if (!_dirty && !contentChanged && !structChanged && !anyBallChanged) return;

    _lastStructuralVersion = structural;
    _dirty = false;

    
    RunSolve(structChanged || connectionChanged, contentChanged || anyBallChanged);

    // Clear only AFTER the solve has consumed them. This guarantees a flag
    // set mid-frame by a rotation (or any other mutation) is never lost to
    // an early-consume from another code path.
    MathEquationBuilder.ClearConnectionDirty();
    MathEquationBuilder.ClearContentDirty();
}

/// <summary>
/// Force an immediate full re-partition + re-solve, bypassing the dirty-flag
/// dance. Used by rotation so that a facing change is always reflected in
/// the equation on the same frame. Safe to call outside Update.
/// </summary>
public void ForceSolve()
{
    var active = GetValidBallsForSolver();
    if (active.Count == 0) return;

    _proposals = Repartition(active);
    _lastStructuralVersion = MathEquationBuilder.CurrentStructuralVersion;
    _lastContentVersion = -1;   // force anyBallChanged true next Update
    _dirty = false;

    RunSolve(repartition: true, contentChanged: true);

    // Clear any flags RunSolve itself may have set so we don't double-solve.
    MathEquationBuilder.ClearConnectionDirty();
    MathEquationBuilder.ClearContentDirty();

    // Re-sync the version sum so the next Update does not see the bumps
    // RunSolve's FillAndColorCluster may have done.
    long sum = 0;
    foreach (var b in AllBalls())
        if (b != null) sum += b.ChangeVersion;
    _lastContentVersion = sum;
}

    private void RunSolve(bool repartition, bool contentChanged)
    {
        var active = GetValidBallsForSolver();

        // Phase 0: refresh the per-cluster grouping if structure changed.
        if (repartition || _proposals.Count == 0 || !ProposalsMatchBoard(active))
            _proposals = Repartition(active);

        // Reset derived solver state before rebuilding this frame's equations.
        // This prevents old classifications and tints surviving after content changes.
        foreach (var b in active)
        {
            if (b == null) continue;
            b.ClearVariableCandidates();
            b.ClearVariableClassification();
            b.ClearResolvedVariable();
            b.SetSolveTint(BallAppearance.SolveTint.None);
            b.SetAmbiguousOperand(false);
        }

        // Phase A + B: iterative substitution walk. Propose, reconcile,
        // repeat until no variables change. This lets chains like
        //   4+4=x  ->  x+z=4  ->  z+w=...
        // resolve in a single frame.
        const int MaxSubstitutionPasses = 4;
        for (int pass = 0; pass < MaxSubstitutionPasses; pass++)
        {
            // Phase A: propose roots on every cluster.
            foreach (var p in _proposals)
            {
                var fresh = MathEquationBuilder.ProposeCluster(Board, p.clusterBalls);
                p.equations = fresh.equations;
                p.ambiguousBalls = fresh.ambiguousBalls;
                p.connectedPairs = fresh.connectedPairs;
                // Copy the whole bracket tree so FinalizeCluster and the
                // diagnostic see the same structure ProposeCluster built.
                p.bracketChildren = fresh.bracketChildren;
                p.bracketFragments = fresh.bracketFragments;
                p.bracketLevel = fresh.bracketLevel;
                p.bracketCells = fresh.bracketCells;
                p.bracketResolvedLocally = fresh.bracketResolvedLocally;
                p.bracketLocalFailed = fresh.bracketLocalFailed;
            }

            // Phase B: reconcile variables board-wide.
            var changedVariables = VariableSolver.Solve(Board, active);
            if (changedVariables.Count == 0) break;
        }

        // Phase C-1: clear stale solver outputs BEFORE finalize so the blank
        // solver sees true blanks, not last frame's solutions. This is what
        // makes rotation-triggered re-solves produce the correct value
        // instead of re-emitting the previous geometry's answer.
        foreach (var b in active)
            if (b != null && b.IsSolverOutput && !b.IsLocked)
                b.ClearSolverOutput();

        // Phase C: finalize blanks and equation states on every cluster,
        // now that variables are committed.
        var aggregate = new MathEquationBuilder.BuildResult();
        foreach (var p in _proposals)
        {
            var result = MathEquationBuilder.FinalizeCluster(p);
            aggregate.equations.AddRange(result.equations);
            aggregate.allAmbiguousBalls.UnionWith(result.allAmbiguousBalls);
            aggregate.connectedPairs.AddRange(result.connectedPairs);
            aggregate.filledBalls.UnionWith(result.filledBalls);
        }

        // Out/Out violations are structural, not connection-level, so they
        // are detected here rather than inside GridConnectionRules.
        // Any two 4-adjacent balls that present Out to each other go red.
        BallSyntaxChecker.MarkOutOutViolations(Board, active, aggregate.allAmbiguousBalls);

                // Reset visual state
        foreach (var b in active)
        {
            if (b == null) continue;
            b.SetEquationState(0);
            b.SetAmbiguousOperand(false);
        }
        foreach (var b in aggregate.allAmbiguousBalls)
            if (b != null) b.SetAmbiguousOperand(true);



        // Apply per-equation state
        foreach (var eq in aggregate.equations)
        {
            foreach (var b in eq.ambiguousBalls)
                if (b != null) b.SetAmbiguousOperand(true);
            if (eq.equalsBall != null)
                eq.equalsBall.SetEquationState(eq.equationState);
        }

        // Refresh every ball so per-ball tint takes effect this frame.
        foreach (var b in active)
            if (b != null) b.RefreshDisplay();

        // Stage 3.4: paint innermost-failed bracket groups red.
                // Stage 3.4: paint innermost-failed bracket groups red.
        UpdateBracketErrorPaints(aggregate);


        CurrentEquations = aggregate.equations;
        Solved?.Invoke(aggregate);
    }

    /// <summary>
    /// Stage 3.4: paint innermost-failed bracket groups red.
    ///
    /// Under Model B, bracket groups never decide their own color — the
    /// top-level pass does. A group paints red iff one of its cells ended
    /// up in aggregate.allAmbiguousBalls. Only the deepest group that
    /// contains that cell is painted; outer groups stay neutral.
    /// </summary>
    private void UpdateBracketErrorPaints(MathEquationBuilder.BuildResult aggregate)
    {
        var renderer = GetComponent<GridBracketRenderer>();
        if (renderer == null) return;
        if (aggregate == null) return;

        // cell -> deepest bracket level that contains it.
        var cellToDeepestLevel = new Dictionary<Vector2Int, int>();
        foreach (var (level, cells) in aggregate.bracketGroups)
        {
            if (cells == null) continue;
            foreach (var c in cells)
            {
                if (!cellToDeepestLevel.TryGetValue(c, out int cur) || level > cur)
                    cellToDeepestLevel[c] = level;
            }
        }

        // A cell paints red iff it belongs to a bracket group AND that
        // group's footprint contains an ambiguous ball whose deepest
        // containing group is at that level.
        var redCells = new HashSet<Vector2Int>();
        foreach (var ball in aggregate.allAmbiguousBalls)
        {
            if (ball == null) continue;
            var gb = ball.GetComponent<GridBall>();
            if (gb == null || gb.Board == null) continue;
            var cellN = gb.Board.CellOf(ball);
            if (cellN == null) continue;
            if (!cellToDeepestLevel.TryGetValue(cellN.Value, out int level))
                continue;

            foreach (var (lvl, cells) in aggregate.bracketGroups)
            {
                if (lvl != level) continue;
                if (cells == null || !cells.Contains(cellN.Value)) continue;
                foreach (var c in cells) redCells.Add(c);
            }
        }

        // B1: bracket groups that folded their local equation to a
        // disagreeing numeric pair paint red on their whole footprint.
        if (aggregate.failedLocalBracketGroups != null)
        {
            foreach (var cells in aggregate.failedLocalBracketGroups)
            {
                if (cells == null) continue;
                foreach (var c in cells) redCells.Add(c);
            }
        }


        foreach (var cell in _previouslyRedCells)
            if (!redCells.Contains(cell))
                renderer.SetError(cell, false);
        foreach (var cell in redCells)
            renderer.SetError(cell, true);

        _previouslyRedCells = redCells;
    }

    private HashSet<Vector2Int> _previouslyRedCells = new();


        private List<MathEquationBuilder.ClusterProposal> Repartition(List<BallNumber> active)
    {
        var fresh = MathEquationBuilder.PartitionClusters(Board, active);
        var result = new List<MathEquationBuilder.ClusterProposal>(fresh.Count);
        foreach (var clusterBalls in fresh)
            result.Add(new MathEquationBuilder.ClusterProposal { clusterBalls = clusterBalls });
        return result;
    }

        private bool ProposalsMatchBoard(List<BallNumber> active)
    {
        var flat = new HashSet<BallNumber>();
        foreach (var p in _proposals)
        {
            if (p.clusterBalls == null) return false;
            foreach (var b in p.clusterBalls) flat.Add(b);
        }
        if (flat.Count != active.Count) return false;
        foreach (var b in active)
            if (!flat.Contains(b)) return false;
        return true;
    }

  
}