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
    public float PanelHeight = 430f;
    public float ButtonWidth = 300f;
    public float ButtonHeight = 56f;
    public float ButtonGap = 16f;

    [Header("Scene flow")]
    public string MainMenuSceneName = "MainMenu";

    private bool _isOpen;
    private bool _showSettings;
    private int _settingsCategory = -1;
    private Vector2 _settingsScroll;
    private GUIStyle _panelBoxStyle, _titleStyle, _buttonStyle, _hintStyle;
    private GUIStyle _sectionStyle, _sideButtonStyle;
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
        if (_isOpen)
        {
            if (_showSettings) _showSettings = false;
            else Close();
        }
        else Open();
    }

    public void Open()
    {
        if (!_isOpen) _isOpen = true;
        _showSettings = false;
    }

    public void Close()
    {
        if (_isOpen) _isOpen = false;
        _showSettings = false;
    }

    private void OnGUI()
    {
        if (!_isOpen) return;
        EnsureStyles();
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _dimTex);

        if (_showSettings)
        {
            DrawSettingsPanel();
            return;
        }

        // Keep enough room for all four options and the footer, including in
        // scenes that still have an older serialized PanelHeight value.
        float menuHeight = Mathf.Max(PanelHeight, 500f);
        Rect panel = new Rect((Screen.width - PanelWidth) * 0.5f,
            (Screen.height - menuHeight) * 0.5f, PanelWidth, menuHeight);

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
            "Settings", _buttonStyle))
        {
            _showSettings = true;
            _settingsCategory = -1;
            _settingsScroll = Vector2.zero;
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

    private void DrawSettingsPanel()
    {
        float width = Mathf.Min(900f, Screen.width - 40f);
        float height = Mathf.Min(620f, Screen.height - 40f);
        Rect panel = new Rect((Screen.width - width) * 0.5f,
            (Screen.height - height) * 0.5f, width, height);
        GUI.Box(panel, GUIContent.none, _panelBoxStyle);

        GUI.Label(new Rect(panel.x + 18f, panel.y + 12f, panel.width - 36f, 48f),
            "Settings", _titleStyle);

        Rect backRect = new Rect(panel.x + 18f, panel.y + 68f, 120f, 38f);
        if (GUI.Button(backRect, "← Pause Menu", _buttonStyle))
        {
            _showSettings = false;
            return;
        }

        float bodyY = panel.y + 118f;
        float bodyHeight = panel.height - 140f;
        float sideWidth = Mathf.Clamp(width * 0.25f, 160f, 220f);
        Rect side = new Rect(panel.x + 18f, bodyY, sideWidth, bodyHeight);
        Rect right = new Rect(side.xMax + 14f, bodyY,
            panel.xMax - side.xMax - 32f, bodyHeight);

        string[] categories = { "Keybinds", "Video", "Audio", "Gameplay" };
        for (int i = 0; i < categories.Length; i++)
        {
            Rect categoryRect = new Rect(side.x, side.y + i * 52f, side.width, 44f);
            GUI.backgroundColor = _settingsCategory == i
                ? new Color(0.4f, 0.9f, 0.8f)
                : Color.white;
            if (GUI.Button(categoryRect, categories[i], _sideButtonStyle))
            {
                _settingsCategory = i;
                _settingsScroll.y = i * 190f;
            }
            GUI.backgroundColor = Color.white;
        }

        float contentWidth = Mathf.Max(100f, right.width - 18f);
        _settingsScroll = GUI.BeginScrollView(right, _settingsScroll,
            new Rect(0f, 0f, contentWidth, 4f * 190f));

        DrawSettingsSection(0, "Keybinds", "Keybind customization will be available here.", contentWidth);
        DrawSettingsSection(1, "Video", "Video settings will be available here.", contentWidth);
        DrawSettingsSection(2, "Audio", "Audio settings will be available here.", contentWidth);
        DrawSettingsSection(3, "Gameplay", "", contentWidth);

        GUI.Label(new Rect(24f, 3f * 190f + 76f, contentWidth - 24f, 28f),
            "Mini Board", _sectionStyle);
        DrawSettingsToggle(new Rect(24f, 3f * 190f + 110f, contentWidth - 24f, 32f),
            "Mini Board", "MatheMonster.Settings.MiniBoard", true);
        DrawSettingsToggle(new Rect(24f, 3f * 190f + 150f, contentWidth - 24f, 32f),
            "Calculator", "MatheMonster.Settings.Calculator", true);

        GUI.EndScrollView();
    }

    private void DrawSettingsSection(int index, string title, string description, float width)
    {
        float y = index * 190f;
        GUI.Label(new Rect(24f, y + 12f, width - 24f, 44f), title, _sectionStyle);
        if (!string.IsNullOrEmpty(description))
            GUI.Label(new Rect(24f, y + 58f, width - 40f, 70f), description, _hintStyle);
        GUI.Box(new Rect(20f, y + 174f, width - 40f, 1f), GUIContent.none);
    }

    private void DrawSettingsToggle(Rect rect, string label, string key, bool defaultValue)
    {
        bool value = PlayerPrefs.GetInt(key, defaultValue ? 1 : 0) != 0;
        bool next = GUI.Toggle(rect, value, label);
        if (next != value)
        {
            PlayerPrefs.SetInt(key, next ? 1 : 0);
            PlayerPrefs.Save();
            GUI.changed = true;
        }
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
        _hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleCenter, wordWrap = true };
        _hintStyle.normal.textColor = new Color(0.65f, 0.70f, 0.75f);
        _sectionStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
        _sectionStyle.normal.textColor = Color.white;
        _sideButtonStyle = new GUIStyle(_buttonStyle) { fontSize = 15 };
    }

    private static Texture2D SolidTex(Color color)
    {
        var texture = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
        texture.SetPixel(0, 0, color); texture.Apply(); return texture;
    }

    private static void SafeDestroy(Object value) { if (value != null) Destroy(value); }
}