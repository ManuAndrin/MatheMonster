    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.EventSystems;

    /// <summary>
    /// Cell-level lasso selection + clipboard for grid boards.
    ///
    /// Gestures:
    ///   Shift + left-click            -> toggle one cell in the selection
    ///   Shift + left-drag             -> marquee; on release, select every
    ///                                    occupied cell inside the rectangle
    ///   Left-click outside selection  -> clear
    ///   Escape                        -> clear
    ///   Ctrl+C                        -> copy selected formation
    ///   Ctrl+X                        -> copy selected formation, then delete
    ///   Ctrl+V                        -> paste at the cell under the mouse
    ///
    /// Selection is per-board (a HashSet<Vector2Int> keyed by board manager).
    /// Group drag is owned by GridDragController; this class only tracks what
    /// is selected and provides the visual highlight.
    /// </summary>
    [DefaultExecutionOrder(-100)]
public class LassoSelection : MonoBehaviour
    {
        public static LassoSelection Instance { get; private set; }

        [Header("Visuals")]
        public Color SelectionColor = new Color(0.2f, 1f, 0.8f, 1f);
        public float OutlineWidth = 0.055f;
        public Color MarqueeColor = new Color(0.2f, 1f, 0.8f, 0.25f);

        // -------- Selection (per board) --------
        private readonly Dictionary<GridBoardManager, HashSet<Vector2Int>> _selection = new();
        private readonly Dictionary<Vector2Int, LineRenderer> _outlines = new();
    

        // -------- Marquee drag --------
        private bool _marqueeActive;
        private Vector2 _marqueeStartScreen;
        private GridDragController.BoardContext _marqueeCtx;
        private Texture2D _marqueePixel;

        // -------- Pending click-clear (drag-aware deselection) --------
        private Vector3? _pendingClearDownScreen;
        private GridBoardManager _pendingClearBoard;

        // -------- Clipboard (shared across boards) --------
        public struct ClipBall
        {
            public Vector2Int offset;
            public string content;
            public DirectionalOperator.Facing? facing;
            public int bracketLevel;       // NEW
            public bool locked;            // NEW
            public string multiBallGroupId;
            public string multiBallMonsterKey;
            public Vector2Int multiBallOffset;
        }

        private static readonly List<ClipBall> _clipboard = new();

        public static bool IsLassoActive => Instance != null && Instance._marqueeActive;
        public static bool IsMarqueeActiveOn(GridBoardManager board)
            => Instance != null && Instance._marqueeActive &&
               Instance._marqueeCtx != null && Instance._marqueeCtx.Board == board;
        public static bool HasClipboard => _clipboard.Count > 0;

        // ============================================================
        // Lifecycle
        // ============================================================

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;

            _marqueePixel = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            _marqueePixel.SetPixel(0, 0, Color.white);
            _marqueePixel.Apply();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            ClearOutlines();
            if (_marqueePixel != null) Destroy(_marqueePixel);
        }

        // ============================================================
        // Public API used by other scripts
        // ============================================================

        public static bool IsCellSelected(GridBoardManager board, Vector2Int cell)
        {
            if (Instance == null || board == null) return false;
            return Instance._selection.TryGetValue(board, out var set) && set.Contains(cell);
        }

        public static int SelectedCount(GridBoardManager board)
        {
            if (Instance == null || board == null) return 0;
            return Instance._selection.TryGetValue(board, out var set) ? set.Count : 0;
        }

        public static List<Vector2Int> GetSelectedCells(GridBoardManager board = null)
        {
            if (Instance == null) return new List<Vector2Int>();
            if (board != null)
                return Instance._selection.TryGetValue(board, out var set)
                    ? new List<Vector2Int>(set)
                    : new List<Vector2Int>();

            var all = new List<Vector2Int>();
            foreach (var kv in Instance._selection) all.AddRange(kv.Value);
            return all;
        }

        public static void Clear()
        {
            if (Instance == null) return;
            Instance._selection.Clear();
            Instance.ClearOutlines();
        }

            public static void SelectCells(GridBoardManager board, IEnumerable<Vector2Int> cells)
    {
        if (Instance == null || board == null || cells == null) return;
        if (!Instance._selection.TryGetValue(board, out var set))
            Instance._selection[board] = set = new HashSet<Vector2Int>();
        bool any = false;
        foreach (var c in cells)
            if (board.IsOccupied(c) && set.Add(c)) any = true;
        if (any) Instance.RebuildOutlines();
    }

        
        public static void SelectAllOn(GridBoardManager board)
        {
            if (Instance == null || board == null) return;

            var cells = new List<Vector2Int>();
            foreach (var kv in board.Board.AllCells)
                if (kv.Value != null) cells.Add(kv.Key);

            Clear();
            SelectCells(board, cells);
        }

        // ============================================================
        // Per-frame input
        // ============================================================

               private void Update()
        {
            if (BaseMenuUI.ShouldBlockSpawnerInput) return;

            // Pause dialog owns all input while it's up.
            if (PauseMenuDialog.IsOpen) return;

            var dc = GridDragController.InstanceOrNull;
            if (dc == null) return;

            // ---- Ctrl+X / Ctrl+C / Ctrl+V ----
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) ||
                        Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand);
           if (ctrl)
{
    if (Input.GetKeyDown(KeyCode.C)) CopySelectionUnderMouse(dc);
    if (Input.GetKeyDown(KeyCode.X)) CutSelectionUnderMouse(dc);
    if (Input.GetKeyDown(KeyCode.V)) PasteAtMouse(dc);
    // NEW:
    if (Input.GetKeyDown(KeyCode.A))
    {
        if (FindContextUnderMouse(dc, out var ctx))
            SelectAllOn(ctx.Board);
    }
}

            // ---- Shift+click/drag marquee ----
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (Input.GetMouseButtonDown(0) && shift && !IsOverBlockingUi(dc))
            {
                if (FindContextUnderMouse(dc, out var ctx))
                {
                    _marqueeActive = true;
                    _marqueeStartScreen = Input.mousePosition;
                    _marqueeCtx = ctx;
                    return;
                }
            }

            if (_marqueeActive)
            {
                if (Input.GetMouseButtonUp(0))
                {
                    FinishMarquee(dc);
                    _marqueeActive = false;
                    _marqueeCtx = null;
                }
                return;
            }

            // ---- Click-outside-to-clear (drag-aware) ----
            //
            // Strategy: on mouse-down, remember the screen position IF the
            // press is a plain click outside the selection (not UI, not
            // shift). On mouse-up, only clear if the mouse didn't move past
            // the click-vs-drag threshold, no piece grab happened, and the
            // camera didn't pan.
            if (Input.GetMouseButtonDown(0) && !shift && !IsOverBlockingUi(dc))
            {
                if (FindContextUnderMouse(dc, out var ctx))
                {
                    Vector2Int cell = ctx.Board.WorldToCell(
                        ScreenToWorld(ctx, Input.mousePosition));

                    if (!IsCellSelected(ctx.Board, cell))
                    {
                        _pendingClearDownScreen = Input.mousePosition;
                        _pendingClearBoard = ctx.Board;
                    }
                }
            }

            if (Input.GetMouseButtonUp(0) && _pendingClearDownScreen.HasValue)
            {
                float moved = Vector3.Distance(
                    _pendingClearDownScreen.Value, Input.mousePosition);

                bool wasDrag = moved >= dc.ClickVsDragThreshold;
                bool heldByPiece = dc.IsPointerHeldByPiece;

                if (!wasDrag && !heldByPiece)
                    Clear();

                _pendingClearDownScreen = null;
                _pendingClearBoard = null;
            }
        }

        // ============================================================
        // Marquee
        // ============================================================

        private void FinishMarquee(GridDragController dc)
        {
            if (_marqueeCtx == null || _marqueeCtx.Board == null) return;

            Vector3 a = ScreenToWorld(_marqueeCtx, _marqueeStartScreen);
            Vector3 b = ScreenToWorld(_marqueeCtx, Input.mousePosition);
            Vector2Int cellA = _marqueeCtx.Board.WorldToCell(a);
            Vector2Int cellB = _marqueeCtx.Board.WorldToCell(b);

            int minX = Mathf.Min(cellA.x, cellB.x);
            int maxX = Mathf.Max(cellA.x, cellB.x);
            int minY = Mathf.Min(cellA.y, cellB.y);
            int maxY = Mathf.Max(cellA.y, cellB.y);

            if (!_selection.TryGetValue(_marqueeCtx.Board, out var set))
                _selection[_marqueeCtx.Board] = set = new HashSet<Vector2Int>();

            for (int x = minX; x <= maxX; x++)
                for (int y = minY; y <= maxY; y++)
                {
                    Vector2Int c = new Vector2Int(x, y);
                    if (_marqueeCtx.Board.IsOccupied(c)) set.Add(c);
                }

            RebuildOutlines();
        }

        private void OnGUI()
        {
            if (!_marqueeActive) return;

            Vector2 startTopLeft = new Vector2(
                _marqueeStartScreen.x, Screen.height - _marqueeStartScreen.y);
            Vector2 endTopLeft = new Vector2(
                Input.mousePosition.x, Screen.height - Input.mousePosition.y);

            Rect r = Rect.MinMaxRect(
                Mathf.Min(startTopLeft.x, endTopLeft.x),
                Mathf.Min(startTopLeft.y, endTopLeft.y),
                Mathf.Max(startTopLeft.x, endTopLeft.x),
                Mathf.Max(startTopLeft.y, endTopLeft.y));

            Color old = GUI.color;
            GUI.color = MarqueeColor;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = new Color(SelectionColor.r, SelectionColor.g, SelectionColor.b, 0.9f);
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, 1f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(r.x, r.yMax - 1f, r.width, 1f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(r.x, r.y, 1f, r.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(r.xMax - 1f, r.y, 1f, r.height), Texture2D.whiteTexture);
            GUI.color = old;
        }

        // ============================================================
        // Selection outlines
        // ============================================================

            private void RebuildOutlines()
    {
        ClearOutlines();
        foreach (var kv in _selection)
        {
            if (kv.Value.Count == 0) continue;
            foreach (var cell in kv.Value)
                CreateOutlineForCell(kv.Key, cell);
        }
    }

        private void CreateOutlineForCell(GridBoardManager board, Vector2Int cell)
        {
            var go = new GameObject("Lasso Cell Outline");
            go.transform.SetParent(transform, false);
            go.layer = board.gameObject.layer;

            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.loop = true;
            lr.positionCount = 4;
            lr.material = new Material(Shader.Find("Sprites/Default"));
            lr.startColor = SelectionColor;
            lr.endColor = SelectionColor;
            lr.sortingLayerName = "Default";
            // Keep the selection clearly above the hover glow.
            lr.sortingOrder = 100;
            lr.numCapVertices = 2;

            // The selection is a logical grid-cell highlight, not a prefab
            // outline. Use the same world-space cell dimensions as the grid.
            Vector3 center = board.CellToWorld(cell);
            float halfCell = GridBoard.CellSize * 0.5f;
            Camera boardCamera = board.GetComponent<GridRenderer>() != null
                ? board.GetComponent<GridRenderer>().TargetCamera
                : Camera.main;
            float minimumPixelWidth = boardCamera != null && boardCamera.orthographic &&
                                      boardCamera.pixelHeight > 0
                ? (boardCamera.orthographicSize * 2f / boardCamera.pixelHeight) * 2.5f
                : OutlineWidth;
            float outlineWidth = Mathf.Max(OutlineWidth, minimumPixelWidth);
            lr.startWidth = outlineWidth;
            lr.endWidth = outlineWidth;
            float z = center.z - 0.05f;
            lr.SetPosition(0, new Vector3(center.x - halfCell, center.y - halfCell, z));
            lr.SetPosition(1, new Vector3(center.x - halfCell, center.y + halfCell, z));
            lr.SetPosition(2, new Vector3(center.x + halfCell, center.y + halfCell, z));
            lr.SetPosition(3, new Vector3(center.x + halfCell, center.y - halfCell, z));

            _outlines[cell] = lr;
        }

        private void ClearOutlines()
        {
            foreach (var lr in _outlines.Values)
                if (lr != null) Destroy(lr.gameObject);
            _outlines.Clear();
        }

        // ============================================================
        // Clipboard
        // ============================================================

        private void CopySelectionUnderMouse(GridDragController dc)
        {
            if (!FindContextUnderMouse(dc, out var ctx)) return;
            CopySelectionOn(ctx.Board);
        }

        private void CutSelectionUnderMouse(GridDragController dc)
        {
            if (!FindContextUnderMouse(dc, out var ctx)) return;
            if (!CopySelectionOn(ctx.Board)) return;

            var history = ctx.Board.GetComponent<BoardUndoHistory>();
            history?.BeginAction();
            DeleteSelectionOn(ctx.Board);
            history?.Commit();
        }

        public static bool CopyFormation(GridBoardManager board)
        {
            if (Instance == null || board == null) return false;
            return Instance.CopySelectionOn(board);
        }

        public static bool PasteFormation(GridBoardManager board, Vector2Int anchor)
        {
            if (Instance == null || board == null) return false;
            return Instance.PasteOnBoard(board, anchor);
        }

            private bool CopySelectionOn(GridBoardManager board)
    {
        if (board == null) return false;
        if (!_selection.TryGetValue(board, out var set) || set.Count == 0) return false;

        // Expand selected multi-ball pieces to their complete rigid groups.
        var sourceCells = new HashSet<Vector2Int>(set);
        var groupIds = new HashSet<string>();
        foreach (var cell in set)
        {
            var selectedBall = board.GetOrNull(cell);
            var part = selectedBall != null ? selectedBall.GetComponent<MultiBallMonsterPart>() : null;
            if (part != null) groupIds.Add(part.GroupId);
        }
        foreach (string groupId in groupIds)
            foreach (var groupCell in MultiBallMonsterRuntime.GetGroupCells(board, groupId))
                sourceCells.Add(groupCell);

        // Anchor at the bottom-left corner of the expanded selection.
        Vector2Int anchor = new Vector2Int(int.MaxValue, int.MaxValue);
        foreach (var cell in sourceCells)
        {
            if (cell.x < anchor.x) anchor.x = cell.x;
            if (cell.y < anchor.y) anchor.y = cell.y;
        }
        if (anchor.x == int.MaxValue) return false;

        _clipboard.Clear();
        foreach (var cell in sourceCells)
        {
            var ball = board.GetOrNull(cell);
            if (ball == null) continue;

            string content = ball.GetMathContent();
            // Intentionally no fallback to GetSolverOutputContent():
            // solver-filled blanks copy as blanks so paste reproduces the
            // formation with the blank still empty, ready to re-solve.

            DirectionalOperator.Facing? facing = null;
            var dop = ball.GetComponent<DirectionalOperator>();
            if (dop != null && BallSides.CanRotate(ball))
                facing = dop.FacingDirection;

            var multiPart = ball.GetComponent<MultiBallMonsterPart>();
            _clipboard.Add(new ClipBall
            {
                offset = cell - anchor,
                content = content ?? string.Empty,
                facing = facing,
                bracketLevel = board.GetBracketLevel(cell),
                locked = ball.IsLocked,
                multiBallGroupId = multiPart != null ? multiPart.GroupId : string.Empty,
                multiBallMonsterKey = multiPart != null ? multiPart.MonsterKey : string.Empty,
                multiBallOffset = multiPart != null ? multiPart.RelativeOffset : Vector2Int.zero,
            });
        }

        Debug.Log($"[Lasso] Copied {_clipboard.Count} ball(s) from '{board.BoardId}'.");
        return _clipboard.Count > 0;
    }

        private void PasteAtMouse(GridDragController dc)
        {
            if (!FindContextUnderMouse(dc, out var ctx)) return;

            Vector2Int anchor = ctx.Board.WorldToCell(
                ScreenToWorld(ctx, Input.mousePosition));

            PasteOnBoard(ctx.Board, anchor);
        }

               private bool PasteOnBoard(GridBoardManager board, Vector2Int anchor)
    {
        if (board == null || _clipboard.Count == 0) return false;

        var history = board.GetComponent<BoardUndoHistory>();
        history?.BeginAction();
            // Gather collisions.
            var hits = new List<Vector2Int>();
            foreach (var cb in _clipboard)
            {
                Vector2Int c = anchor + cb.offset;
                if (board.IsOccupied(c)) hits.Add(c);
            }

            if (hits.Count > 0)
            {
                var menu = FindFirstObjectByType<DevMenuUI>();
                if (menu != null)
                {
                    menu.ConfirmReplace(hits.Count, () =>
                    {
                        ClearCells(board, hits);
                        ApplyPaste(board, anchor);
                        history?.Commit();
                    });
                    return true;
                }

                ClearCells(board, hits);
            }

            ApplyPaste(board, anchor);
            history?.Commit();
            return true;
        }

        private static void ClearCells(GridBoardManager board, List<Vector2Int> cells)
        {
            if (board == null || cells == null) return;
            foreach (var cell in cells)
            {
                var occupant = board.GetOrNull(cell);
                if (occupant == null) continue;
                board.ClearBracket(cell);
                board.Remove(cell);
                if (occupant.gameObject != null) Destroy(occupant.gameObject);
            }
        }

        private void ApplyPaste(GridBoardManager board, Vector2Int anchor)
        {
            Transform parent = GridDragController.InstanceOrNull != null
                ? GridDragController.InstanceOrNull.transform
                : null;

            int layerIndex = 0;
            var dc = GridDragController.InstanceOrNull;
            if (dc != null && dc.Boards != null)
                foreach (var bctx in dc.Boards)
                    if (bctx.Board == board) { layerIndex = bctx.LayerIndex; break; }

            var pastedGroupIds = new Dictionary<string, string>();
    foreach (var cb in _clipboard)
{
    Vector2Int cell = anchor + cb.offset;
    if (board.IsOccupied(cell)) continue;

    var go = GridBallFactory.SpawnBall(
        board, cell, cb.content, false, parent, layerIndex);
    if (go == null) continue;

    var pendingRotation = go.GetComponent<GridTriangleRotation>();
    if (pendingRotation != null) pendingRotation.CancelPending();

    if (!string.IsNullOrEmpty(cb.multiBallGroupId))
    {
        if (!pastedGroupIds.TryGetValue(cb.multiBallGroupId, out string newGroupId))
        {
            newGroupId = System.Guid.NewGuid().ToString("N");
            pastedGroupIds[cb.multiBallGroupId] = newGroupId;
        }
        var part = go.AddComponent<MultiBallMonsterPart>();
        part.Initialize(newGroupId, cb.multiBallMonsterKey, cb.multiBallOffset);
    }

    var bn = go.GetComponent<BallNumber>();
    if (bn != null)
    {
        bn.SetInputMode(BallInputMode.DisplayKey);
        if (!string.IsNullOrEmpty(cb.content))
        {
            bn.ApplyTextInput(cb.content, false);
            bn.RefreshDisplay();
        }
        if (cb.locked)
        {
            bn.SetLockedRaw(true);
            bn.RefreshDisplay();
        }
    }

    if (cb.facing.HasValue)
    {
        var dop = go.GetComponent<DirectionalOperator>();
        if (dop != null) dop.SetFacing(cb.facing.Value);
    }

    if (cb.bracketLevel > 0)
        board.SetBracketLevel(cell, cb.bracketLevel);
}

            // The pasted balls are the new selection on this board.
            if (!_selection.TryGetValue(board, out var set))
                _selection[board] = set = new HashSet<Vector2Int>();

            set.Clear();
            foreach (var cb in _clipboard)
            {
                Vector2Int c = anchor + cb.offset;
                if (board.IsOccupied(c)) set.Add(c);
            }

            RebuildOutlines();
        }

        // ============================================================
        // Selection delete / clear (used by GridDragController and Ctrl+X)
        // ============================================================

        public static void DeleteSelection(GridBoardManager board)
        {
            Instance?.DeleteSelectionOn(board);
        }

        public static void ClearSelectionContent(GridBoardManager board)
        {
            Instance?.ClearSelectionContentOn(board);
        }

        private void DeleteSelectionOn(GridBoardManager board)
        {
            if (board == null) return;
            if (!_selection.TryGetValue(board, out var set) || set.Count == 0) return;

            var groupIds = new HashSet<string>();
            foreach (var cell in set)
            {
                var selectedBall = board.GetOrNull(cell);
                var part = selectedBall != null ? selectedBall.GetComponent<MultiBallMonsterPart>() : null;
                if (part != null) groupIds.Add(part.GroupId);
            }

            var cellsToDelete = new HashSet<Vector2Int>(set);
            foreach (string groupId in groupIds)
                foreach (var groupCell in MultiBallMonsterRuntime.GetGroupCells(board, groupId))
                    cellsToDelete.Add(groupCell);

            bool protectBagBalls = GridDragController.IsBagBallLockedInPlay();
            foreach (var cell in cellsToDelete)
            {
                var ball = board.GetOrNull(cell);
                if (ball == null) continue;
                // Bag and monster-bag tiles carry BagBallMarker.
                if (protectBagBalls && ball.GetComponent<BagBallMarker>() != null)
                    continue;
                board.ClearBracket(cell);
                board.Remove(cell);
                if (ball.gameObject != null) Destroy(ball.gameObject);
            }
            Clear();
        }

        private void ClearSelectionContentOn(GridBoardManager board)
        {
            if (board == null) return;
            if (!_selection.TryGetValue(board, out var set) || set.Count == 0) return;

            bool protectBagBalls = GridDragController.IsBagBallLockedInPlay();
            foreach (var cell in set)
            {
                var ball = board.GetOrNull(cell);
                if (ball == null) continue;
                if (protectBagBalls && ball.GetComponent<BagBallMarker>() != null)
                    continue;
                ball.ClearContent();
            }
            Clear();
        }

        // ============================================================
        // Input helpers
        // ============================================================

        private static bool IsOverBlockingUi(GridDragController dc)
        {
            if (EventSystem.current == null) return false;

            // The mini board is displayed inside a UI RawImage, but that UI
            // surface is itself an interactive board viewport. Ignore raycast
            // hits inside its rectangle while continuing to respect every
            // other UI control layered above or beside it.
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = Input.mousePosition
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);

            foreach (var hit in hits)
            {
                if (hit.gameObject == null) continue;
                bool belongsToBoardViewport = false;

                if (dc != null && dc.Boards != null)
                {
                    foreach (var boardContext in dc.Boards)
                    {
                        if (boardContext == null || boardContext.UiRect == null) continue;
                        Transform hitTransform = hit.gameObject.transform;
                        Transform viewportTransform = boardContext.UiRect.transform;
                        if (hitTransform == viewportTransform || hitTransform.IsChildOf(viewportTransform))
                        {
                            belongsToBoardViewport = true;
                            break;
                        }
                    }
                }

                if (!belongsToBoardViewport)
                    return true;
            }

            return false;
        }

        private static bool FindContextUnderMouse(GridDragController dc,
            out GridDragController.BoardContext ctx)
        {
            ctx = null;
            if (dc == null || dc.Boards == null) return false;

            Vector2 screen = Input.mousePosition;

            foreach (var b in dc.Boards)
            {
                if (b.UiRect == null) continue;
                if (RectTransformUtility.RectangleContainsScreenPoint(b.UiRect, screen, null))
                {
                    ctx = b;
                    return true;
                }
            }

            foreach (var b in dc.Boards)
            {
                if (b.Camera == null || b.UiRect != null) continue;
                if (b.Camera.pixelRect.Contains(screen))
                {
                    ctx = b;
                    return true;
                }
            }
            return false;
        }

        private static Vector3 ScreenToWorld(GridDragController.BoardContext ctx, Vector2 screen)
        {
            if (ctx.UiRect != null)
            {
                var mini = ctx.Board.GetComponentInParent<MiniBoardWindow>();
                if (mini != null) return mini.ScreenToWorldPoint(screen);
            }
            Vector3 w = ctx.Camera.ScreenToWorldPoint(screen);
            w.z = 0f;
            return w;
        }



        
    }