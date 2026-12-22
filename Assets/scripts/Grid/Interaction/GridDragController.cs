using System.Collections.Generic;
using UnityEngine;

public class GridDragController : MonoBehaviour
{
    [System.Serializable]
    public class BoardContext
    {
        public string Name;
        public GridBoardManager Board;
        public Camera Camera;
        public RectTransform UiRect;
        public int LayerIndex;
    }

    [Tooltip("All boards the player can interact with.")]
    public BoardContext[] Boards;

    [Tooltip("Pixels the mouse must move before a click becomes a drag.")]
    public float ClickVsDragThreshold = 4f;

    [Tooltip("Optional cell highlighter shown during drag.")]
    public GridCellHighlighter Highlighter;

        [Tooltip("Regular bag button — dropping a BagBallMarker here returns it.")]
    public BagButton RegularBagButtonRef;

    [Tooltip("Monster bag button — dropping a MonsterBall here returns it.")]
    public BagButton MonsterBagButtonRef;

    // ---- Board drag state ----
    private GridBall _dragBall;
    private BallNumber _dragBallNumber;
    private Vector2Int _originCell;
    private GridBoardManager _originBoard;
    private Camera _originCamera;
    private Vector3 _grabOffsetScreen;
    private int _originalLayer;

    // ---- Click-vs-drag tracking ----
    private Vector3 _mouseDownScreen;
    private GridBall _pendingClickBall;
    private bool _isDragging;

    public bool HasPendingClick => _pendingClickBall != null;
    public bool IsDraggingBall => _isDragging;
    public bool IsDraggingRack => rackDragActions != null && rackDragActions.IsDragging;

    public bool IsPointerHeldByPiece =>
        _isDragging || IsDraggingRack || _pendingClickBall != null;

    /// <summary>
    /// Dev-mode only: when false, bag balls can be edited and deleted even
    /// in Play mode. When true (default), Play mode locks bag balls.
    /// </summary>
    public static bool LockBagBallsInPlay { get; private set; } = true;
    public static void SetLockBagBallsInPlay(bool value) => LockBagBallsInPlay = value;

    public static GridDragController InstanceOrNull { get; private set; }

    // ---- Group drag state ----
    private bool _groupDragPending;
    private GridBoardManager _groupBoard;
    private Vector2Int _groupGrabCell;
    private Vector2Int _groupAnchorCell;
    private List<(GridBall gb, BallNumber bn, Vector2Int cell)> _groupBalls = new();
    private bool _rigidMultiBallDrag;
    private GridBoardManager _groupOriginBoard;
    private int _groupOriginalLayer;
    private GridEditingActions editingActions;
    private GridPointerQueries pointerQueries;
    private GridRackDragActions rackDragActions;

    private GridEditingActions EditingActions =>
        editingActions ?? (editingActions = new GridEditingActions(this));

    private GridPointerQueries PointerQueries =>
        pointerQueries ?? (pointerQueries = new GridPointerQueries(this));

    private GridRackDragActions RackDragActions =>
        rackDragActions ?? (rackDragActions = new GridRackDragActions(this));

    internal GridBall DragBall
    {
        get => _dragBall;
        set => _dragBall = value;
    }

    internal BallNumber DragBallNumber
    {
        get => _dragBallNumber;
        set => _dragBallNumber = value;
    }

    internal GridBoardManager DragOriginBoard
    {
        get => _originBoard;
        set => _originBoard = value;
    }

    internal Camera DragOriginCamera
    {
        get => _originCamera;
        set => _originCamera = value;
    }

    internal int DragOriginalLayer
    {
        get => _originalLayer;
        set => _originalLayer = value;
    }

    internal Vector3 DragGrabOffsetScreen
    {
        get => _grabOffsetScreen;
        set => _grabOffsetScreen = value;
    }

    public void Initialize(BoardContext[] boards)
    {
        Boards = boards;
        InstanceOrNull = this;
    }

