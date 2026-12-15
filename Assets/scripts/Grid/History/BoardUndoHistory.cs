using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Per-board undo/redo history. Snapshot-based: each step is a full copy of
/// the board's ball contents (cell, content, facing, bracket, locked flag,
/// solver-output flag). Small boards -> trivial memory cost.
///
/// Attach to the same GameObject as GridBoardManager. One instance per board.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(GridBoardManager))]
public class BoardUndoHistory : MonoBehaviour
{
    [Tooltip("Maximum number of undo steps kept per board.")]
    public int MaxSteps = 50;

    private GridBoardManager _board;
    private readonly List<Snapshot> _undo = new();
    private readonly List<Snapshot> _redo = new();

    // Guards against snapshotting during an undo/redo replay.
    private bool _replaying;

    // Prevents multiple snapshots for a single user action (e.g. a drag).
    private bool _snapshotPending;
    private Snapshot _pendingSnapshot;

    private sealed class Snapshot
    {
        public List<CellState> Cells = new();
    }

    private struct CellState
    {
        public Vector2Int cell;
        public string content;
        public DirectionalOperator.Facing facing;
        public bool hasFacing;
        public int bracketLevel;
        public bool locked;
        public bool solverOutput;
        public BallInputMode inputMode;
        public bool bagBall;
        public bool monsterBall;
        public string monsterKey;
        public string multiBallGroupId;
        public string multiBallMonsterKey;
        public Vector2Int multiBallOffset;
    }

    private void Awake()
    {
        _board = GetComponent<GridBoardManager>();
    }

    // ============================================================
    // Public API
    // ============================================================

    /// <summary>
    /// Capture the current board state as "the state to restore if the next
    /// user action is undone." Idempotent per action: if called twice before
    /// a Commit, the second call is a no-op. Call before mutating.
    /// </summary>
    public void BeginAction()
    {
        if (_replaying) return;
        if (_snapshotPending) return;

        _snapshotPending = true;
        _pendingSnapshot = Capture();
    }

    /// <summary>
    /// Commit the snapshot captured by BeginAction as a real undo step.
    /// Call after the mutation is complete. If no BeginAction happened,
    /// or nothing actually changed, this is a no-op.
    /// </summary>
    public void Commit()
    {
        if (_replaying) return;
        if (!_snapshotPending) return;

        var before = _pendingSnapshot;
        _pendingSnapshot = null;
        _snapshotPending = false;

        // If nothing changed, don't record a step.
        if (SnapshotsEqual(before, Capture())) return;

        _undo.Add(before);
        if (_undo.Count > MaxSteps) _undo.RemoveAt(0);
        _redo.Clear();
    }

    /// <summary>Abort a pending BeginAction without recording a step.</summary>
    public void Cancel()
    {
        _pendingSnapshot = null;
        _snapshotPending = false;
    }

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    public void Undo()
    {
        if (_undo.Count == 0) return;
        var prev = _undo[_undo.Count - 1];
        _undo.RemoveAt(_undo.Count - 1);

        _redo.Add(Capture());
        if (_redo.Count > MaxSteps) _redo.RemoveAt(0);

        Replay(prev);
    }

    public void Redo()
    {
        if (_redo.Count == 0) return;
        var next = _redo[_redo.Count - 1];
        _redo.RemoveAt(_redo.Count - 1);

        _undo.Add(Capture());
        if (_undo.Count > MaxSteps) _undo.RemoveAt(0);

        Replay(next);
    }

    // ============================================================
    // Capture / replay
    // ============================================================

    private Snapshot Capture()
    {
        var snap = new Snapshot();
        foreach (var kv in _board.Board.AllCells)
        {
            var cell = kv.Key;
            var ball = kv.Value;
            if (ball == null) continue;

            string content = ball.GetMathContent();
            if (string.IsNullOrEmpty(content) && ball.IsSolverOutput)
                content = ball.GetSolverOutputContent();

            var dop = ball.GetComponent<DirectionalOperator>();
            bool hasFacing = dop != null && BallSides.CanRotate(ball);
            var bagMarker = ball.GetComponent<BagBallMarker>();
            var monsterMarker = ball.GetComponent<MonsterBall>();
            var multiPart = ball.GetComponent<MultiBallMonsterPart>();

            snap.Cells.Add(new CellState
            {
                cell = cell,
                content = content ?? string.Empty,
                facing = hasFacing ? dop.FacingDirection : DirectionalOperator.Facing.North,
                hasFacing = hasFacing,
                bracketLevel = _board.GetBracketLevel(cell),
                locked = ball.IsLocked,
                solverOutput = ball.IsSolverOutput,
                inputMode = ball.InputMode,
                bagBall = bagMarker != null,
                monsterBall = monsterMarker != null,
                monsterKey = monsterMarker != null ? monsterMarker.MonsterKey : string.Empty,
                multiBallGroupId = multiPart != null ? multiPart.GroupId : string.Empty,
                multiBallMonsterKey = multiPart != null ? multiPart.MonsterKey : string.Empty,
                multiBallOffset = multiPart != null ? multiPart.RelativeOffset : Vector2Int.zero,
            });
        }
        return snap;
    }

