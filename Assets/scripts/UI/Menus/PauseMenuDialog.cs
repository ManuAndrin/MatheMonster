using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// In-game pause dialog. Bag editing lives in the main-menu Collection now.
/// </summary>
public class PauseMenuDialog : MonoBehaviour
{
    public static PauseMenuDialog Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance._isOpen;

    [Header("Layout")]
    public float PanelWidth = 480f;
    public float PanelHeight = 360f;
    public float ButtonWidth = 300f;
    public float ButtonHeight = 56f;
    public float ButtonGap = 16f;

    [Header("Scene flow")]
    public string MainMenuSceneName = "MainMenu";

    private bool _isOpen;
    private GUIStyle _panelBoxStyle, _titleStyle, _buttonStyle, _hintStyle;
    private Texture2D _dimTex, _buttonTex, _buttonHoverTex, _accentTex, _panelTex;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        SafeDestroy(_dimTex); SafeDestroy(_buttonTex); SafeDestroy(_buttonHoverTex);
        SafeDestroy(_accentTex); SafeDestroy(_panelTex);
    }

    private void Update()
    {
        if (!Input.GetKeyDown(KeyCode.Escape)) return;
        if (_isOpen) Close();
        else Open();
    }

    public void Open() { if (!_isOpen) _isOpen = true; }
    public void Close() { if (_isOpen) _isOpen = false; }

    private void OnGUI()
    {
        if (!_isOpen) return;
        EnsureStyles();
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _dimTex);
        Rect panel = new Rect((Screen.width - PanelWidth) * 0.5f,
            (Screen.height - PanelHeight) * 0.5f, PanelWidth, PanelHeight);

        if (Event.current.type == EventType.MouseDown && Event.current.button == 0 &&
            !panel.Contains(Event.current.mousePosition))
        {
            Close(); Event.current.Use(); return;
        }

        GUI.Box(panel, GUIContent.none, _panelBoxStyle);
        GUI.Label(new Rect(panel.x, panel.y + 20f, panel.width, 50f), "Paused", _titleStyle);
        float cx = panel.center.x;
        float y = panel.y + 95f;
        if (GUI.Button(new Rect(cx - ButtonWidth * 0.5f, y, ButtonWidth, ButtonHeight),
            "Main Menu", _buttonStyle))
        {
            Close(); ReturnToMainMenu();
        }
        y += ButtonHeight + ButtonGap;
        if (GUI.Button(new Rect(cx - ButtonWidth * 0.5f, y, ButtonWidth, ButtonHeight),
            "Resume", _buttonStyle))
            Close();
        y += ButtonHeight + ButtonGap;
        if (GUI.Button(new Rect(cx - ButtonWidth * 0.5f, y, ButtonWidth, ButtonHeight),
            "Quit", _buttonStyle))
            QuitGame();

        GUI.Label(new Rect(panel.x + 20f, panel.yMax - 34f, panel.width - 40f, 24f),
            "Press Esc to resume", _hintStyle);
    }

    private async void ReturnToMainMenu()
    {
        Time.timeScale = 1f;
        PlayModeMultiplayerClient multiplayer = PlayModeMultiplayerClient.Instance;
        if (multiplayer != null) await multiplayer.DisconnectForMainMenuAsync();
        SceneManager.LoadScene(MainMenuSceneName);
    }

    private static void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void EnsureStyles()
    {
        if (_titleStyle != null) return;
        _dimTex = SolidTex(new Color(0f, 0f, 0f, 0.6f));
        _buttonTex = SolidTex(new Color(0.14f, 0.17f, 0.21f, 1f));
        _buttonHoverTex = SolidTex(new Color(0.18f, 0.24f, 0.30f, 1f));
        _accentTex = SolidTex(new Color(0.12f, 0.48f, 0.42f, 1f));
        _panelTex = SolidTex(new Color(0.10f, 0.12f, 0.14f, 0.98f));
        _panelBoxStyle = new GUIStyle(GUI.skin.box); _panelBoxStyle.normal.background = _panelTex;
        _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 32, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        _titleStyle.normal.textColor = Color.white;
        _buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        _buttonStyle.normal.background = _buttonTex; _buttonStyle.hover.background = _buttonHoverTex; _buttonStyle.active.background = _accentTex;
        _buttonStyle.normal.textColor = Color.white; _buttonStyle.hover.textColor = Color.white; _buttonStyle.active.textColor = Color.white;
        _hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleCenter };
        _hintStyle.normal.textColor = new Color(0.65f, 0.70f, 0.75f);
    }

    private static Texture2D SolidTex(Color color)
    {
        var texture = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
        texture.SetPixel(0, 0, color); texture.Apply(); return texture;
    }

    private static void SafeDestroy(Object value) { if (value != null) Destroy(value); }
}