using UnityEngine;

/// <summary>
/// Shared foundation for board context menus. Owns menu placement, visibility,
/// outside-click/Escape handling, and the common panel/header styling.
/// Mode-specific menus provide their own contents.
/// </summary>
public abstract class BaseMenuUI : MonoBehaviour, IShiftRightClickMenu
{
    public float menuWidth = 520f;
    public float menuHeight = 520f;

    protected bool isOpen;
    protected GridBoardManager board;
    protected Vector2Int originCell;
    protected Vector2 menuPosition;

    protected GUIStyle windowStyle;
    protected GUIStyle titleStyle;
    protected GUIStyle closeButtonStyle;

    private Texture2D _windowTexture;
    private Texture2D _closeTexture;
    private Texture2D _closeHoverTexture;
    private Texture2D _closeActiveTexture;

    public bool IsOpen => isOpen;
    public static bool BlockWheelForMenu { get; private set; }
    public static bool ShouldBlockSpawnerInput { get; protected set; }
    protected virtual bool HasModalDialog => false;

    public virtual void OpenAt(GridBoardManager targetBoard, Vector2Int cell)
    {
        if (targetBoard == null) return;
        board = targetBoard;
        originCell = cell;

        Vector2 mouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
        float x = Mathf.Clamp(mouse.x, 0f, Mathf.Max(0f, Screen.width - menuWidth));
        float y = Mathf.Clamp(mouse.y, 0f, Mathf.Max(0f, Screen.height - menuHeight));
        menuPosition = new Vector2(x, y);
        isOpen = true;
        ShouldBlockSpawnerInput = true;
        OnMenuOpened();
    }

    public virtual void Close()
    {
        if (!isOpen) return;
        isOpen = false;
        ShouldBlockSpawnerInput = true;
        BlockWheelForMenu = false;
        OnMenuClosed();
    }

    protected virtual void OnMenuOpened() { }
    protected virtual void OnMenuClosed() { }

    protected virtual void Update()
    {
        if (isOpen)
        {
            Vector2 mouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            BlockWheelForMenu = GetMenuRect().Contains(mouse) || HasModalDialog;

            if (!HasModalDialog && Input.GetKeyDown(KeyCode.Escape))
            {
                Close();
                return;
            }

            if (!HasModalDialog && Input.GetMouseButtonDown(0) && !GetMenuRect().Contains(mouse))
            {
                Close();
                return;
            }
        }
        else
        {
            BlockWheelForMenu = false;
            // Keep input suppressed for the release frame after closing, so
            // the click used to close the menu cannot also affect the board.
            if (!Input.GetMouseButton(0) && !Input.GetMouseButton(1) &&
                !Input.GetMouseButton(2) && !Input.GetMouseButtonDown(0) &&
                !Input.GetMouseButtonDown(1) && !Input.GetMouseButtonDown(2))
                ShouldBlockSpawnerInput = false;
        }
    }

    protected Rect GetMenuRect() => new Rect(menuPosition.x, menuPosition.y, menuWidth, menuHeight);

    protected void EnsureBaseStyles()
    {
        if (windowStyle != null) return;

        windowStyle = new GUIStyle(GUI.skin.box)
        { padding = new RectOffset(12, 12, 10, 12) };
        _windowTexture = MakeTexture(new Color(0.10f, 0.12f, 0.14f, 0.98f));
        windowStyle.normal.background = _windowTexture;

        titleStyle = new GUIStyle(GUI.skin.label)
        { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
        titleStyle.normal.textColor = Color.white;

        closeButtonStyle = new GUIStyle(GUI.skin.button)
        { fontSize = 12, alignment = TextAnchor.MiddleCenter };
        _closeTexture = MakeTexture(new Color(0.14f, 0.17f, 0.21f, 1f));
        _closeHoverTexture = MakeTexture(new Color(0.18f, 0.24f, 0.30f, 1f));
        _closeActiveTexture = MakeTexture(new Color(0.12f, 0.48f, 0.42f, 1f));
        closeButtonStyle.normal.background = _closeTexture;
        closeButtonStyle.hover.background = _closeHoverTexture;
        closeButtonStyle.active.background = _closeActiveTexture;
        closeButtonStyle.normal.textColor = Color.white;
        closeButtonStyle.hover.textColor = Color.white;
        closeButtonStyle.active.textColor = Color.white;
    }

    protected void DrawBaseHeader(string heading)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(heading, titleStyle, GUILayout.Height(28));
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("X", closeButtonStyle, GUILayout.Width(30), GUILayout.Height(26)))
        {
            Close();
            Event.current.Use();
        }
        GUILayout.EndHorizontal();
    }

    protected static Texture2D MakeTexture(Color color)
    {
        var texture = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
        texture.SetPixel(0, 0, color);
        texture.Apply();
        return texture;
    }

    protected virtual void OnDestroy()
    {
        if (isOpen) Close();
        ShouldBlockSpawnerInput = false;
        BlockWheelForMenu = false;
        SafeDestroy(_windowTexture);
        SafeDestroy(_closeTexture);
        SafeDestroy(_closeHoverTexture);
        SafeDestroy(_closeActiveTexture);
    }

    private static void SafeDestroy(Object obj)
    {
        if (obj == null) return;
        if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
        else UnityEngine.Object.DestroyImmediate(obj);
    }
}
