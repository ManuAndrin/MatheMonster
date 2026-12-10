using UnityEngine;

[DisallowMultipleComponent]
public sealed class CopyOperator : MonoBehaviour
{
    private const int TicksPerSecond        = 10;
    private const int DefaultAttemptsPerSec = 10;
    private const int MaxAttemptsPerSec     = 10;

    private enum OpState { Idle, Pending }

    private BallNumber _ball;
    private GridBall _gridBall;
    private DirectionalOperator _dop;

    private OpState _state = OpState.Idle;
    private int     _pendingTicksLeft;
    private float   _nextTickTime;

    private void Awake()
    {
        _ball     = GetComponent<BallNumber>();
        _gridBall = GetComponent<GridBall>();
        _dop      = GetComponent<DirectionalOperator>();
    }

    public static CopyOperator EnsureOn(BallNumber ball)
    {
        if (ball == null) return null;
        var c = ball.GetComponent<CopyOperator>();
        if (c == null) c = ball.gameObject.AddComponent<CopyOperator>();
        c.enabled = true;
        return c;
    }

    private void Update()
    {
        if (_ball == null || _gridBall == null || _dop == null) return;
        if (!_gridBall.IsPlaced) return;
        if (PauseMenuDialog.IsOpen) return;
        if (BaseMenuUI.ShouldBlockSpawnerInput) return;

        var dc = GridDragController.InstanceOrNull;
        if (dc != null && (dc.IsDraggingBall || dc.IsDraggingRack)) return;

        if (!DirectionalTransferRules.IsCopyContent(_ball)) return;
        if (!_dop.IsActive) return;

        var board = _gridBall.Board;
        if (board == null) return;

        if (Time.time < _nextTickTime) return;
        _nextTickTime = Time.time + (1f / TicksPerSecond);

        Vector2Int srcCell  = _gridBall.Cell;
        Vector2Int tipCell  = srcCell + _dop.TipDirection;
        Vector2Int baseCell = srcCell + _dop.BaseDirection;

        if (!DirectionalTransferRules.IsPipeAxisClear(board.Board, srcCell, baseCell))
        {
            _state = OpState.Idle;
            return;
        }

        int attemptsPerSec = DefaultAttemptsPerSec;
        bool on = true;
        ReadOverrides(board, baseCell, ref attemptsPerSec, ref on);

        if (!on)
        {
            _state = OpState.Idle;
            return;
        }

        int waitTicks = Mathf.Max(1, TicksPerSecond / Mathf.Max(1, attemptsPerSec));

        switch (_state)
        {
            case OpState.Idle:
                if (CanCopy(board, baseCell, tipCell))
                {
                    _state = OpState.Pending;
                    _pendingTicksLeft = waitTicks;
                }
                break;

            case OpState.Pending:
                if (!CanCopy(board, baseCell, tipCell))
                {
                    _state = OpState.Idle;
                    _pendingTicksLeft = 0;
                    break;
                }
                _pendingTicksLeft--;
                if (_pendingTicksLeft <= 0)
                {
                    DoCopy(board, baseCell, tipCell);
                    _state = OpState.Idle;
                    _pendingTicksLeft = 0;
                }
                break;
        }
    }

    
private void ReadOverrides(
    GridBoardManager board, Vector2Int baseCell,
    ref int attemptsPerSec, ref bool on)
{
    bool sawOff = false;
    bool sawOn = false;

    // --------------------------------------------------
    // 1. Existing input-side pipe: OFF / ON / speed
    // --------------------------------------------------
    var baseBall = board.GetOrNull(baseCell);

    if (baseBall != null &&
        DirectionalTransferRules.IsPipeContent(baseBall))
    {
        var bdop = baseBall.GetComponent<DirectionalOperator>();

        if (bdop != null && bdop.IsActive)
        {
            Vector2Int flatCell = baseCell + bdop.BaseDirection;
            var flat = board.GetOrNull(flatCell);

            if (flat != null)
            {
                string flatContent =
                    BallShapes.Normalize(flat.GetMathContent());

                if (flatContent == "off")
                    sawOff = true;
                else if (flatContent == "on")
                    sawOn = true;
                else if (double.TryParse(
                    flatContent,
                    System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out double n))
                {
                    attemptsPerSec = Mathf.Clamp(
                        Mathf.RoundToInt((float)n),
                        1,
                        MaxAttemptsPerSec);
                }
            }
        }
    }

    // --------------------------------------------------
    // 2. Lateral control pipes
    // Only the two sides perpendicular to copy direction.
    // --------------------------------------------------
    Vector2Int center = _gridBall.Cell;

    Vector2Int sideA = new Vector2Int(
        -_dop.TipDirection.y,
         _dop.TipDirection.x);

    Vector2Int sideB = -sideA;

    CheckLateralSwitch(board, center, sideA, ref sawOff, ref sawOn);
    CheckLateralSwitch(board, center, sideB, ref sawOff, ref sawOn);

    // --------------------------------------------------
    // 3. Apply switch priority
    // OFF wins if both OFF and ON are present.
    // --------------------------------------------------
    if (sawOff)
        on = false;
    else if (sawOn)
        on = true;
}

private void CheckLateralSwitch(
    GridBoardManager board,
    Vector2Int center,
    Vector2Int sideDirection,
    ref bool sawOff,
    ref bool sawOn)
{
    Vector2Int pipeCell = center + sideDirection;

    var pipe = board.GetOrNull(pipeCell);
    if (pipe == null) return;

    if (!DirectionalTransferRules.IsPipeContent(pipe))
        return;

    var pipeDop = pipe.GetComponent<DirectionalOperator>();
    if (pipeDop == null || !pipeDop.IsActive) return;

    // The pipe must point INTO the copy ball.
    if (pipeDop.TipDirection != -sideDirection) return;

    // Read the switch behind the pipe.
    Vector2Int switchCell = pipeCell + pipeDop.BaseDirection;
    var switchBall = board.GetOrNull(switchCell);
    if (switchBall == null) return;

    string content = BallShapes.Normalize(switchBall.GetMathContent());

    if (content == "off")
        sawOff = true;
    else if (content == "on")
        sawOn = true;
}


