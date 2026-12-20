using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Creates a secondary grid board rendered into a RenderTexture,
/// displayed as a floating UI window in modes that use a mini board.
/// </summary>
public class MiniBoardWindow : MonoBehaviour
{
    public GridBoardManager BoardManager { get; private set; }
    public Camera MiniCamera { get; private set; }
    public RectTransform UiRect { get; private set; }
    private RenderTexture _renderTexture;

    [Header("Focus Behavior")]
    [Tooltip("Focused panel size as a fraction of the screen's shorter side.")]
    public float FocusedSizeFraction = 0.6f;

    [Tooltip("Seconds to transition between resting and focused.")]
    public float FocusLerpSeconds = 0.2f;

    // Cached resting layout (set once in Initialize).
    private Vector2 _restingSizeDelta;
    private Vector2 _restingAnchoredPos;
    private float   _restingOrtho;

    // Focus animation state.
    private bool  _isHovered;
    private float _focusT;                 // 0 = resting, 1 = focused
    private float _lastAppliedFocusT = -1f;
    private bool  _focusEnabled;           // true only after Initialize

        public void Initialize(
        Transform canvasTransform,
        int miniLayerIndex,
        int mainLayerIndex,
        bool asBottomStrip = false,
        float cellSize = 1f,
        float startingZoomCells = 10f)
    {
        // 1. RenderTexture — dimensions depend on layout.
        //    - Square panel: 512×512 gives cameraAspect = 1, matching a 400×400
        //      panel's ~1:1 aspect. Cells stay round.
        //    - Bottom strip: panel is very wide (e.g. 1900×200 = ~9.5:1). To
        //      keep cells visually square, the camera's aspect must match
        //      the panel's. We size the RT wide (1024×128 = 8:1) and let
        //      the RawImage stretch it to the panel — the ~20% remaining
        //      mismatch between 8:1 and 9.5:1 is imperceptible.
        int rtWidth  = asBottomStrip ? 1024 : 512;
        int rtHeight = asBottomStrip ? 128  : 512;
        _renderTexture = new RenderTexture(rtWidth, rtHeight, 16, RenderTextureFormat.ARGB32);
        _renderTexture.Create();
        var rt = _renderTexture;

        // 2. Camera
        var camGo = new GameObject("MiniBoardCamera");
        MiniCamera = camGo.AddComponent<Camera>();
        MiniCamera.orthographic = true;
        // Match the main board's starting zoom in grid-cell units.
        // Orthographic size is half the visible vertical world-space span.
        float safeCellSize = Mathf.Max(0.0001f, cellSize);
        MiniCamera.orthographicSize =
            safeCellSize * Mathf.Max(1f, startingZoomCells) * 0.5f;
        MiniCamera.clearFlags = CameraClearFlags.SolidColor;
        MiniCamera.backgroundColor = new Color(0x3C / 255f, 0x31 / 255f, 0x45 / 255f, 1f); // #3C3145
        MiniCamera.targetTexture = rt;
        MiniCamera.transform.position = new Vector3(0f, 0f, -10f);
        camGo.transform.SetParent(transform, true);
        MiniCamera.cullingMask = 1 << miniLayerIndex;
        MiniCamera.depth = -1;

        // 3. Board Manager
        var boardGo = new GameObject("MiniBoard");
        boardGo.transform.SetParent(transform, false);
        BoardManager = boardGo.AddComponent<GridBoardManager>();
        BoardManager.BoardId = "mini";

        var gr = boardGo.AddComponent<GridRenderer>();
        gr.TargetCamera = MiniCamera;
        gr.LineColor = new Color(0xDE / 255f, 0xD4 / 255f, 0xC8 / 255f, 0.25f); // #DED4C8
        gr.OverrideLayerIndex = miniLayerIndex;
        boardGo.layer = miniLayerIndex;

        var bracketRenderer = boardGo.AddComponent<GridBracketRenderer>();
        bracketRenderer.SortingOrder = -1;

        // 4. UI Window
        var panelGo = new GameObject("MiniBoardPanel");
        panelGo.transform.SetParent(canvasTransform, false);

        var rect = panelGo.AddComponent<RectTransform>();
        panelGo.AddComponent<CanvasRenderer>();
        UiRect = rect;

        if (asBottomStrip)
        {
            // Wide bottom strip: full width minus 10px margins, 200px tall.
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(10f, 10f);
            rect.sizeDelta = new Vector2(-20f, 200f);
        }
        else
        {
            // Original floating window: bottom-left, 400×400.
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 0f);
            rect.pivot = new Vector2(0f, 0f);
            rect.anchoredPosition = new Vector2(20f, 20f);
            rect.sizeDelta = new Vector2(400f, 400f);
        }

        var bg = panelGo.AddComponent<Image>();
        bg.color = new Color(0x13 / 255f, 0x90 / 255f, 0xAC / 255f, 1f); // #1390AC  