    private void Replay(Snapshot snap)
    {
        _replaying = true;
        try
        {
            // Wipe board (including brackets).
            var existing = new List<Vector2Int>();
            foreach (var kv in _board.Board.AllCells) existing.Add(kv.Key);
            foreach (var cell in existing)
            {
                var ball = _board.GetOrNull(cell);
                if (ball == null) continue;
                _board.ClearBracket(cell);
                _board.Remove(cell);
                if (ball.gameObject != null) Destroy(ball.gameObject);
            }

            // Rebuild from the snapshot.
            Transform parent = transform.parent != null ? transform.parent : transform;
            var dc = GridDragController.InstanceOrNull;
            int layerIndex = 0;
            if (dc != null && dc.Boards != null)
            {
                foreach (var ctx in dc.Boards)
                {
                    if (ctx.Board == _board) { layerIndex = ctx.LayerIndex; break; }
                }
            }

            foreach (var cs in snap.Cells)
            {
                if (_board.IsOccupied(cs.cell)) continue;

                var go = GridBallFactory.SpawnBall(
                    _board, cs.cell, cs.content, false, parent, layerIndex);
                if (go == null) continue;

                var pendingRotation = go.GetComponent<GridTriangleRotation>();
                if (pendingRotation != null) pendingRotation.CancelPending();

                if (cs.bagBall && go.GetComponent<BagBallMarker>() == null)
                    go.AddComponent<BagBallMarker>();

                if (cs.monsterBall)
                {
                    var monster = go.GetComponent<MonsterBall>();
                    if (monster == null) monster = go.AddComponent<MonsterBall>();
                    monster.SetMonsterKey(cs.monsterKey);
                }

                if (!string.IsNullOrEmpty(cs.multiBallGroupId))
                {
                    var part = go.GetComponent<MultiBallMonsterPart>();
                    if (part == null) part = go.AddComponent<MultiBallMonsterPart>();
                    part.Initialize(cs.multiBallGroupId, cs.multiBallMonsterKey, cs.multiBallOffset);
                }

                var bn = go.GetComponent<BallNumber>();
                if (bn != null)
                {
                    bn.SetInputMode(cs.inputMode);
                    bn.RefreshDisplay();
                    if (!string.IsNullOrEmpty(cs.content))
                    {
                        bn.ApplyTextInput(cs.content, false);
                        bn.RefreshDisplay();
                    }
                    if (cs.solverOutput)
                    {
                        bn.SetSolverOutput(cs.content);
                    }
                    if (cs.locked)
                    {
                        bn.SetLockedRaw(true);
                        bn.RefreshDisplay();
                    }
                }

                if (cs.hasFacing)
                {
                    var dop = go.GetComponent<DirectionalOperator>();
                    if (dop != null) dop.SetFacing(cs.facing);
                }

                if (cs.bracketLevel > 0)
                    _board.SetBracketLevel(cs.cell, cs.bracketLevel);
            }
        }
        finally
        {
            _replaying = false;
        }
    }

    private static bool SnapshotsEqual(Snapshot a, Snapshot b)
    {
        if (a.Cells.Count != b.Cells.Count) return false;
        // Order-insensitive compare by cell.
        var mapA = new Dictionary<Vector2Int, CellState>();
        foreach (var cs in a.Cells) mapA[cs.cell] = cs;
        foreach (var cs in b.Cells)
        {
            if (!mapA.TryGetValue(cs.cell, out var other)) return false;
            if (other.content != cs.content) return false;
            if (other.bracketLevel != cs.bracketLevel) return false;
            if (other.locked != cs.locked) return false;
            if (other.hasFacing != cs.hasFacing) return false;
            if (cs.hasFacing && other.facing != cs.facing) return false;
            if (other.bagBall != cs.bagBall || other.monsterBall != cs.monsterBall) return false;
            if (other.monsterKey != cs.monsterKey) return false;
            if (other.multiBallGroupId != cs.multiBallGroupId ||
                other.multiBallMonsterKey != cs.multiBallMonsterKey ||
                other.multiBallOffset != cs.multiBallOffset) return false;
        }
        return true;
    }
}