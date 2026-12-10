using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class SquareOperator : MonoBehaviour
{
    private const int TicksPerSecond          = 10;
    private const int DefaultAttemptsPerSec   = 1;
    private const int MaxAttemptsPerSec       = 10;
    private const int PushCapacity            = 8;
    private const int RocketReach             = 8;

    private enum OpState { Idle, Pending }

    private BallNumber _ball;
    private GridBall _gridBall;

    // ---- State machine ----
    private OpState _state = OpState.Idle;
    private int     _pendingTicksLeft;
    private float   _nextTickTime;

    public bool IsActive { get; private set; }
    public bool IsOn     => _on;

    // Recomputed every tick.
    private int  _attemptsPerSecond = DefaultAttemptsPerSec;
    private bool _on                = true;
    private readonly List<Vector2Int> _activeDirs = new();
    private bool _hasAnyOverride;

    private bool _alwaysActive;   // locker only
    private bool _lockerOn = true;

    private void Awake()
    {
        _ball     = GetComponent<BallNumber>();
        _gridBall = GetComponent<GridBall>();
    }

    public static SquareOperator EnsureOn(BallNumber ball, string content)
    {
        if (ball == null) return null;
        var sq = ball.GetComponent<SquareOperator>();
        if (sq == null) sq = ball.gameObject.AddComponent<SquareOperator>();
        sq.enabled = true;
        sq.Refresh(content);
        return sq;
    }

    public bool Refresh(string content)
    {
        string norm = BallShapes.Normalize(content);
        bool alwaysActive = IsAlwaysActiveContent(norm);
        bool shouldBeActive = BallShapes.IsSquareContent(content);

        bool changed = IsActive != shouldBeActive || _alwaysActive != alwaysActive;
        IsActive = shouldBeActive;
        _alwaysActive = alwaysActive;

        if (IsActive)
        {
            _state = OpState.Idle;
            _pendingTicksLeft = 0;
            _nextTickTime = Time.time + (1f / TicksPerSecond);
            RecomputeOverrides();
        }
        return changed;
    }

    private static bool IsAlwaysActiveContent(string norm)
        => norm == "lock" || norm == "locker";

    // ------------------------------------------------------------------
    // Per-frame state machine
    // ------------------------------------------------------------------

    private void Update()
    {
        if (!IsActive) return;
        if (_gridBall == null || !_gridBall.IsPlaced) return;
        if (PauseMenuDialog.IsOpen) return;
        if (BaseMenuUI.ShouldBlockSpawnerInput) return;

        var dc = GridDragController.InstanceOrNull;
        if (dc != null && (dc.IsDraggingBall || dc.IsDraggingRack)) return;

        // Advance one logical tick per 10 Hz frame.
        if (Time.time < _nextTickTime) return;
        _nextTickTime = Time.time + (1f / TicksPerSecond);

        RecomputeOverrides();

        // Locker is always-on, no Pending countdown.
        if (_alwaysActive)
        {
            DoLock(_gridBall.Board, _gridBall.Cell);   // symmetric: on/off
            return;
        }

        if (!_hasAnyOverride) return;
        if (!_on) return;

        var board = _gridBall.Board;
        if (board == null) return;

        string norm = BallShapes.Normalize(_ball.GetMathContent());
        Vector2Int center = _gridBall.Cell;
        int waitTicks = Mathf.Max(1, TicksPerSecond / Mathf.Max(1, _attemptsPerSecond));

        switch (_state)
        {
            case OpState.Idle:
                if (IsTriggerMet(norm, board, center))
                {
                    _state = OpState.Pending;
                    _pendingTicksLeft = waitTicks;
                }
                break;

            case OpState.Pending:
                // Abort if trigger went false mid-countdown.
                if (!IsTriggerMet(norm, board, center))
                {
                    _state = OpState.Idle;
                    _pendingTicksLeft = 0;
                    break;
                }

                _pendingTicksLeft--;
                if (_pendingTicksLeft <= 0)
                {
                    TryFire(norm, board, center);
                    _state = OpState.Idle;
                    _pendingTicksLeft = 0;
                }
                break;
        }
    }

    // ------------------------------------------------------------------
    // Triggers and firing dispatch
    // ------------------------------------------------------------------

    /// <summary>
    /// Returns true if the operator should enter (or stay in) Pending.
    /// All content-agnostic state-machine logic lives here; per-verb
    /// trigger conditions dispatch to small helpers below.
    /// </summary>
    private bool IsTriggerMet(string norm, GridBoardManager board, Vector2Int center)
    {
        switch (norm)
        {
            case "push":          return AnyEffectCellOccupied(board, center);
            case "pull":
            case "puller":        return AnyPullerTargetReady(board, center);
            case "rocket":
            case "rocketpush":    return AnyEffectCellOccupied(board, center);
            case "rocketpull":
            case "rocketpuller":  return AnyRocketPullTargetReady(board, center);
            case "create":        return AnyEffectCellEmpty(board, center);
            case "delete":
            case "deleter":       return AnyEffectCellDeletable(board, center);
            case "save":          return AnyEffectCellUnlocked(board, center);
            case "walk":
            case "walker":        return AnyWalkDestinationFree(board, center);
        }
        return false;
    }

    private void TryFire(string norm, GridBoardManager board, Vector2Int center)
    {
        switch (norm)
        {
            case "push":          DoPush(board, center);       break;
            case "pull":
            case "puller":        DoPull(board, center);       break;
            case "rocket":
            case "rocketpush":    DoRocketPush(board, center); break;
            case "rocketpull":
            case "rocketpuller":  DoRocketPull(board, center); break;
            case "create":        DoCreate(board, center);     break;
            case "delete":
            case "deleter":       DoDelete(board, center);     break;
            case "save":          DoSave(board, center);       break;
            case "walk":
            case "walker":        SquareOperatorWalkRules.ExecuteWalk(board, center); break;
        }
    }

    // ------------------------------------------------------------------
    // Trigger helpers
    // ------------------------------------------------------------------

    private bool AnyEffectCellOccupied(GridBoardManager board, Vector2Int center)
    {
        foreach (var d in _activeDirs)
            if (board.IsOccupied(center + 2 * d)) return true;
        return false;
    }

    private bool AnyEffectCellEmpty(GridBoardManager board, Vector2Int center)
    {
        foreach (var d in _activeDirs)
            if (!board.IsOccupied(center + 2 * d)) return true;
        return false;
    }

    private bool AnyEffectCellDeletable(GridBoardManager board, Vector2Int center)
    {
        foreach (var d in _activeDirs)
        {
            var nb = board.GetOrNull(center + 2 * d);
            if (nb == null) continue;
            if (nb.IsLocked) continue;
            if (IsImmovable(nb.GetMathContent())) continue;
            return true;
        }
        return false;
    }

    private bool AnyEffectCellUnlocked(GridBoardManager board, Vector2Int center)
    {
        foreach (var d in _activeDirs)
        {
            var nb = board.GetOrNull(center + 2 * d);
            if (nb == null) continue;
            if (nb.IsLocked) continue;
            if (IsImmovable(nb.GetMathContent())) continue;
            return true;
        }
        return false;
    }

    private bool AnyPullerTargetReady(GridBoardManager board, Vector2Int center)
    {
        foreach (var d in _activeDirs)
        {
            Vector2Int target = center + 2 * d;
            if (board.IsOccupied(target)) continue;
            Vector2Int source = center + 3 * d;
            if (!board.IsOccupied(source)) continue;
            var ball = board.GetOrNull(source);
            if (ball == null) continue;
            if (ball.IsLocked) continue;
            if (IsImmovable(ball.GetMathContent())) continue;
            return true;
        }
        return false;
    }

    private bool AnyRocketPullTargetReady(GridBoardManager board, Vector2Int center)
    {
        foreach (var d in _activeDirs)
        {
            Vector2Int target = center + 2 * d;
            if (board.IsOccupied(target)) continue;

            Vector2Int source = Vector2Int.zero;
            bool found = false;
            for (int step = 3; step <= RocketReach; step++)
            {
                Vector2Int cell = center + step * d;
                if (!board.IsOccupied(cell)) continue;
                source = cell;
                found = true;
                break;
            }
            if (!found) continue;

            var ball = board.GetOrNull(source);
            if (ball == null) continue;
            if (ball.IsLocked) continue;

            bool blocked = false;
            for (int step = 3; step <= RocketReach; step++)
            {
                Vector2Int cell = center + step * d;
                if (cell == source) break;
                if (IsImmovableAt(board, cell)) { blocked = true; break; }
            }
            if (blocked) continue;

            return true;
        }
        return false;
    }

    private bool AnyWalkDestinationFree(
        GridBoardManager board, Vector2Int center)
        => SquareOperatorWalkRules.HasFreeDestination(board, center);


    // ------------------------------------------------------------------
    // Verb implementations (unchanged behavior — called by TryFire)
    // ------------------------------------------------------------------

    private static Vector2Int Target(Vector2Int center, Vector2Int d) => center + d + d;

    private static bool IsImmovable(string content)
    {
        string t = BallShapes.Normalize(content);
        return t == "immovable" || t == "stop" || t == "pause";
    }

    private static bool IsImmovableAt(GridBoardManager board, Vector2Int cell)
    {
        var b = board.GetOrNull(cell);
        return b != null && IsImmovable(b.GetMathContent());
    }

    private void DoCreate(GridBoardManager board, Vector2Int center)
    {
        foreach (var d in _activeDirs)
        {
            Vector2Int cell = Target(center, d);
            if (board.IsOccupied(cell)) continue;
            GridBallFactory.SpawnBall(
                board, cell, "", false, transform.parent, _gridBall.gameObject.layer);
        }
    }

    private void DoDelete(GridBoardManager board, Vector2Int center)
    {
        foreach (var d in _activeDirs)
        {
            Vector2Int cell = Target(center, d);
            var ball = board.GetOrNull(cell);
            if (ball == null) continue;
            if (ball.IsLocked) continue;
            if (IsImmovable(ball.GetMathContent())) continue;

            board.ClearBracket(cell);
            board.Remove(cell);
            if (ball.gameObject != null) Object.Destroy(ball.gameObject);
        }
    }

    private void DoSave(GridBoardManager board, Vector2Int center)
    {
        foreach (var d in _activeDirs)
        {
            var nb = board.GetOrNull(Target(center, d));
            if (nb == null) continue;
            if (nb.IsLocked) continue;
            if (IsImmovable(nb.GetMathContent())) continue;
            nb.ToggleLock();
        }
    }

    private void DoPush(GridBoardManager board, Vector2Int center)
    {
        foreach (var d in _activeDirs)
            TryMoveRun(board, center, d);
    }

    private void DoPull(GridBoardManager board, Vector2Int center)
    {
        foreach (var d in _activeDirs)
            DoPuller(board, center, d);
    }


private static void TryMoveRun(
    GridBoardManager board, Vector2Int center, Vector2Int d)
{
    Vector2Int first = Target(center, d);
    if (!board.IsOccupied(first)) return;

    var run = new List<Vector2Int>();
    Vector2Int cur = first;

    while (board.IsOccupied(cur) && run.Count <= PushCapacity)
    {
        var ball = board.GetOrNull(cur);
        if (ball != null && IsImmovable(ball.GetMathContent()))
            break;

        run.Add(cur);
        cur += d;
    }

    if (run.Count == 0 || run.Count > PushCapacity)
        return;

    // Include the complete connected group of every ball in the run.
    var group = new HashSet<BallNumber>();

    foreach (var cell in run)
    {
        var ball = board.GetOrNull(cell);
        if (ball == null) continue;

        foreach (var member in LockedGroup.Collect(board, ball))
            group.Add(member);
    }

    LockedGroup.TryMoveGroup(
        board, new List<BallNumber>(group), d);
}


    
private void DoPuller(
    GridBoardManager board, Vector2Int center, Vector2Int d)
{
    Vector2Int target = center + 2 * d;
    if (board.IsOccupied(target)) return;

    Vector2Int source = center + 3 * d;
    var ball = board.GetOrNull(source);

    if (ball == null) return;
    if (ball.IsLockedByPlayer) return;
    if (IsImmovable(ball.GetMathContent())) return;

    var group = LockedGroup.Collect(board, ball);

    LockedGroup.TryMoveGroup(board, group, -d);
}


    private static void MoveOne(GridBoardManager board, Vector2Int from, Vector2Int to)
    {
        var ball = board.GetOrNull(from);
        if (ball == null) return;
        board.Remove(from);
        board.Place(to, ball);
        var gb = ball.GetComponent<GridBall>();
        if (gb != null) gb.SetPlacement(board, to);
        else ball.transform.position = board.CellToWorld(to);
    }

    private static List<BallNumber> CollectLockedGroupForRun(
        GridBoardManager board, List<Vector2Int> run)
    {
        foreach (var cell in run)
        {
            var b = board.GetOrNull(cell);
            if (b != null && b.IsLocked)
                return LockedGroup.Collect(board, b);
        }
        return new List<BallNumber>();
    }

    private void DoLock(GridBoardManager board, Vector2Int center)
{
    if (board == null) return;

    ApplyLockState(board, center, _lockerOn);

    foreach (var d in GridBoard.FourNeighbors)
    {
        var nbCell = center + d;
        var nb = board.GetOrNull(nbCell);

        if (nb == null) continue;

        // Immovable balls are ignored by LOCK.
        if (IsImmovable(nb.GetMathContent()))
            continue;

        ApplyLockState(board, nbCell, _lockerOn);
    }
}

    private void ApplyLockState(
    GridBoardManager board, Vector2Int cell, bool shouldLock)
{
    var ball = board.GetOrNull(cell);
    if (ball == null) return;

    ball.SetLockLockerSource(GetInstanceID(), shouldLock);
}

    
private void DoRocketPush(
    GridBoardManager board, Vector2Int center)
{
    foreach (var d in _activeDirs)
    {
        Vector2Int source = center + 2 * d;
        var ball = board.GetOrNull(source);

        if (ball == null) continue;
        if (ball.IsLockedByPlayer) continue;
        if (IsImmovable(ball.GetMathContent())) continue;

        Vector2Int lastEmpty = source;

        for (int step = 3; step <= RocketReach; step++)
        {
            Vector2Int cell = center + step * d;
            if (board.IsOccupied(cell)) break;
            lastEmpty = cell;
        }

        if (lastEmpty == source) continue;

        var group = LockedGroup.Collect(board, ball);

        LockedGroup.TryMoveGroup(
            board, group, lastEmpty - source);
    }
}



private void DoRocketPull(
    GridBoardManager board, Vector2Int center)
{
    foreach (var d in _activeDirs)
    {
        Vector2Int target = center + 2 * d;
        if (board.IsOccupied(target)) continue;

        Vector2Int source = Vector2Int.zero;
        bool found = false;

        for (int step = 3; step <= RocketReach; step++)
        {
            Vector2Int cell = center + step * d;

            if (!board.IsOccupied(cell)) continue;

            source = cell;
            found = true;
            break;
        }

        if (!found) continue;

        var ball = board.GetOrNull(source);
        if (ball == null) continue;
        if (ball.IsLockedByPlayer) continue;
        if (IsImmovable(ball.GetMathContent())) continue;

        bool blocked = false;

        for (int step = 3; step <= RocketReach; step++)
        {
            Vector2Int cell = center + step * d;
            if (cell == source) break;

            if (IsImmovableAt(board, cell))
            {
                blocked = true;
                break;
            }
        }

        if (blocked) continue;

        var group = LockedGroup.Collect(board, ball);

        LockedGroup.TryMoveGroup(
            board, group, target - source);
    }
}

    // ------------------------------------------------------------------
    // Override recomputation
    // ------------------------------------------------------------------

    private void RecomputeOverrides()
    {
        _activeDirs.Clear();
        _hasAnyOverride    = false;
        _attemptsPerSecond = DefaultAttemptsPerSec;
        _on                = true;

        if (_alwaysActive)
        {
            _lockerOn = true;
            var lockerBoard = _gridBall != null ? _gridBall.Board : null;
            if (lockerBoard == null) return;

            Vector2Int lockerCenter = _gridBall.Cell;
            var offSwitches = new List<BallNumber>();
            var onSwitches  = new List<BallNumber>();

            foreach (var d in GridBoard.FourNeighbors)
            {
                var nb = lockerBoard.GetOrNull(lockerCenter + d);
                if (nb == null) continue;
                if (!DirectionalTransferRules.IsPipeContent(nb)) continue;
                var dop = nb.GetComponent<DirectionalOperator>();
                if (dop == null || !dop.IsActive) continue;

                // Role-B: pipe points INTO lock. Switch cell is 2 hops out
                // on the pipe's base side.
                if (dop.TipDirection == -d && dop.BaseDirection == d)
                {
                    Vector2Int flatCell = lockerCenter + d + dop.BaseDirection;
                    var flat = lockerBoard.GetOrNull(flatCell);
                    if (flat == null) continue;

                    string flatContent = BallShapes.Normalize(flat.GetMathContent());
                    if (flatContent == "off")     offSwitches.Add(nb);
                    else if (flatContent == "on") onSwitches.Add(nb);
                    continue;
                }

                // Role-A: pipe points AWAY from lock. Its tip is the source
                // cell, and the cell beyond its tip (2 hops out on the tip
                // side) is the switch source.
                if (dop.BaseDirection == -d && dop.TipDirection == d)
                {
                    Vector2Int flatCell = lockerCenter + d + dop.TipDirection;
                    var flat = lockerBoard.GetOrNull(flatCell);
                    if (flat == null) continue;

                    string flatContent = BallShapes.Normalize(flat.GetMathContent());
                    if (flatContent == "off")     offSwitches.Add(nb);
                    else if (flatContent == "on") onSwitches.Add(nb);
                }
            }

            if (offSwitches.Count + onSwitches.Count >= 2)
            {
                foreach (var t in offSwitches) t.SetAmbiguousOperand(true);
                foreach (var t in onSwitches)  t.SetAmbiguousOperand(true);
                _lockerOn = true;
            }
            else if (offSwitches.Count == 1) _lockerOn = false;
            else                              _lockerOn = true;
            return;
        }

        var board = _gridBall != null ? _gridBall.Board : null;
        if (board == null) return;
        Vector2Int center = _gridBall.Cell;

        var speedTriangles  = new List<(BallNumber tri, int attempts)>();
        var switchTriangles = new List<(BallNumber tri, bool wantsOn)>();

        foreach (var d in GridBoard.FourNeighbors)
        {
            var nb = board.GetOrNull(center + d);
            if (nb == null) continue;
            if (!DirectionalTransferRules.IsPipeContent(nb)) continue;
            var dop = nb.GetComponent<DirectionalOperator>();
            if (dop == null || !dop.IsActive) continue;

            if (dop.BaseDirection == -d && dop.TipDirection == d)
            {
                _activeDirs.Add(d);
                _hasAnyOverride = true;
                continue;
            }

            if (dop.TipDirection == -d && dop.BaseDirection == d)
            {
                Vector2Int flatCell = center + d + dop.BaseDirection;
                var flat = board.GetOrNull(flatCell);
                if (flat == null) continue;

                string flatContent = BallShapes.Normalize(flat.GetMathContent());
                if (flatContent == "on" || flatContent == "off")
                {
                    switchTriangles.Add((nb, flatContent == "on"));
                    continue;
                }
                if (double.TryParse(
                        flatContent,
                        System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture,
                        out double n))
                {
                    int attempts = Mathf.Clamp(
                        Mathf.RoundToInt((float)n),
                        DefaultAttemptsPerSec,
                        MaxAttemptsPerSec);
                    speedTriangles.Add((nb, attempts));
                }
            }
        }

        if (speedTriangles.Count >= 2)
        {
            foreach (var t in speedTriangles) t.tri.SetAmbiguousOperand(true);
            _attemptsPerSecond = DefaultAttemptsPerSec;
        }
        else if (speedTriangles.Count == 1)
        {
            _attemptsPerSecond = speedTriangles[0].attempts;
        }

        if (switchTriangles.Count >= 2)
        {
            foreach (var t in switchTriangles) t.tri.SetAmbiguousOperand(true);
            _on = true;
        }
        else if (switchTriangles.Count == 1)
        {
            _on = switchTriangles[0].wantsOn;
        }
    }
    public bool CreatesConnectionTo(
        GridBoardManager board, Vector2Int otherCell)
    {
        if (!IsActive || board == null || _gridBall == null)
            return false;

        if (!_gridBall.IsPlaced || _gridBall.Board != board)
            return false;

        Vector2Int center = _gridBall.Cell;

        if (_alwaysActive)
        {
            if (!_lockerOn)
                return false;

            if (Mathf.Abs(otherCell.x - center.x) +
                Mathf.Abs(otherCell.y - center.y) != 1)
                return false;

            var neighbour = board.GetOrNull(otherCell);
            return neighbour != null &&
                   !IsImmovable(neighbour.GetMathContent());
        }

        string norm = BallShapes.Normalize(_ball.GetMathContent());
        if (norm == "walk" || norm == "walker")
            return SquareOperatorWalkRules.ConnectsTo(
                board, center, otherCell, _on);

        return false;
    }

    public static bool TryGetWalkPipe(
        GridBoardManager board,
        Vector2Int center,
        out Vector2Int direction,
        out BallNumber pipe)
        => SquareOperatorWalkRules.TryGetWalkPipe(
            board, center, out direction, out pipe);

}