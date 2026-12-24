using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Globalization;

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

    private RectTransform _calculatorRect;
    private InputField _calculatorInput;
    private Text _calculatorResultText;
    private bool _calculatorWasHovered;
    private static MiniBoardWindow _activeInstance;

    // Resolve hover synchronously: ball hover callbacks may run before Update.
    public static bool IsCalculatorBlockingBoardInput =>
        _activeInstance != null && _activeInstance.IsPointerOverCalculator();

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
    private bool _asBottomStrip;
    private bool _lastMiniBoardEnabled = true;
    private bool _lastCalculatorEnabled = true;

        public void Initialize(
        Transform canvasTransform,
        int miniLayerIndex,
        int mainLayerIndex,
        bool asBottomStrip = false,
        float cellSize = 1f,
        float startingZoomCells = 10f)
    {
        _activeInstance = this;
        _asBottomStrip = asBottomStrip;
        bool calculatorEnabledAtStart = PlayerPrefs.GetInt("MatheMonster.Settings.Calculator", 1) != 0;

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
            rect.anchoredPosition = new Vector2(10f, calculatorEnabledAtStart ? 220f : 10f);
            rect.sizeDelta = new Vector2(-20f, 200f);
        }
        else
        {
            // Original floating window: bottom-left, 400×400.
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 0f);
            rect.pivot = new Vector2(0f, 0f);
            rect.anchoredPosition = new Vector2(20f, calculatorEnabledAtStart ? 110f : 20f);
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
        _lastMiniBoardEnabled = PlayerPrefs.GetInt("MatheMonster.Settings.MiniBoard", 1) != 0;
        _lastCalculatorEnabled = calculatorEnabledAtStart;
        panelGo.SetActive(_lastMiniBoardEnabled);
        CreateCalculator(canvasTransform, asBottomStrip);
    }

    public void CreateClearMiniButton(Transform canvasTransform)
    {
        if (canvasTransform == null) return;

        // The calculator occupies x=20..420 and y=20..110 in the floating
        // Play layout. Keep this compact button centered beside it.
        var buttonGo = new GameObject("ClearMiniButton");
        buttonGo.transform.SetParent(canvasTransform, false);
        var rect = buttonGo.AddComponent<RectTransform>();
        buttonGo.AddComponent<CanvasRenderer>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.zero;
        rect.pivot = Vector2.zero;
        rect.anchoredPosition = new Vector2(432f, 46f);
        rect.sizeDelta = new Vector2(104f, 38f);

        var image = buttonGo.AddComponent<Image>();
        image.color = new Color(0x30 / 255f, 0xBA / 255f, 0xB3 / 255f, 1f);

        var labelGo = new GameObject("Label");
        labelGo.transform.SetParent(buttonGo.transform, false);
        var labelRect = labelGo.AddComponent<RectTransform>();
        labelGo.AddComponent<CanvasRenderer>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(3f, 2f);
        labelRect.offsetMax = new Vector2(-3f, -2f);

        var label = labelGo.AddComponent<Text>();
        label.text = "CLEAR MINI";
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 13;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = new Color(0x18 / 255f, 0x1E / 255f, 0x28 / 255f);

        var button = buttonGo.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(BagActions.ClearMiniBoard);
    }

    private void CreateCalculator(Transform canvasTransform, bool asBottomStrip)
    {
        var root = new GameObject("MiniBoardCalculator");
        root.transform.SetParent(canvasTransform, false);
        _calculatorRect = root.AddComponent<RectTransform>();
        _calculatorRect.anchorMin = asBottomStrip ? new Vector2(0f, 0f) : Vector2.zero;
        _calculatorRect.anchorMax = asBottomStrip ? new Vector2(1f, 0f) : Vector2.zero;
        _calculatorRect.pivot = Vector2.zero;
        _calculatorRect.anchoredPosition = asBottomStrip
            ? new Vector2(10f, 10f)
            : new Vector2(20f, 20f);
        // Match the mini board width: 400 UI units in the floating layout,
        // or the same screen-width strip with 10px margins in bottom-strip mode.
        _calculatorRect.sizeDelta = asBottomStrip
            ? new Vector2(-20f, 90f)
            : new Vector2(400f, 90f);

        var background = root.AddComponent<Image>();
        background.color = new Color(0.075f, 0.09f, 0.11f, 0.97f);

        var inputGo = new GameObject("ExpressionInput");
        inputGo.transform.SetParent(root.transform, false);
        var inputRect = inputGo.AddComponent<RectTransform>();
        inputRect.anchorMin = Vector2.zero;
        inputRect.anchorMax = new Vector2(0.72f, 1f);
        inputRect.pivot = Vector2.zero;
        inputRect.offsetMin = new Vector2(8f, 8f);
        inputRect.offsetMax = new Vector2(-8f, -8f);
        var inputBackground = inputGo.AddComponent<Image>();
        inputBackground.color = new Color(0.15f, 0.18f, 0.21f, 1f);
        _calculatorInput = inputGo.AddComponent<InputField>();
        _calculatorInput.lineType = InputField.LineType.SingleLine;
        _calculatorInput.characterLimit = 256;
        _calculatorInput.targetGraphic = inputBackground;

        var textGo = new GameObject("Text");
        textGo.transform.SetParent(inputGo.transform, false);
        var textRect = textGo.AddComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(8f, 2f);
        textRect.offsetMax = new Vector2(-8f, -2f);
        var inputText = textGo.AddComponent<Text>();
        inputText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        inputText.fontSize = 30;
        inputText.color = Color.white;
        inputText.alignment = TextAnchor.MiddleLeft;
        _calculatorInput.textComponent = inputText;

        var placeholderGo = new GameObject("Placeholder");
        placeholderGo.transform.SetParent(inputGo.transform, false);
        var placeholderRect = placeholderGo.AddComponent<RectTransform>();
        placeholderRect.anchorMin = Vector2.zero;
        placeholderRect.anchorMax = Vector2.one;
        placeholderRect.offsetMin = new Vector2(8f, 2f);
        placeholderRect.offsetMax = new Vector2(-8f, -2f);
        var placeholder = placeholderGo.AddComponent<Text>();
        placeholder.font = inputText.font;
        placeholder.fontSize = 20;
        placeholder.fontStyle = FontStyle.Italic;
        placeholder.color = new Color(0.55f, 0.6f, 0.64f);
        placeholder.alignment = TextAnchor.MiddleLeft;
        placeholder.text = "Type an expression...";
        _calculatorInput.placeholder = placeholder;
        _calculatorInput.onValueChanged.AddListener(_ => RefreshCalculatorResult());

        var separatorGo = new GameObject("ResultSeparator");
        separatorGo.transform.SetParent(root.transform, false);
        var separatorRect = separatorGo.AddComponent<RectTransform>();
        separatorRect.anchorMin = new Vector2(0.74f, 0f);
        separatorRect.anchorMax = new Vector2(0.74f, 1f);
        separatorRect.pivot = new Vector2(0f, 0f);
        separatorRect.anchoredPosition = Vector2.zero;
        separatorRect.sizeDelta = new Vector2(1f, 0f);
        separatorRect.offsetMin = new Vector2(0f, 8f);
        separatorRect.offsetMax = Vector2.zero;
        var separator = separatorGo.AddComponent<Image>();
        separator.color = new Color(0.38f, 0.44f, 0.49f, 1f);

        _calculatorResultText = CreateCalculatorText(
            root.transform, "Result", Vector2.zero,
            Vector2.zero, 30, TextAnchor.MiddleLeft);
        var resultRect = _calculatorResultText.GetComponent<RectTransform>();
        resultRect.anchorMin = new Vector2(0.76f, 0f);
        resultRect.anchorMax = new Vector2(1f, 1f);
        resultRect.pivot = new Vector2(0f, 0f);
        resultRect.offsetMin = new Vector2(8f, 8f);
        resultRect.offsetMax = new Vector2(-8f, -8f);
        _calculatorResultText.color = new Color(0.45f, 0.9f, 0.72f);
        _calculatorResultText.text = "—";
        root.SetActive(PlayerPrefs.GetInt("MatheMonster.Settings.Calculator", 1) != 0);
    }

    private Text CreateCalculatorText(
        Transform parent, string objectName, Vector2 anchoredPosition,
        Vector2 sizeDelta, int fontSize, TextAnchor alignment)
    {
        var go = new GameObject(objectName);
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = sizeDelta;
        var label = go.AddComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = fontSize;
        label.alignment = alignment;
        label.color = Color.white;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Truncate;
        return label;
    }

    private void RefreshCalculatorResult()
    {
        if (_calculatorInput == null || _calculatorResultText == null) return;
        string expression = _calculatorInput.text;
        if (string.IsNullOrWhiteSpace(expression))
        {
            _calculatorResultText.text = "—";
            return;
        }

        var variables = new Dictionary<char, double>();
        if (BoardManager != null)
        {
            foreach (BallNumber ball in BoardManager.AllBalls())
            {
                if (ball == null || !ball.HasResolvedVariable) continue;
                if (!ball.IsPureVariableBall(out char letter)) continue;
                variables[letter] = ball.ResolvedVariableValue;
            }
        }

        if (MathEquationSolver.TryEvaluateNumericExpression(expression, variables, out double value)
            && double.IsFinite(value))
            _calculatorResultText.text = value.ToString("G", CultureInfo.InvariantCulture);
        else
            _calculatorResultText.text = "…";
    }

    private void SyncGameplaySettings()
    {
        bool miniBoardEnabled = PlayerPrefs.GetInt("MatheMonster.Settings.MiniBoard", 1) != 0;
        bool calculatorEnabled = PlayerPrefs.GetInt("MatheMonster.Settings.Calculator", 1) != 0;

        if (UiRect != null && _lastMiniBoardEnabled != miniBoardEnabled)
        {
            UiRect.gameObject.SetActive(miniBoardEnabled);
            _lastMiniBoardEnabled = miniBoardEnabled;
            _isHovered = false;
            _focusT = 0f;
            _lastAppliedFocusT = -1f;
        }

        if (UiRect != null && _lastCalculatorEnabled != calculatorEnabled)
        {
            // Keep the mini board in the corner when the calculator is hidden,
            // and lift it only when there is room for the calculator beneath it.
            _restingAnchoredPos = _asBottomStrip
                ? new Vector2(10f, calculatorEnabled ? 220f : 10f)
                : new Vector2(20f, calculatorEnabled ? 110f : 20f);
            UiRect.anchoredPosition = _restingAnchoredPos;
            _lastCalculatorEnabled = calculatorEnabled;
            _lastAppliedFocusT = -1f;
        }
    }

    private bool IsPointerOverCalculator()
    {
        if (_calculatorRect == null || !_calculatorRect.gameObject.activeInHierarchy ||
            PauseMenuDialog.IsOpen ||
            PlayerPrefs.GetInt("MatheMonster.Settings.Calculator", 1) == 0)
            return false;

        return RectTransformUtility.RectangleContainsScreenPoint(
            _calculatorRect, Input.mousePosition, null);
    }

    private void UpdateCalculator()
    {
        if (_calculatorRect == null) return;
        bool enabledNow = PlayerPrefs.GetInt("MatheMonster.Settings.Calculator", 1) != 0;
        if (_calculatorRect.gameObject.activeSelf != enabledNow)
            _calculatorRect.gameObject.SetActive(enabledNow);
        if (!enabledNow || _calculatorInput == null)
        {

            _calculatorWasHovered = false;
            return;
        }
        if (PauseMenuDialog.IsOpen)
        {
            if (_calculatorInput.isFocused) _calculatorInput.DeactivateInputField();
            _calculatorWasHovered = false;

            return;
        }

        bool hovered = IsPointerOverCalculator();

        if (hovered && !_calculatorWasHovered)
        {
            _calculatorInput.Select();
            _calculatorInput.ActivateInputField();
        }
        else if (!hovered && _calculatorWasHovered)
        {
            _calculatorInput.DeactivateInputField();
        }
        _calculatorWasHovered = hovered;

        if (hovered && _calculatorInput.isFocused &&
            Input.GetKeyDown(KeyCode.Delete))
        {
            _calculatorInput.text = string.Empty;
            _calculatorInput.caretPosition = 0;
        }

        // Variables may resolve or become unresolved while the expression is unchanged.
        RefreshCalculatorResult();
    }

    
    private void Update()
    {
        SyncGameplaySettings();
        UpdateCalculator();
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
        if (_activeInstance == this) _activeInstance = null;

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