using UnityEngine;

/// <summary>
/// Manages the "post-drop rotation" and "edge click rotation" gestures
/// for a grid triangle.
///
/// Post-drop rotation: after a triangle is placed in a cell, its tip
/// follows the cursor while the cursor is still inside that cell. When
/// the cursor leaves the cell, the facing locks in.
///
/// Edge click: single click (no drag) near one of the cell's four edges
/// snaps the tip to face that direction.
///
/// Re-picking up the triangle clears any pending state.
/// </summary>
[RequireComponent(typeof(DirectionalOperator))]
[RequireComponent(typeof(GridBall))]
public class GridTriangleRotation : MonoBehaviour
{
    private DirectionalOperator _dop;
    private GridBall _gridBall;

    private bool _pending;
    private Camera _camera;
    private Vector2Int _pendingCell;
    private GridBoardManager _pendingBoard;
    private MiniBoardWindow _pendingMiniWindow;   // null for main board
    private bool _hasEnteredCell;

    private void Awake()
    {
        _dop      = GetComponent<DirectionalOperator>();
        _gridBall = GetComponent<GridBall>();
    }

    /// <summary>
    /// Called when this triangle has just been placed in 'cell' on 'board'.
    /// Starts the follow-cursor rotation. Locks when the cursor leaves the
    /// cell (main board) or leaves the mini board UI panel.
    /// </summary>
    public void BeginPending(
        GridBoardManager board,
        Vector2Int cell,
        Camera camera,
        MiniBoardWindow miniWindow = null)
    {
        var bn = GetComponent<BallNumber>();
        if (!BallSides.CanRotate(bn)) return;
        if (board == null || camera == null) return;
        _pendingBoard = board;
        _pendingCell  = cell;
        _camera       = camera;
        _pendingMiniWindow = miniWindow;
        _pending      = true;
        _hasEnteredCell = false;
    }

    /// <summary>Called when the triangle is picked up again.</summary>
    public void CancelPending()
    {
        _pending = false;
        _pendingBoard = null;
        _camera = null;
        _pendingMiniWindow = null;
        _hasEnteredCell = false;
    }

    /// <summary>
    /// Called by GridDragController on a click-without-drag release.
    /// Determines which edge of the cell the click is closest to and
    /// points the tip that way.
    /// </summary>
    public void HandleEdgeClick(Vector3 clickWorldPos)
{
    if (_gridBall == null || _gridBall.Board == null) return;
    if (_dop == null) return;
    var bn = GetComponent<BallNumber>();
    if (!BallSides.CanRotate(bn)) return;

    // While the post-drop follow is still active, a click means "lock in
    // now, at whatever facing the tip currently points." Do not rotate.
    if (_pending)
    {
        _pending = false;

        // Force the solver to commit the just-locked facing.
        MathEquationBuilder.MarkConnectionsChanged();
        if (bn != null) bn.BumpChangeVersionForRotation();
        return;
    }

    // Otherwise, edge-click rotates as before.
    Vector3 cellCenter = _gridBall.Board.CellToWorld(_gridBall.Cell);
    Vector2 offset = (Vector2)(clickWorldPos - cellCenter);

    if (Mathf.Abs(offset.x) > Mathf.Abs(offset.y))
    {
        _dop.SetFacing(offset.x > 0f
            ? DirectionalOperator.Facing.East
            : DirectionalOperator.Facing.West);
    }
    else
    {
        _dop.SetFacing(offset.y > 0f
            ? DirectionalOperator.Facing.North
            : DirectionalOperator.Facing.South);
    }
}

    // ----------------------------------------------------------------
    // Per-frame follow logic
    // ----------------------------------------------------------------

    private void Update()
    {
        if (!_pending) return;
        if (_gridBall == null || _gridBall.Board == null) { _pending = false; return; }
        if (_camera == null) { _pending = false; return; }

        // The triangle must still be sitting at the cell we expect.
        if (_gridBall.Board != _pendingBoard || _gridBall.Cell != _pendingCell)
        {
            _pending = false;
            return;
        }

        // If the triangle is on the mini board, the cursor leaving the mini
        // board's UI panel ends the pending state.
        if (_pendingMiniWindow != null && _pendingMiniWindow.UiRect != null)
        {
            if (!RectTransformUtility.RectangleContainsScreenPoint(
                    _pendingMiniWindow.UiRect, Input.mousePosition, null))
            {
                _pending = false;
                return;
            }
        }

        // Convert screen → world correctly, using the mini board's custom
        // mapping when applicable. ScreenToWorldPoint on the mini camera is
        // wrong because it renders to a 512×512 RenderTexture.
        Vector3 cursorWorld = _pendingMiniWindow != null
            ? _pendingMiniWindow.ScreenToWorldPoint(Input.mousePosition)
            : _camera.ScreenToWorldPoint(Input.mousePosition);
        cursorWorld.z = 0f;

        Vector2Int cursorCell = _pendingBoard.WorldToCell(cursorWorld);

        // Phase 1: wait for the cursor to actually enter the cell.
        if (!_hasEnteredCell)
        {
            if (cursorCell == _pendingCell) _hasEnteredCell = true;
            return;
        }

        // Phase 2: if it leaves after entering, lock.
        if (cursorCell != _pendingCell)
        {
            _pending = false;
            return;
        }

        // Phase 3: rotate toward the cursor.
        Vector3 cellCenter = _pendingBoard.CellToWorld(_pendingCell);
        Vector2 offset = (Vector2)(cursorWorld - cellCenter);

        if (offset.sqrMagnitude < 0.01f) return;

        if (Mathf.Abs(offset.x) > Mathf.Abs(offset.y))
        {
            _dop.SetFacing(offset.x > 0f
                ? DirectionalOperator.Facing.East
                : DirectionalOperator.Facing.West);
        }
        else
        {
            _dop.SetFacing(offset.y > 0f
                ? DirectionalOperator.Facing.North
                : DirectionalOperator.Facing.South);
        }
    }

        public void BeginPending(
        GridBoardManager board,
        Vector2Int cell,
        Camera camera,
        MiniBoardWindow miniWindow = null,
        bool startInsideCell = false)
    {
        var bn = GetComponent<BallNumber>();
        if (!BallSides.CanRotate(bn)) return;
        if (board == null || camera == null) return;
        _pendingBoard = board;
        _pendingCell  = cell;
        _camera       = camera;
        _pendingMiniWindow = miniWindow;
        _pending      = true;
        _hasEnteredCell = startInsideCell;
    }
}