    private void Update()
    {
        if (BaseMenuUI.ShouldBlockSpawnerInput) return;
        if (PauseMenuDialog.IsOpen) return;
        if (LassoSelection.IsLassoActive) return;
        if (Boards == null || Boards.Length == 0) return;

        PlayModeMultiplayerClient multiplayer = PlayModeMultiplayerClient.Instance;
        bool multiplayerActive = multiplayer != null && multiplayer.IsSessionActive;
        if (multiplayerActive && !multiplayer.IsConnected)
            return;

        // Treat the calculator like the rack/mini-board UI: keyboard shortcuts
        // and fresh board interactions must not pass through to the main board.
        if (MiniBoardWindow.IsCalculatorBlockingBoardInput && !_isDragging && !IsDraggingRack)
            return;

        // Local undo history is not authoritative during a network match.
        // ---- Ctrl+Z / Ctrl+Y ----
        bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) ||
                    Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand);
        if (!multiplayerActive && ctrl && !_isDragging && !IsDraggingRack &&
            (Input.GetKeyDown(KeyCode.Z) || Input.GetKeyDown(KeyCode.Y)))
        {
            // Require the cursor to be over an actual board. If it's over UI,
            // the bag button, or the rack, let the key pass without consuming it.
            if (!FindBoardAtScreenPos(Input.mousePosition, out var undoCtx))
                return;

            if (Input.GetKeyDown(KeyCode.Z))
                HistoryFor(undoCtx.Board)?.Undo();
            else
                HistoryFor(undoCtx.Board)?.Redo();
            return;
        }

        if (!IsPointerHeldByPiece &&
            PlayModeMultiplayerClient.Instance != null &&
            PlayModeMultiplayerClient.Instance.IsPointerOverPanel(Input.mousePosition) &&
            (Input.GetMouseButtonDown(0) || Input.GetMouseButton(0) || Input.GetMouseButtonDown(1)))
            return;

        if (IsDraggingRack)
        {
            if (Input.GetMouseButtonUp(0)) RackDragActions.EndRackDrag();
            else if (RackDragActions.IsMultiBallDrag) RackDragActions.UpdateMultiBallDrag();
            else UpdateDrag();
            return;
        }

        if (Input.GetMouseButtonDown(0)) OnMouseDown();
        else if (Input.GetMouseButton(0))   OnMouseHeld();
        else if (Input.GetMouseButtonUp(0)) OnMouseUp();

        if (!_isDragging)
        {
            // Mini-board editing is private to each player in multiplayer.
            // Allow Delete/Backspace locally there, but never edit the shared board.
            if (multiplayerActive)
            {
                bool deletePressed = Input.GetKeyDown(KeyCode.Delete);
                bool backspacePressed = Input.GetKeyDown(KeyCode.Backspace);
                if ((deletePressed || backspacePressed) &&
                    FindBoardAtScreenPos(Input.mousePosition, out var editContext) &&
                    multiplayer.GetBoardId(editContext.Board) == "mini")
                {
                    if (deletePressed) EditingActions.TryDeleteUnderCursor();
                    if (backspacePressed) EditingActions.TryClearContentUnderCursor();
                }
                return;
            }

            bool shiftHeld = Input.GetKey(KeyCode.LeftShift) ||
                             Input.GetKey(KeyCode.RightShift);

            if (Input.GetMouseButtonDown(1) && !shiftHeld)
                TrySpawnBlankBallUnderCursor();

            if (Input.GetKeyDown(KeyCode.Delete))
                EditingActions.TryDeleteUnderCursor();

            if (Input.GetKeyDown(KeyCode.Backspace))
                EditingActions.TryClearContentUnderCursor();

            if (Input.GetKeyDown(KeyCode.Tab))
            {
                bool shiftTab = Input.GetKey(KeyCode.LeftShift) ||
                                Input.GetKey(KeyCode.RightShift);
                if (shiftTab)
                    EditingActions.TryClearBracketUnderCursor();
                else
                    EditingActions.TryToggleBracketUnderCursor();
            }
        }
    }

    

    // ----------------------------------------------------------------
    // Board drag
    // ----------------------------------------------------------------

    private void OnMouseDown()
    {
        _mouseDownScreen = Input.mousePosition;
        _isDragging = false;
        _groupDragPending = false;

        bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        if (shift)
        {
            _pendingClickBall = null;
            return;
        }

        BoardContext pointerBoard = null;
        bool pointerOverBoard = FindBoardAtScreenPos(Input.mousePosition, out pointerBoard);
        _pendingClickBall = FindBallUnderCursor(out BoardContext hitBoard);
        PlayModeMultiplayerClient multiplayer = PlayModeMultiplayerClient.Instance;
        if (multiplayer != null && multiplayer.IsSessionActive)
        {
            Debug.Log("[MM MP Input] MouseDown overBoard=" + pointerOverBoard +
                " board=" + (pointerBoard != null ? pointerBoard.Name : "none") +
                " hitBoard=" + (hitBoard != null ? hitBoard.Name : "none") +
                " ball=" + (_pendingClickBall != null ? _pendingClickBall.BallId : "none") +
                " placed=" + (_pendingClickBall != null && _pendingClickBall.IsPlaced));
        }
        if (_pendingClickBall != null && _pendingClickBall.IsPlaced &&
            (LassoSelection.IsCellSelected(_pendingClickBall.Board, _pendingClickBall.Cell) ||
             _pendingClickBall.GetComponent<MultiBallMonsterPart>() != null))
        {
            _groupDragPending = true;
        }
    }

    private void OnMouseHeld()
    {
        if (_isDragging) { UpdateDrag(); return; }
        if (_pendingClickBall == null) return;

        float moved = Vector3.Distance(_mouseDownScreen, Input.mousePosition);
        if (moved < ClickVsDragThreshold) return;

        if (_groupDragPending)
            BeginGroupDrag(_pendingClickBall);
        else
            BeginDrag(_pendingClickBall);
    }

    private void BeginGroupDrag(GridBall clicked)
    {
        if (clicked == null || !clicked.IsPlaced) return;
        if (LassoSelection.Instance == null) return;

        _groupBoard = clicked.Board;
        if (_groupBoard == null) return;

        HistoryFor(_groupBoard)?.BeginAction();

        _groupGrabCell = clicked.Cell;
        _groupAnchorCell = clicked.Cell;
        _groupOriginBoard = _groupBoard;
        _groupOriginalLayer = clicked.gameObject.layer;
        _groupBalls.Clear();

        var clickedPart = clicked.GetComponent<MultiBallMonsterPart>();
        _rigidMultiBallDrag = clickedPart != null;
        var includedCells = new HashSet<Vector2Int>();

        if (_rigidMultiBallDrag)
        {
            foreach (var kv in _groupBoard.Board.AllCells)
            {
                var part = kv.Value != null ? kv.Value.GetComponent<MultiBallMonsterPart>() : null;
                if (part == null || part.GroupId != clickedPart.GroupId) continue;
                var gb = kv.Value.GetComponent<GridBall>();
                if (gb == null) continue;
                _groupBalls.Add((gb, kv.Value, kv.Key));
                includedCells.Add(kv.Key);
            }
        }
        else
        {
            var cells = LassoSelection.GetSelectedCells(_groupBoard);
            var groupIds = new HashSet<string>();
            foreach (var cell in cells)
            {
                var ball = _groupBoard.GetOrNull(cell);
                if (ball == null) continue;
                var part = ball.GetComponent<MultiBallMonsterPart>();
                if (part != null) groupIds.Add(part.GroupId);
                else
                {
                    var gb = ball.GetComponent<GridBall>();
                    if (gb != null && includedCells.Add(cell))
                        _groupBalls.Add((gb, ball, cell));
                }
            }

            foreach (var kv in _groupBoard.Board.AllCells)
            {
                var part = kv.Value != null ? kv.Value.GetComponent<MultiBallMonsterPart>() : null;
                if (part == null || !groupIds.Contains(part.GroupId)) continue;
                var gb = kv.Value.GetComponent<GridBall>();
                if (gb != null && includedCells.Add(kv.Key))
                    _groupBalls.Add((gb, kv.Value, kv.Key));
            }
        }
        if (_groupBalls.Count == 0) { _rigidMultiBallDrag = false; return; }

        _isDragging = true;
        FindFirstObjectByType<BoardCameraController>()?.CancelPan();
        _dragBallNumber = clicked.GetComponent<BallNumber>();
        _dragBall = clicked;
        _originBoard = _groupBoard;
        _originCell = _groupGrabCell;
        _originCamera = GetCameraForBoard(_groupBoard);
        _originalLayer = _groupOriginalLayer;

        BoardContext originCtx = GetOriginContext();
        Vector3 ballScreen = originCtx != null
            ? WorldToScreenOnBoard(originCtx, clicked.transform.position)
            : _originCamera.WorldToScreenPoint(clicked.transform.position);
        _grabOffsetScreen = ballScreen - Input.mousePosition;

        var rot = clicked.GetComponent<GridTriangleRotation>();
        if (rot != null) rot.CancelPending();

        foreach (var entry in _groupBalls)
        {
            _groupBoard.Remove(entry.cell);
            entry.gb.ClearPlacement();
            entry.gb.SetGhost(true);
        }

        UpdateHighlighter();
    }

    private void BeginDrag(GridBall ball)
    {
        if (ball == null || !ball.IsPlaced) return;

        var ballNumber = ball.GetComponent<BallNumber>();
        if (ballNumber == null) return;

         HistoryFor(ball.Board)?.BeginAction(); 

        _isDragging = true;
        FindFirstObjectByType<BoardCameraController>()?.CancelPan();
        _dragBall = ball;
        _dragBallNumber = ballNumber;
        _originBoard = ball.Board;
        _originCell = ball.Cell;
        _originCamera = GetCameraForBoard(_originBoard);
        if (PlayModeMultiplayerClient.Instance != null &&
            PlayModeMultiplayerClient.Instance.IsSessionActive)
            Debug.Log("[MM MP Drag] Begin board=" +
                PlayModeMultiplayerClient.Instance.GetBoardId(_originBoard) +
                " ball=" + ball.BallId + " cell=" + _originCell);
        _originalLayer = ball.gameObject.layer;

        BoardContext originCtx = GetOriginContext();
        Vector3 ballScreen = originCtx != null
            ? WorldToScreenOnBoard(originCtx, ball.transform.position)
            : _originCamera.WorldToScreenPoint(ball.transform.position);
        _grabOffsetScreen = ballScreen - Input.mousePosition;

        var rot = ball.GetComponent<GridTriangleRotation>();
        if (rot != null) rot.CancelPending();

        _originBoard.Remove(_originCell);
        ball.ClearPlacement();
        ball.SetGhost(true);

        // Keep the real ball renderers visible while dragging. The world-space
        // sprite and TMP label then share the board camera's scale and position.
        
        UpdateHighlighter();
    }

        private void UpdateDrag()
    {
        if (_isDragging && _groupBalls.Count > 0) { UpdateGroupDrag(); return; }
        if (_dragBall == null) return;

        // The dragged ball itself is the ghost. Keeping its SpriteRenderer and
        // world-space TMP label together makes both follow the active board zoom.

        BoardContext targetCtx = null;
        FindBoardAtScreenPos(Input.mousePosition, out targetCtx);

        BoardContext renderCtx = targetCtx;
        if (renderCtx == null)
        {
            if (_originBoard != null)
                renderCtx = GetOriginContext();

            if (renderCtx == null)
            {
                _dragBall.transform.position = new Vector3(9999f, 9999f, 0f);
                if (Highlighter != null) Highlighter.Hide();
                return; 
            }
        }

        Vector3 ballScreenNow = Input.mousePosition + _grabOffsetScreen;
        ballScreenNow.z = 0f;

        Vector3 w = ScreenToWorldOnBoard(renderCtx, ballScreenNow);
        w.z = 0f;
        _dragBall.transform.position = w;

        ApplyLayerRecursive(_dragBall.gameObject, renderCtx.LayerIndex);

        UpdateHighlighter();
    }

    private void UpdateGroupDrag()
    {
        BoardContext targetCtx = null;
        FindBoardAtScreenPos(Input.mousePosition, out targetCtx);

        BoardContext renderCtx = targetCtx;
        if (renderCtx == null) renderCtx = GetOriginContext();
        if (renderCtx == null) return;

        Vector3 mouseWorld = ScreenToWorldOnBoard(renderCtx, Input.mousePosition);
        Vector2Int mouseCell = _groupBoard.WorldToCell(mouseWorld);

        Vector2Int delta = mouseCell - _groupGrabCell;

        foreach (var entry in _groupBalls)
        {
            Vector2Int newCell = entry.cell + delta;
            Vector3 pos = _groupBoard.CellToWorld(newCell);
            entry.gb.transform.position = pos;
            ApplyLayerRecursive(entry.gb.gameObject, renderCtx.LayerIndex);
        }

        UpdateHighlighter();
    }

    // ---- MODE ----
    private GameMode GetMode() => GameModeHost.CurrentMode;
    private GameModeContext GetModeContext() => GameModeHost.CurrentContext;

    internal DropResult AskModeValidate(BallNumber ball, GridBoardManager targetBoard)
    {
        var mode = GetMode();
        var ctx = GetModeContext();
        if (mode == null || ctx == null) return DropResult.Allow();
        return mode.ValidateDrop(ctx, ball, targetBoard);
    }

    // ----------------------------------------------------------------
    // End drag (single ball)
    // ----------------------------------------------------------------

    private void EndDrag()
    {
        var multiplayer = PlayModeMultiplayerClient.Instance;
        if (multiplayer != null && multiplayer.IsConnected)
        {
            EndNetworkDrag(multiplayer);
            return;
        }

        if (_groupBalls.Count > 0) { EndGroupDrag(); return; }

        if (_dragBall == null) { CancelDrag(); return; }

                // Dropped over a bag button?
        bool overRegular = RegularBagButtonRef != null && RegularBagButtonRef.IsMouseOver();
        bool overMonster = MonsterBagButtonRef != null && MonsterBagButtonRef.IsMouseOver();

        if (overRegular || overMonster)
        {
            bool isBagBall = _dragBall.GetComponent<BagBallMarker>() != null;
            bool isMonster = _dragBall.GetComponent<MonsterBall>() != null;

            // Type checking
            if ((overRegular && isBagBall && !isMonster) || (overMonster && isMonster))
            {
                if (_originBoard != null) _originBoard.ClearBracket(_originCell);

                if (GhostUIRenderer.Instance != null) GhostUIRenderer.Instance.Hide();

                string content = _dragBallNumber.GetRawDisplayedKey();
                BagManager.Instance.RequestReturnToBag(isMonster ? BagKind.Monster : BagKind.Regular, content);
                Destroy(_dragBall.gameObject);
                HistoryFor(_originBoard)?.Cancel();

                _dragBall = null;
                _dragBallNumber = null;
                _originBoard = null;
                _originCamera = null;
                if (Highlighter != null) Highlighter.Hide();
                return;
            }
            else
            {
                // Wrong bag type — reject.
                CancelDrag();
                return;
            }
        }

                // Dropped on the rack: send the ball back to the rack.
               var rack = FindFirstObjectByType<TileRackUI>();
        if (rack != null && rack.IsMouseOver(Input.mousePosition))
        {
            string content = _dragBallNumber.GetRawDisplayedKey();
            bool isBag = _dragBall.GetComponent<BagBallMarker>() != null;
            string ballId = _dragBall.BallId;

            // Try to add the tile BEFORE destroying the ball. If the rack
            // rejects it (Play mode + non-bag ball), fall through to normal
            // drop handling instead of destroying the ball on the spot.
            if (rack.AddTile(
                content, isBag, _dragBall.GetComponent<MonsterBall>() != null, ballId))
            {
                if (_originBoard != null)
                    _originBoard.ClearBracket(_originCell);

                if (GhostUIRenderer.Instance != null) GhostUIRenderer.Instance.Hide();

                Destroy(_dragBall.gameObject);
                HistoryFor(_originBoard)?.Cancel();

                _dragBall = null;
                _dragBallNumber = null;
                _originBoard = null;
                _originCamera = null;
                if (Highlighter != null) Highlighter.Hide();
                return;
            }
            else
            {
                // Rack rejected the tile (Play mode + non-bag ball).
                // Snap back to origin immediately.
                CancelDrag();
                return;
            }
        }

        ApplyLayerRecursive(_dragBall.gameObject, _originalLayer);

        if (!FindBoardAtScreenPos(Input.mousePosition, out var targetContext))
        {
            CancelDrag();
            return;
        }

        // ---- MODE: validate drop ----
        // Moving a piece within its current board is always a move, never a
        // Play Mode copy-to-mini operation. Copy rules apply only to transfers.
        var drop = targetContext.Board == _originBoard
            ? DropResult.Allow()
            : AskModeValidate(_dragBallNumber, targetContext.Board);
        if (drop.Result == DropResult.Kind.Reject)
        {
            CancelDrag();
            return;
        }
        if (drop.Result == DropResult.Kind.CopyTo)
        {
            // Restore origin so the original ball is intact.
            _originBoard.Place(_originCell, _dragBallNumber);
            _dragBall.SetPlacement(_originBoard, _originCell);
            _dragBall.SetGhost(false);
            BoardContext originCtx = GetOriginContext();
            if (originCtx != null)
                ApplyLayerRecursive(_dragBall.gameObject, originCtx.LayerIndex);

            if (Highlighter != null) Highlighter.Hide();

            // FIX 1: Re-enable the sprite renderer disabled in BeginDrag.
            var copyDropSr = _dragBall.GetComponentInChildren<SpriteRenderer>();
            if (copyDropSr != null) copyDropSr.enabled = true;

            // FIX 2: Hide the ghost UI.
            if (GhostUIRenderer.Instance != null) GhostUIRenderer.Instance.Hide();

            Vector3 mouseWorld = ScreenToWorldOnBoard(targetContext, Input.mousePosition);
            Vector2Int targetCell = targetContext.Board.WorldToCell(mouseWorld);

            var copies = new List<(BallNumber source, Vector2Int targetCell)>
            {
                (_dragBallNumber, targetCell)
            };
            SpawnCopyOnBoard(copies, drop.CopyTargetBoard, targetContext.LayerIndex);

            // Both origin and copy persist, so this is a board mutation.
            HistoryFor(_originBoard)?.Commit();

            _dragBall = null;
            _dragBallNumber = null;
            _originBoard = null;
            _originCamera = null;
            return;
        }

        // ---- Allow: existing behavior ----
        Vector3 mouseWorldAllowed = ScreenToWorldOnBoard(targetContext, Input.mousePosition);
        Vector2Int targetCellAllowed = targetContext.Board.WorldToCell(mouseWorldAllowed);

        var targetBoard = targetContext.Board;
        var occupant = targetBoard.GetOrNull(targetCellAllowed);
        Vector2Int finalCell = targetCellAllowed;

        if (targetBoard == _originBoard)
        {
            if (occupant == null) { finalCell = targetCellAllowed; }
            else if (occupant == _dragBallNumber) { finalCell = _originCell; }
            else
            {
                var occGb = occupant.GetComponent<GridBall>();
                targetBoard.Remove(targetCellAllowed);
                targetBoard.Place(_originCell, occupant);
                occGb?.SetPlacement(targetBoard, _originCell);
                finalCell = targetCellAllowed;
            }
        }
        else
        {
            if (occupant != null)
            {
                var occGb = occupant.GetComponent<GridBall>();
                targetBoard.Remove(targetCellAllowed);
                _originBoard.Place(_originCell, occupant);
                occGb?.SetPlacement(_originBoard, _originCell);
                BoardContext originCtx = GetOriginContext();
                if (originCtx != null && occGb != null)
                    ApplyLayerRecursive(occGb.gameObject, originCtx.LayerIndex);
            }
            finalCell = targetCellAllowed;
        }

        if (_originBoard != null && !(targetBoard == _originBoard && finalCell == _originCell))
            _originBoard.ClearBracket(_originCell);
        targetBoard.Place(finalCell, _dragBallNumber);
        _dragBall?.SetPlacement(targetBoard, finalCell);
        _dragBall?.SetGhost(false);

        var dropSr = _dragBall.GetComponentInChildren<SpriteRenderer>();
        if (dropSr != null) dropSr.enabled = true;

        if (GhostUIRenderer.Instance != null) GhostUIRenderer.Instance.Hide();

        ApplyLayerRecursive(_dragBall.gameObject, targetContext.LayerIndex);

        if (Highlighter != null) Highlighter.Hide();

               var rot = _dragBall.GetComponent<GridTriangleRotation>();
        if (rot != null)
        {
            MiniBoardWindow miniW = targetContext.UiRect != null
                ? targetContext.Board.GetComponentInParent<MiniBoardWindow>()
                : null;
            rot.BeginPending(targetBoard, finalCell, targetContext.Camera, miniW);
        }

        HistoryFor(targetBoard)?.Commit();

        _dragBall = null;
        _dragBallNumber = null;
        _originBoard = null;
        _originCamera = null;
    }

    private void EndNetworkDrag(PlayModeMultiplayerClient multiplayer)
    {
        if (_groupBalls.Count > 0)
        {
            EndNetworkGroupDrag(multiplayer);
            return;
        }
        if (_dragBall == null || _dragBallNumber == null || _originBoard == null)
        {
            CancelDrag();
            return;
        }

        bool overRegular = RegularBagButtonRef != null && RegularBagButtonRef.IsMouseOver();
        bool overMonster = MonsterBagButtonRef != null && MonsterBagButtonRef.IsMouseOver();
        if (overRegular || overMonster)
        {
            bool isBagBall = _dragBall.GetComponent<BagBallMarker>() != null;
            bool isMonster = _dragBall.GetComponent<MonsterBall>() != null;
            bool correctBag = (overRegular && isBagBall && !isMonster) ||
                              (overMonster && isBagBall && isMonster);
            if (correctBag)
                multiplayer.ReturnBallToBag(
                    _dragBall.BallId, multiplayer.GetBoardId(_originBoard), "",
                    isMonster ? BagKind.Monster : BagKind.Regular);
            CancelDrag();
            return;
        }

        TileRackUI rack = FindFirstObjectByType<TileRackUI>();
        if (rack != null && rack.IsMouseOver(Input.mousePosition))
        {
            if (_dragBall.GetComponent<BagBallMarker>() != null)
                multiplayer.ReturnBoardBallToRack(
                    _dragBall.BallId, multiplayer.GetBoardId(_originBoard));
            CancelDrag();
            return;
        }

        if (!FindBoardAtScreenPos(Input.mousePosition, out BoardContext targetContext))
        {
            Debug.Log("[MM MP Drag] Drop cancelled: pointer is not over a board. source=" +
                multiplayer.GetBoardId(_originBoard));
            CancelDrag();
            return;
        }

        // A mini-board tile dragged within the mini board must be moved, not
        // reinterpreted as a new copy operation by Play Mode drop validation.
        DropResult drop = targetContext.Board == _originBoard
            ? DropResult.Allow()
            : AskModeValidate(_dragBallNumber, targetContext.Board);
        if (drop.Result == DropResult.Kind.Reject)
        {
            Debug.Log("[MM MP Drag] Drop rejected by PlayMode validation. source=" +
                multiplayer.GetBoardId(_originBoard) + " target=" +
                (targetContext != null ? targetContext.Name : "none"));
            CancelDrag();
            return;
        }

        GridBoardManager destination = drop.Result == DropResult.Kind.CopyTo
            ? drop.CopyTargetBoard
            : targetContext.Board;
        string sourceId = multiplayer.GetBoardId(_originBoard);
        string targetId = multiplayer.GetBoardId(destination);
        if (string.IsNullOrEmpty(sourceId) || string.IsNullOrEmpty(targetId))
        {
            CancelDrag();
            return;
        }

        Vector3 world = ScreenToWorldOnBoard(targetContext, Input.mousePosition);
        Vector2Int targetCell = destination.WorldToCell(world);
        // Ordinary mini-board rearrangement is private and must never be
        // sent to the server. Apply the same move/swap behaviour locally.
        if (sourceId == "mini" && targetId == "mini")
        {
            CompleteLocalMiniBoardMove(targetContext, targetCell);
            return;
        }

        // A mini-board tile can only be promoted into an empty shared cell.
        // This avoids asking the server to displace a shared tile into its
        // stale copy of the private mini board.
        if (sourceId == "mini" && targetId == "shared" &&
            destination.GetOrNull(targetCell) != null)
        {
            Debug.Log("[MM MP Drag] Mini-to-main transfer rejected locally: destination occupied. cell=" + targetCell);
            CancelDrag();
            return;
        }

        DirectionalOperator directional = _dragBall.GetComponent<DirectionalOperator>();
        int facing = directional != null ? (int)directional.FacingDirection : -1;
        bool commandSent = multiplayer.MoveBoardBall(
            _dragBall.BallId, sourceId, targetId, targetCell.x, targetCell.y, facing);
        Debug.Log("[MM MP Drag] Move command sent=" + commandSent +
            " ball=" + _dragBall.BallId + " source=" + sourceId +
            " target=" + targetId + " cell=" + targetCell);
        // Keep the live board at its last authoritative state until the server
        // accepts the command and sends the replacement snapshot.
        CancelDrag();
    }

    private void CompleteLocalMiniBoardMove(BoardContext targetContext, Vector2Int targetCell)
    {
        if (_dragBall == null || _dragBallNumber == null || _originBoard == null ||
            targetContext == null || targetContext.Board != _originBoard)
        {
            CancelDrag();
            return;
        }

        GridBoardManager board = _originBoard;
        var occupant = board.GetOrNull(targetCell);
        Vector2Int finalCell = targetCell;

        if (occupant == _dragBallNumber)
        {
            finalCell = _originCell;
        }
        else if (occupant != null)
        {
            var occupantBall = occupant.GetComponent<GridBall>();
            board.Remove(targetCell);
            board.Place(_originCell, occupant);
            occupantBall?.SetPlacement(board, _originCell);
        }

        if (finalCell != _originCell)
            board.ClearBracket(_originCell);

        board.Place(finalCell, _dragBallNumber);
        _dragBall.SetPlacement(board, finalCell);
        _dragBall.SetGhost(false);

        var sprite = _dragBall.GetComponentInChildren<SpriteRenderer>();
        if (sprite != null) sprite.enabled = true;
        if (GhostUIRenderer.Instance != null) GhostUIRenderer.Instance.Hide();

        ApplyLayerRecursive(_dragBall.gameObject, targetContext.LayerIndex);
        if (Highlighter != null) Highlighter.Hide();

        var rotation = _dragBall.GetComponent<GridTriangleRotation>();
        if (rotation != null)
        {
            MiniBoardWindow miniWindow = board.GetComponentInParent<MiniBoardWindow>();
            rotation.BeginPending(board, finalCell, targetContext.Camera, miniWindow);
        }

        HistoryFor(board)?.Commit();
        _dragBall = null;
        _dragBallNumber = null;
        _originBoard = null;
        _originCamera = null;
    }

    /// <summary>
    /// Starts the normal post-drop cursor rotation after the server confirms
    /// that a mini-board tile was placed on the shared board.
    /// </summary>
    public void BeginNetworkPlacementRotation(string ballId)
    {
        if (string.IsNullOrEmpty(ballId) || Boards == null) return;
        GridBall[] balls = FindObjectsByType<GridBall>(FindObjectsSortMode.None);
        PlayModeMultiplayerClient multiplayer = PlayModeMultiplayerClient.Instance;
        foreach (GridBall ball in balls)
        {
            if (ball == null || ball.BallId != ballId || !ball.IsPlaced || ball.Board == null ||
                multiplayer == null || multiplayer.GetBoardId(ball.Board) != "shared")
                continue;

            Camera camera = GetCameraForBoard(ball.Board);
            if (camera == null) return;
            MiniBoardWindow miniWindow = ball.Board.GetComponentInParent<MiniBoardWindow>();
            GridTriangleRotation rotation = ball.GetComponent<GridTriangleRotation>();
            if (rotation != null)
                rotation.BeginPending(ball.Board, ball.Cell, camera, miniWindow);
            return;
        }
    }

    /// <summary>Removes a mini-board tile after the server confirms its removal.</summary>
    public void RemoveConfirmedMiniBall(string ballId)
    {
        if (string.IsNullOrEmpty(ballId)) return;
        GridBall[] balls = FindObjectsByType<GridBall>(FindObjectsSortMode.None);
        foreach (GridBall ball in balls)
        {
            if (ball == null || ball.BallId != ballId || !ball.IsPlaced || ball.Board == null)
                continue;
            PlayModeMultiplayerClient multiplayer = PlayModeMultiplayerClient.Instance;
            if (multiplayer == null || multiplayer.GetBoardId(ball.Board) != "mini") continue;
            GridBoardManager board = ball.Board;
            board.ClearBracket(ball.Cell);
            board.Remove(ball.Cell);
            Destroy(ball.gameObject);
            return;
        }
    }

    private void EndNetworkGroupDrag(PlayModeMultiplayerClient multiplayer)
    {
        if (_rigidMultiBallDrag || _groupBoard == null || _groupBalls.Count == 0)
        {
            CancelGroupDrag();
            return;
        }

        if (!FindBoardAtScreenPos(Input.mousePosition, out BoardContext targetContext) ||
            targetContext.Board != _groupBoard)
        {
            CancelGroupDrag();
            return;
        }

        Vector3 world = ScreenToWorldOnBoard(targetContext, Input.mousePosition);
        Vector2Int targetAnchor = _groupBoard.WorldToCell(world);
        Vector2Int delta = targetAnchor - _groupGrabCell;
        var ids = new string[_groupBalls.Count];
        for (int i = 0; i < _groupBalls.Count; i++)
            ids[i] = _groupBalls[i].gb.BallId;

        string boardId = multiplayer.GetBoardId(_groupBoard);
        if (!string.IsNullOrEmpty(boardId))
        {
            Vector2Int commandAnchor = _groupBalls[0].cell + delta;
            multiplayer.MoveBallGroup(ids, boardId, commandAnchor.x, commandAnchor.y);
        }

        LassoSelection.Clear();
        CancelGroupDrag();
    }

    private void EndGroupDrag()
    {
        BoardContext targetCtx = null;
        bool hasBoard = FindBoardAtScreenPos(Input.mousePosition, out targetCtx);

        // A selected group becomes one rack tile per ball. Validate and add
        // the complete group atomically before removing any source balls.
        var selectedRack = FindFirstObjectByType<TileRackUI>();
        bool selectedGroupOverRack = selectedRack != null &&
            selectedRack.IsMouseOver(Input.mousePosition);
        if (selectedGroupOverRack && !_rigidMultiBallDrag)
        {
            var rackTiles = new List<(string content, bool isBagBall, bool isMonster)>();
            var addedMultiBallGroups = new HashSet<string>();
            foreach (var entry in _groupBalls)
            {
                if (entry.bn == null || entry.gb == null)
                {
                    CancelGroupDrag();
                    return;
                }

                var multiPart = entry.gb.GetComponent<MultiBallMonsterPart>();
                if (multiPart != null)
                {
                    // A multi-ball monster remains one rack tile even when it
                    // was included as part of a larger lasso selection.
                    if (!addedMultiBallGroups.Add(multiPart.GroupId))
                        continue;

                    bool isBagGroup = true;
                    foreach (var groupEntry in _groupBalls)
                    {
                        var groupPart = groupEntry.gb != null
                            ? groupEntry.gb.GetComponent<MultiBallMonsterPart>() : null;
                        if (groupPart == null || groupPart.GroupId != multiPart.GroupId)
                            continue;
                        if (groupEntry.gb.GetComponent<BagBallMarker>() == null)
                            isBagGroup = false;
                    }

                    rackTiles.Add((multiPart.MonsterKey, isBagGroup, true));
                    continue;
                }

                rackTiles.Add((
                    entry.bn.GetRawDisplayedKey(),
                    entry.gb.GetComponent<BagBallMarker>() != null,
                    entry.gb.GetComponent<MonsterBall>() != null));
            }

            if (!selectedRack.AddTiles(rackTiles))
            {
                CancelGroupDrag();
                return;
            }

            foreach (var entry in _groupBalls)
            {
                _groupBoard.ClearBracket(entry.cell);
                if (entry.gb != null) Destroy(entry.gb.gameObject);
            }

            _groupBalls.Clear();
            _rigidMultiBallDrag = false;
            LassoSelection.Clear();
            if (Highlighter != null) Highlighter.Hide();
            HistoryFor(_groupBoard)?.Cancel();

            _isDragging = false;
            _pendingClickBall = null;
            _groupDragPending = false;
            _dragBall = null;
            _dragBallNumber = null;
            _originBoard = null;
            _originCamera = null;
            return;
        }

        // Multi-ball monsters are rigid structures and cannot be split across boards.
        if (_rigidMultiBallDrag)
        {
            bool overRegularBag = RegularBagButtonRef != null && RegularBagButtonRef.IsMouseOver();
            bool overMonsterBag = MonsterBagButtonRef != null && MonsterBagButtonRef.IsMouseOver();
            var rackTarget = FindFirstObjectByType<TileRackUI>();
            bool overRack = rackTarget != null && rackTarget.IsMouseOver(Input.mousePosition);

            if (overRegularBag || overMonsterBag || overRack)
            {
                bool isBagGroup = _groupBalls.TrueForAll(e => e.gb != null &&
                    e.gb.GetComponent<BagBallMarker>() != null);
                var firstPart = _groupBalls.Count > 0
                    ? _groupBalls[0].gb.GetComponent<MultiBallMonsterPart>() : null;
                string monsterKey = firstPart != null ? firstPart.MonsterKey : string.Empty;

                if (overMonsterBag && isBagGroup && BagManager.Instance != null)
                {
                    BagManager.Instance.RequestReturnToBag(BagKind.Monster, monsterKey);
                }
                else if (overRack && rackTarget.AddTile(monsterKey, isBagGroup, true))
                {
                    // One rigid structure becomes one rack tile.
                }
                else
                {
                    CancelGroupDrag();
                    return;
                }

                foreach (var entry in _groupBalls)
                {
                    _groupBoard.ClearBracket(entry.cell);
                    _groupBoard.Remove(entry.cell);
                    if (entry.gb != null) Destroy(entry.gb.gameObject);
                }
                _groupBalls.Clear();
                _rigidMultiBallDrag = false;
                LassoSelection.Clear();
                if (Highlighter != null) Highlighter.Hide();
                HistoryFor(_groupBoard)?.Cancel();
                _isDragging = false;
                _pendingClickBall = null;
                _groupDragPending = false;
                _dragBall = null;
                _dragBallNumber = null;
                _originBoard = null;
                _originCamera = null;
                return;
            }

        }

        // ---- MODE: validate every ball against the target board ----
        if (hasBoard && targetCtx.Board != null && _groupBalls.Count > 0)
        {
            bool anyReject = false;
            bool anyCopy = false;
            bool anyAllow = false;

            foreach (var e in _groupBalls)
            {
                var r = AskModeValidate(e.bn, targetCtx.Board);
                switch (r.Result)
                {
                    case DropResult.Kind.Reject: anyReject = true; break;
                    case DropResult.Kind.CopyTo: anyCopy   = true; break;
                    case DropResult.Kind.Allow:  anyAllow  = true; break;
                }
                if (anyReject) break;
            }

            // All-or-nothing: mixed Allow/CopyTo -> treat as Reject (defensive;
            // current lasso semantics make this unreachable in Play mode).
            bool mixed = anyCopy && anyAllow;

            if (anyReject || mixed)
            {
                CancelGroupDrag();
                return;
            }

            if (anyCopy)
            {
                // Restore originals, then spawn copies using the grabbed ball
                // as the destination anchor. Reject the whole copy if any
                // destination cell is already occupied.
                Vector3 world = ScreenToWorldOnBoard(targetCtx, Input.mousePosition);
                Vector2Int targetAnchor = targetCtx.Board.WorldToCell(world);
                var copyTarget = targetCtx.Board;
                var copies = new List<(BallNumber source, Vector2Int targetCell)>();

                foreach (var e in _groupBalls)
                {
                    Vector2Int destinationCell = targetAnchor + (e.cell - _groupGrabCell);
                    if (copyTarget.IsOccupied(destinationCell))
                    {
                        CancelGroupDrag();
                        return;
                    }
                    copies.Add((e.bn, destinationCell));
                }

                foreach (var e in _groupBalls)
                {
                    _groupBoard.Place(e.cell, e.bn);
                    e.gb.SetPlacement(_groupBoard, e.cell);
                    e.gb.SetGhost(false);
                    BoardContext originCtx = GetOriginContext();
                    if (originCtx != null)
                        ApplyLayerRecursive(e.gb.gameObject, originCtx.LayerIndex);
                }
                if (Highlighter != null) Highlighter.Hide();

                // Copy target is the board specified by the mode's drop rule.
                HistoryFor(copyTarget)?.BeginAction();
                SpawnCopyOnBoard(copies, copyTarget, targetCtx.LayerIndex);
                HistoryFor(copyTarget)?.Commit();

                // Keep the transferred formation selected on the destination board.
                LassoSelection.Clear();
                var copiedCells = new List<Vector2Int>();
                foreach (var copy in copies)
                    copiedCells.Add(copy.targetCell);
                LassoSelection.SelectCells(copyTarget, copiedCells);

                _groupBalls.Clear();
                _rigidMultiBallDrag = false;
                _isDragging = false;
                _pendingClickBall = null;
                _groupDragPending = false;
                _dragBall = null;
                _dragBallNumber = null;
                _originBoard = null;
                _originCamera = null;
                HistoryFor(_groupBoard)?.Commit();
                return;
            }
        }

        // Move the real group to another board. The ball grabbed at the
        // start of the drag anchors the group exactly under the release point;
        // every other ball keeps its original cell offset. The grid is
        // unbounded, so only occupied destination cells can reject the drop.
        if (hasBoard && targetCtx.Board != _groupBoard)
        {
            Vector3 targetWorld = ScreenToWorldOnBoard(targetCtx, Input.mousePosition);
            Vector2Int targetAnchor = targetCtx.Board.WorldToCell(targetWorld);
            var destinations = new List<(GridBall gb, BallNumber bn, Vector2Int cell)>();
            var destinationCells = new List<Vector2Int>();

            foreach (var entry in _groupBalls)
            {
                Vector2Int destinationCell = targetAnchor + (entry.cell - _groupGrabCell);
                if (targetCtx.Board.IsOccupied(destinationCell))
                {
                    CancelGroupDrag();
                    return;
                }

                destinations.Add((entry.gb, entry.bn, destinationCell));
                destinationCells.Add(destinationCell);
            }

            HistoryFor(targetCtx.Board)?.BeginAction();
            foreach (var entry in _groupBalls)
                _groupBoard.ClearBracket(entry.cell);

            foreach (var destination in destinations)
            {
                targetCtx.Board.Place(destination.cell, destination.bn);
                destination.gb.SetPlacement(targetCtx.Board, destination.cell);
                destination.gb.SetGhost(false);
                ApplyLayerRecursive(destination.gb.gameObject, targetCtx.LayerIndex);
            }

            _groupBalls.Clear();
            _rigidMultiBallDrag = false;
            LassoSelection.Clear();
            LassoSelection.SelectCells(targetCtx.Board, destinationCells);
            if (Highlighter != null) Highlighter.Hide();
            HistoryFor(_groupBoard)?.Commit();
            HistoryFor(targetCtx.Board)?.Commit();

            _isDragging = false;
            _pendingClickBall = null;
            _groupDragPending = false;
            _dragBall = null;
            _dragBallNumber = null;
            _originBoard = null;
            _originCamera = null;
            return;
        }

        // ---- Allow: original group-drop behavior ----
        Vector2Int deltaAllow;
        if (hasBoard && targetCtx.Board == _groupBoard)
        {
            Vector3 world = ScreenToWorldOnBoard(targetCtx, Input.mousePosition);
            Vector2Int cell = _groupBoard.WorldToCell(world);
            deltaAllow = cell - _groupGrabCell;
        }
        else
        {
            deltaAllow = Vector2Int.zero;
        }

        var groupCells = new HashSet<Vector2Int>();
        foreach (var e in _groupBalls) groupCells.Add(e.cell);

        var finalCells = new Dictionary<GridBall, Vector2Int>();
        foreach (var e in _groupBalls)
            finalCells[e.gb] = e.cell + deltaAllow;

        var displaced = new List<(BallNumber bn, GridBall gb, Vector2Int originalCell)>();
        foreach (var e in _groupBalls)
        {
            Vector2Int dest = e.cell + deltaAllow;
            if (groupCells.Contains(dest)) continue;
            var occ = _groupBoard.GetOrNull(dest);
            if (occ == null) continue;
            var occGb = occ.GetComponent<GridBall>();
            displaced.Add((occ, occGb, e.cell));
        }

        var freeSourceCells = new Queue<Vector2Int>();
        foreach (var e in _groupBalls)
            if (!finalCells.ContainsValue(e.cell))
                freeSourceCells.Enqueue(e.cell);

        foreach (var d in displaced)
        {
            if (freeSourceCells.Count == 0) break;
            Vector2Int slot = freeSourceCells.Dequeue();
            _groupBoard.Remove(_groupBoard.CellOf(d.bn) ?? slot);
            if (d.gb != null) _groupBoard.Remove(d.gb.Cell);
            _groupBoard.Place(slot, d.bn);
            d.gb?.SetPlacement(_groupBoard, slot);
        }

        if (deltaAllow != Vector2Int.zero)
        {
            foreach (var e in _groupBalls)
                _groupBoard.ClearBracket(e.cell);

            foreach (var e in _groupBalls)
            {
                Vector2Int dest = e.cell + deltaAllow;
                if (!groupCells.Contains(dest))
                    _groupBoard.ClearBracket(dest);
            }
        }

        foreach (var e in _groupBalls)
        {
            Vector2Int dest = e.cell + deltaAllow;
            _groupBoard.Place(dest, e.bn);
            e.gb.SetPlacement(_groupBoard, dest);
            e.gb.SetGhost(false);
        }

        if (Highlighter != null) Highlighter.Hide();

        var newSelection = new List<Vector2Int>();
        foreach (var e in _groupBalls)
            newSelection.Add(e.cell + deltaAllow);

        LassoSelection.Clear();
        LassoSelection.SelectCells(_groupBoard, newSelection);

        _groupBalls.Clear();
        _rigidMultiBallDrag = false;
        _isDragging = false;
        _pendingClickBall = null;
        _groupDragPending = false;
        _dragBall = null;
        _dragBallNumber = null;
        _originBoard = null;
        _originCamera = null;

        HistoryFor(_groupBoard)?.Commit();
    }

    // ---- MODE: copy helper ----
    /// <summary>
    /// Spawn regular copies (no BagBallMarker) of the given source balls on
    /// `target`. Off-board anchor or any copy falling off-board aborts the
    /// whole operation. Occupied destination cells have their occupant
    /// destroyed first (same as the existing rack drop).
    /// </summary>
    internal void SpawnCopyOnBoard(
        List<(BallNumber source, Vector2Int targetCell)> copies,
        GridBoardManager target,
        int layerIndex)
    {
        if (target == null || copies == null || copies.Count == 0) return;

        foreach (var (source, _) in copies)
            if (source == null) return;

        foreach (var (_, cell) in copies)
        {
            var occupant = target.GetOrNull(cell);
            if (occupant == null) continue;
            target.ClearBracket(cell);
            target.Remove(cell);
            if (occupant.gameObject != null) Destroy(occupant.gameObject);
        }

        Transform parent = transform;
        var copiedGroupIds = new Dictionary<string, string>();
        foreach (var (source, cell) in copies)
        {
            string content = source.GetRawDisplayedKey();
            if (string.IsNullOrEmpty(content) &&
                source.NumberValue == 0 &&
                source.Variable == '\0')
            {
            }

            // Pass isCopy: true so SpawnBall does NOT add MonsterBall.
            // Shape and functional interpretation are resolved by the factory.
            var go = GridBallFactory.SpawnBall(
                target, cell, content ?? "", false, parent, layerIndex, isCopy: true);
            if (go == null) continue;

            var pendingRotation = go.GetComponent<GridTriangleRotation>();
            if (pendingRotation != null) pendingRotation.CancelPending();

            // Defensive strip (in case anything else added a marker)
            var marker = go.GetComponent<BagBallMarker>();
            if (marker != null) UnityEngine.Object.DestroyImmediate(marker);
            
            var monster = go.GetComponent<MonsterBall>();
            if (monster != null) UnityEngine.Object.DestroyImmediate(monster);

            var sourcePart = source.GetComponent<MultiBallMonsterPart>();
            if (sourcePart != null)
            {
                if (!copiedGroupIds.TryGetValue(sourcePart.GroupId, out string copiedGroupId))
                {
                    copiedGroupId = System.Guid.NewGuid().ToString("N");
                    copiedGroupIds[sourcePart.GroupId] = copiedGroupId;
                }
                var copiedPart = go.AddComponent<MultiBallMonsterPart>();
                copiedPart.Initialize(copiedGroupId, sourcePart.MonsterKey, sourcePart.RelativeOffset);
            }

            // Refresh display to ensure neutral base color
            var bn = go.GetComponent<BallNumber>();
            if (bn != null) bn.RefreshDisplay();

            // Carry facing across for triangles.
            var srcDop = source.GetComponent<DirectionalOperator>();
            var dstDop = go.GetComponent<DirectionalOperator>();
            if (srcDop != null && dstDop != null && BallSides.CanRotate(source))
                dstDop.SetFacing(srcDop.FacingDirection);
        }
    }


    private void OnMouseUp()
    {
        if (_isDragging)
        {
            EndDrag();
            _isDragging = false;
            _pendingClickBall = null;
            return;
        }

        // Multiplayer clicks must still reach directional rotation. SetFacing
        // performs the authoritative turn check and sends the server command.
        if (_pendingClickBall != null)
        {
            var rot = _pendingClickBall.GetComponent<GridTriangleRotation>();
            if (rot != null)
            {
                if (FindBoardAtScreenPos(Input.mousePosition, out var clickCtx))
                {
                    Vector3 world = ScreenToWorldOnBoard(clickCtx, Input.mousePosition);
                    if (PlayModeMultiplayerClient.Instance != null &&
                        PlayModeMultiplayerClient.Instance.IsSessionActive)
                        Debug.Log("[MM MP Rotation] Edge click board=" + clickCtx.Name +
                            " ball=" + _pendingClickBall.BallId);
                    rot.HandleEdgeClick(world);
                }
            }
        }
        _pendingClickBall = null;
    }

    private void CancelGroupDrag()
    {
        if (_groupBalls.Count == 0) return;

        foreach (var e in _groupBalls)
        {
            _groupBoard.Place(e.cell, e.bn);
            e.gb.SetPlacement(_groupBoard, e.cell);
            e.gb.SetGhost(false);
            BoardContext originCtx = GetOriginContext();
            if (originCtx != null)
                ApplyLayerRecursive(e.gb.gameObject, originCtx.LayerIndex);
        }

        if (Highlighter != null) Highlighter.Hide();

        _groupBalls.Clear();
        _rigidMultiBallDrag = false;
        _isDragging = false;
        _pendingClickBall = null;
        _groupDragPending = false;
        _dragBall = null;
        _dragBallNumber = null;
        _originBoard = null;
        _originCamera = null;
        HistoryFor(_groupBoard)?.Commit();
        return;
    }

    private void CancelDrag()
    {
        if (_dragBall == null) return;

        if (_originBoard != null && _dragBallNumber != null)
        {
            _originBoard.Place(_originCell, _dragBallNumber);
            _dragBall.SetPlacement(_originBoard, _originCell);
            _dragBall.SetGhost(false);
            BoardContext originCtx = GetOriginContext();
            if (originCtx != null)
                ApplyLayerRecursive(_dragBall.gameObject, originCtx.LayerIndex);
        }
        else
        {
            _dragBall.SetGhost(false);
        }

        var sr = _dragBall.GetComponentInChildren<SpriteRenderer>();
        if (sr != null) sr.enabled = true;

        if (GhostUIRenderer.Instance != null) GhostUIRenderer.Instance.Hide();

        if (Highlighter != null) Highlighter.Hide();

        HistoryFor(_originBoard)?.Commit();

        _dragBall = null;
        _dragBallNumber = null;
        _originBoard = null;
        _originCamera = null;
    }

    // ----------------------------------------------------------------
    // Rack drag
    // ----------------------------------------------------------------

    public void BeginRackDrag(
        string content, bool isBagBall, bool isMonster, bool isMultiBall,
        string ballId, GameObject tileGo, int originalIndex)
        => RackDragActions.BeginRackDrag(
            content, isBagBall, isMonster, isMultiBall, ballId, tileGo, originalIndex);

    // ----------------------------------------------------------------
    // Right-click spawn
    // ----------------------------------------------------------------

    private void TrySpawnBlankBallUnderCursor()
    {
        if (!FindBoardAtScreenPos(Input.mousePosition, out var ctx)) return;

        // ---- MODE: manual spawn gating ----
        var mode = GameModeHost.CurrentMode;
        if (mode != null && !mode.IsManualSpawnAllowed(ctx.Board)) return;

        Vector3 world = ScreenToWorldOnBoard(ctx, Input.mousePosition);
        Vector2Int cell = ctx.Board.WorldToCell(world);

        if (ctx.Board.IsOccupied(cell)) return;

        HistoryFor(ctx.Board)?.BeginAction();
        GridBallFactory.SpawnBall(
            ctx.Board, cell, "", false,
            transform, ctx.LayerIndex);
        HistoryFor(ctx.Board)?.Commit();
    }

    /// <summary>
    /// Play mode: no spawning on the main board. Mini board still allows
    /// spawning (regular balls). Dev / Build: everything allowed.
    /// </summary>
    public static bool IsSpawnAllowedOn(GridBoardManager board)
        => GameModeHost.CurrentMode?.IsManualSpawnAllowed(board) ?? true;

    public bool TryGetEmptyCellUnderCursor(
        out GridBoardManager board,
        out Vector2Int cell,
        out int layerIndex)
    {
        board = null;
        cell = default;
        layerIndex = 0;

        // Central spawn gate: no empty-cell spawner may target the board while
        // the calculator owns the pointer, regardless of which listener calls it.
        if (MiniBoardWindow.IsCalculatorBlockingBoardInput) return false;
        if (!FindBoardAtScreenPos(Input.mousePosition, out var ctx)) return false;
        // Do not spawn into the cell beneath a visually displaced sprite.
        if (FindBallUnderCursor(out _) != null) return false;
        if (ctx.Board == null) return false;
        if (!IsSpawnAllowedOn(ctx.Board)) return false;

        Vector3 world = ScreenToWorldOnBoard(ctx, Input.mousePosition);
        Vector2Int targetCell = ctx.Board.WorldToCell(world);

        if (ctx.Board.IsOccupied(targetCell)) return false;

        board = ctx.Board;
        cell = targetCell;
        layerIndex = ctx.LayerIndex;
        return true;
    }

    // ----------------------------------------------------------------
    // Helpers
    // ----------------------------------------------------------------

    private void UpdateHighlighter()
    {
        if (Highlighter == null || _dragBall == null) return;

        if (FindBoardAtScreenPos(Input.mousePosition, out var ctx))
        {
            Vector3 mouseWorld = ScreenToWorldOnBoard(ctx, Input.mousePosition);
            Vector2Int targetCell = ctx.Board.WorldToCell(mouseWorld);

            var occupant = ctx.Board.GetOrNull(targetCell);
            bool occupied = occupant != null && occupant != _dragBallNumber;

            Vector3 cellCenter = ctx.Board.CellToWorld(targetCell);
            Highlighter.Show(cellCenter, occupied);
        }
        else
        {
            Highlighter.Hide();
        }
    }

    private Camera GetCameraForBoard(GridBoardManager board)
    {
        foreach (var ctx in Boards)
            if (ctx.Board == board) return ctx.Camera;
        return Camera.main;
    }

    internal Vector3 ScreenToWorldOnBoard(BoardContext ctx, Vector2 screenPos)
    {
        if (ctx.UiRect != null)
        {
            var miniWindow = ctx.Board.GetComponentInParent<MiniBoardWindow>();
            if (miniWindow != null)
                return miniWindow.ScreenToWorldPoint(screenPos);
        }

        Vector3 world = ctx.Camera.ScreenToWorldPoint(screenPos);
        world.z = 0f;
        return world;
    }

    private Vector3 WorldToScreenOnBoard(BoardContext ctx, Vector3 worldPos)
    {
        if (ctx.UiRect != null)
        {
            var miniWindow = ctx.Board.GetComponentInParent<MiniBoardWindow>();
            if (miniWindow != null && miniWindow.MiniCamera != null)
            {
                Vector3 viewport = miniWindow.MiniCamera.WorldToViewportPoint(worldPos);
                Rect r = ctx.UiRect.rect;
                Vector3 localUI = new Vector3(
                    r.x + viewport.x * r.width,
                    r.y + viewport.y * r.height,
                    0f);
                Vector3 worldUI = ctx.UiRect.TransformPoint(localUI);
                Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, worldUI);
                return new Vector3(screen.x, screen.y, 0f);
            }
        }

        return ctx.Camera.WorldToScreenPoint(worldPos);
    }

    private BoardContext GetOriginContext()
    {
        foreach (var ctx in Boards)
            if (ctx.Board == _originBoard) return ctx;
        return null;
    }

    internal static void ApplyLayerRecursive(GameObject go, int layer)
    {
        if (go == null) return;
        go.layer = layer;
        foreach (Transform child in go.transform)
            ApplyLayerRecursive(child.gameObject, layer);
    }

    internal bool FindBoardAtScreenPos(Vector2 screenPos, out BoardContext context)
        => PointerQueries.FindBoardAtScreenPos(screenPos, out context);

    public GridBall FindBallUnderCursor(out BoardContext context)
        => PointerQueries.FindBallUnderCursor(out context);

    public GridBall FindEditableBallUnderCursor(out BoardContext context)
        => PointerQueries.FindEditableBallUnderCursor(out context);

    public bool IsPointerOnDraggableAt(Vector2 screenPos)
    {
        if (_isDragging || IsDraggingRack) return true;

        var rack = FindFirstObjectByType<TileRackUI>();
        if (rack != null && rack.IsMouseOver(screenPos))
            return true;

        // Use the same visible-sprite hit test as piece dragging, so the
        // camera doesn't treat the transparent collider area as empty space.
        return PointerQueries.FindBallUnderCursorAt(screenPos, out _) != null;
    }

    internal static BoardUndoHistory HistoryFor(GridBoardManager board)
    {
        if (board == null) return null;
        var h = board.GetComponent<BoardUndoHistory>();
        if (h == null) h = board.gameObject.AddComponent<BoardUndoHistory>();
        return h;
    }

        private void OnGUI()
    {
        if (!(GameModeHost.CurrentMode is DevMode)) return;


    }

        public static bool IsBagBallLockedInPlay()
    {
        if (GameModeHost.CurrentMode is BuildMode) return false;
        return LockBagBallsInPlay;
    }
}
