using UnityEngine;

public class BoardCameraController : MonoBehaviour
{
    [System.Serializable]
    public class CameraContext
    {
        public string Name;
        public Camera Camera;
        public RectTransform UiRect;   // null for world-space (main) board
        public int LayerIndex;
    }

    [Tooltip("All cameras that can be panned/zoomed. UI boards checked first.")]
    public CameraContext[] Cameras;

    [Tooltip("Pixels the mouse must move before a pan starts.")]
    public float DragThreshold = 4f;

    [SerializeField] private float zoomSpeed = 1.2f;
    [SerializeField] private float minZoom = 2f;
    [SerializeField] private float maxZoom = 20f;
    [SerializeField] private float panSpeed = 1f;

    private bool _panning;
    private bool _pendingPan;
    private CameraContext _panCtx;
    private Vector3 _mouseDownScreen;
    private Vector3 _lastMousePos;

    private GridDragController _dragController;
    private GridCellHighlighter _highlighter;

    /// <summary>
    /// Sets the zoom limits and initial view using grid-cell counts.
    /// Orthographic size is half the visible world-space height.
    /// </summary>
    public void ConfigureZoom(float cellSize, float zoomInCells, float startCells, float zoomOutCells)
    {
        if (cellSize <= 0f) return;

        float minCells = Mathf.Max(1f, zoomInCells);
        float maxCells = Mathf.Max(minCells, zoomOutCells);
        float initialCells = Mathf.Clamp(startCells, minCells, maxCells);

        minZoom = cellSize * minCells * 0.5f;
        maxZoom = cellSize * maxCells * 0.5f;

        Camera ownCamera = GetComponent<Camera>();
        if (ownCamera != null)
            ownCamera.orthographicSize = cellSize * initialCells * 0.5f;
    }

    public void Initialize(CameraContext[] cameras)
    {
        Cameras = cameras;
    }

    private void Awake()
    {
        _dragController = FindFirstObjectByType<GridDragController>();
        _highlighter = FindFirstObjectByType<GridCellHighlighter>();
    }

    private void Update()
    {
        // Lazily resolve the drag controller — GameSceneSetup creates the
        // camera before the GridDragController object exists.
        if (_dragController == null)
            _dragController = FindFirstObjectByType<GridDragController>();

        if (Cameras == null || Cameras.Length == 0) return;
        if (PauseMenuDialog.IsOpen) return;

        // ---- Zoom under cursor ----
        if (!BaseMenuUI.BlockWheelForMenu)
        {
            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.001f)
            {
                var zoomCtx = FindCameraAtScreenPos(Input.mousePosition);
                if (zoomCtx != null && zoomCtx.Camera != null)
                {
                    // Multiplicative zoom keeps the scroll feel consistent
                    // across the much larger new zoom range.
                    float factor = Mathf.Pow(1.1f, -scroll * zoomSpeed);
                    float newSize = zoomCtx.Camera.orthographicSize * factor;
                    zoomCtx.Camera.orthographicSize = Mathf.Clamp(newSize, minZoom, maxZoom);
                }
            }
        }

        // ---- Left-drag ----
        if (Input.GetMouseButtonDown(0))
        {
            _mouseDownScreen = Input.mousePosition;
            _pendingPan = false;
            _panning = false;

            // Shift+left-click belongs to the lasso, not the camera pan.
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool onDraggable = shift ||
                (_dragController != null &&
                 _dragController.IsPointerOnDraggableAt(Input.mousePosition));

            if (!onDraggable)
            {
                var ctx = FindCameraAtScreenPos(Input.mousePosition);
                if (ctx != null && ctx.Camera != null)
                {
                    _panCtx = ctx;
                    _pendingPan = true;
                    _lastMousePos = Input.mousePosition;
                }
            }
        }

        // Kill a pending pan if a piece grab takes ownership before the
        // threshold is crossed. Once panning is live, do not kill it here.
        if (_pendingPan && !_panning && _dragController != null &&
            _dragController.IsPointerHeldByPiece)
        {
            _pendingPan = false;
            _panCtx = null;
        }

        if (_pendingPan && Input.GetMouseButton(0) &&
            _panCtx != null && _panCtx.Camera != null)
        {
            float moved = Vector3.Distance(_mouseDownScreen, Input.mousePosition);

            if (!_panning && moved >= DragThreshold)
            {
                bool onDraggableNow = _dragController != null &&
                    _dragController.IsPointerOnDraggableAt(Input.mousePosition);
                bool heldByPiece = _dragController != null &&
                    _dragController.IsPointerHeldByPiece;

                if (!onDraggableNow && !heldByPiece)
                    _panning = true;
                else
                    _pendingPan = false;
            }

            if (_panning)
            {
                Vector3 delta = Input.mousePosition - _lastMousePos;
                float worldPerPixel =
                    (_panCtx.Camera.orthographicSize * 2f) / Screen.height;
                _panCtx.Camera.transform.position -=
                    new Vector3(delta.x, delta.y, 0f) * worldPerPixel * panSpeed;
                _lastMousePos = Input.mousePosition;

                if (_highlighter != null) _highlighter.Hide();
            }
        }

        if (Input.GetMouseButtonUp(0))
        {
            _panning = false;
            _pendingPan = false;
            _panCtx = null;
        }
    }

    /// <summary>Called by GridDragController when a piece drag begins.</summary>
    public void CancelPan()
    {
        _pendingPan = false;
        _panning = false;
        _panCtx = null;
    }

    private CameraContext FindCameraAtScreenPos(Vector2 screenPos)
    {
        // UI panels win (mini board is drawn on top of the main camera view).
        foreach (var ctx in Cameras)
        {
            if (ctx.UiRect == null) continue;
            if (RectTransformUtility.RectangleContainsScreenPoint(ctx.UiRect, screenPos, null))
                return ctx;
        }

        // World-space cameras.
        foreach (var ctx in Cameras)
        {
            if (ctx.Camera == null || ctx.UiRect != null) continue;
            if (ctx.Camera.pixelRect.Contains(screenPos))
                return ctx;
        }

        return null;
    }
}