    private bool CanCopy(
        GridBoardManager board, Vector2Int baseCell, Vector2Int tipCell)
    {
        var source = board.GetOrNull(baseCell);
        if (source == null) return false;

        bool hasContent =
            !string.IsNullOrEmpty(source.GetRawDisplayedKey())
            || (source.InputMode == BallInputMode.Algebra && source.NumberValue != 0);
        if (!hasContent) return false;

        var target = board.GetOrNull(tipCell);
        if (!DirectionalTransferRules.IsEmptyBall(target)) return false;

        return true;
    }

    private void DoCopy(
        GridBoardManager board, Vector2Int baseCell, Vector2Int tipCell)
    {
        var source = board.GetOrNull(baseCell);
        var target = board.GetOrNull(tipCell);
        if (source == null || target == null) return;

        DirectionalOperator.Facing? sourceFacing = null;
        var srcDop = source.GetComponent<DirectionalOperator>();
        if (srcDop != null && srcDop.IsActive)
            sourceFacing = srcDop.FacingDirection;

        string payload = source.GetRawDisplayedKey();
        if (string.IsNullOrEmpty(payload)
            && source.InputMode == BallInputMode.Algebra
            && source.NumberValue != 0)
        {
            payload = source.NumberValue.ToString(
                System.Globalization.CultureInfo.InvariantCulture);
        }
        if (string.IsNullOrEmpty(payload)) return;

        target.ApplyTextInput(payload, false);

        if (sourceFacing.HasValue)
        {
            var tgtDop = target.GetComponent<DirectionalOperator>();
            if (tgtDop != null && tgtDop.IsActive)
                tgtDop.SetFacing(sourceFacing.Value);
        }
    }
}