        var rawImageGo = new GameObject("MiniBoardRender");
        rawImageGo.transform.SetParent(panelGo.transform, false);
        rawImageGo.AddComponent<RectTransform>();
        rawImageGo.AddComponent<CanvasRenderer>();
        var rawImg = rawImageGo.AddComponent<RawImage>();
        rawImg.texture = rt;

        var rawRect = rawImageGo.GetComponent<RectTransform>();
        rawRect.anchorMin = Vector2.zero;
        rawRect.anchorMax = Vector2.one;
        rawRect.offsetMin = new Vector2(5f, 5f);
        rawRect.offsetMax = new Vector2(-5f, -5f);

        // Cache resting layout for focus transitions.
        _restingSizeDelta    = rect.sizeDelta;
        _restingAnchoredPos  = rect.anchoredPosition;
        _restingOrtho        = MiniCamera.orthographicSize;
        _focusEnabled        = true;
        _focusT              = 0f;
        _lastAppliedFocusT   = -1f;
        panelGo.SetActive(PlayerPrefs.GetInt("MatheMonster.Settings.MiniBoard", 1) != 0);
    }

        private void Update()
    {
        if (!_focusEnabled) return;
        if (UiRect == null || MiniCamera == null) return;
        if (PauseMenuDialog.IsOpen) return;

        // Focus follows the pointer even while a ball or rack tile is being
        // dragged. Screen-to-world mapping is recalculated each frame, so the
        // ghost remains under the pointer as the mini board expands.

        // Hover detection.
        bool hoverNow = RectTransformUtility.RectangleContainsScreenPoint(
            UiRect, Input.mousePosition, null);

        // Keep this board focused for the full duration of a marquee
        // selection that began on it, even after the pointer leaves the panel.
        bool selectingOnThisBoard = LassoSelection.IsMarqueeActiveOn(BoardManager);
        _isHovered = hoverNow || selectingOnThisBoard;

        // Advance the focus animation.
        float target = _isHovered ? 1f : 0f;
        if (FocusLerpSeconds <= 0f)
        {
            _focusT = target;
        }
        else
        {
            float step = Time.unscaledDeltaTime / FocusLerpSeconds;
            _focusT = Mathf.MoveTowards(_focusT, target, step);
        }

        if (_focusT != _lastAppliedFocusT)
        {
            ApplyFocusLayout(_focusT);
            _lastAppliedFocusT = _focusT;
        }
    }

    private void ApplyFocusLayout(float t)
    {
        if (UiRect == null || MiniCamera == null) return;
        if (_restingSizeDelta.x <= 0f) return;

        // CanvasScaler.ScaleWithScreenSize means sizeDelta is in UI units,
        // not screen pixels. Convert so the focused panel is actually
        // 60% of the screen's shorter side in screen pixels.
        var canvas = UiRect.GetComponentInParent<Canvas>();
        float scaleFactor = (canvas != null && canvas.scaleFactor > 0f)
            ? canvas.scaleFactor
            : 1f;

        float screenShort   = Mathf.Min(Screen.width, Screen.height);   // px
        float focusedSizePx = screenShort * FocusedSizeFraction;        // px
        float restingSizePx = _restingSizeDelta.x * scaleFactor;        // px

        if (focusedSizePx < restingSizePx)
            focusedSizePx = restingSizePx;                               // never shrink

        float focusedSizeUi = focusedSizePx / scaleFactor;               // UI units

        Vector2 focusedSizeDelta = new Vector2(focusedSizeUi, focusedSizeUi);
        Vector2 size             = Vector2.Lerp(_restingSizeDelta, focusedSizeDelta, t);

        UiRect.sizeDelta        = size;
        UiRect.anchoredPosition = _restingAnchoredPos;

        // Ortho scales with the pixel-size ratio, so cells stay the same
        // size on screen and the extra area reveals more of the board.
        float focusedOrtho = _restingOrtho * (focusedSizePx / restingSizePx);
        MiniCamera.orthographicSize = Mathf.Lerp(_restingOrtho, focusedOrtho, t);
    }


    private void OnDestroy()
    {
        if (MiniCamera != null) MiniCamera.targetTexture = null;
        if (_renderTexture == null) return;

        _renderTexture.Release();
        if (Application.isPlaying) Destroy(_renderTexture);
        else DestroyImmediate(_renderTexture);
        _renderTexture = null;
    }

    public Vector3 ScreenToWorldPoint(Vector2 screenPos)
    {
        if (UiRect == null || MiniCamera == null) return Vector3.zero;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            UiRect, screenPos, null, out Vector2 localPoint);

        Vector2 normalized = new Vector2(
            (localPoint.x - UiRect.rect.x) / UiRect.rect.width,
            (localPoint.y - UiRect.rect.y) / UiRect.rect.height);

        Vector3 world = MiniCamera.ViewportToWorldPoint(
            new Vector3(normalized.x, normalized.y, 10f));
        world.z = 0f;
        return world;
    }
}