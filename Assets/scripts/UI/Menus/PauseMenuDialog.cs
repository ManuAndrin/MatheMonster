using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Modal pause dialog triggered by Esc. Two buttons:
///   Main Menu  -> loads the "MainMenu" scene
///   Quit       -> exits the game (Editor play mode or built player)
///
/// While open, exposes <see cref="IsOpen"/> so other input systems can
/// block themselves (drag, pan, spawner, wheel, lasso). Close behavior:
///   Esc           -> close
///   Click outside -> close
///   Either button -> action, then close
///
/// Re-open behavior: while the dialog is closed, pressing Esc opens it.
/// This component is created by GameSceneSetup.BuildGame() in the GameCore
/// scene and stays in the scene from that point on.
/// </summary>
public class PauseMenuDialog : MonoBehaviour
{
    public static PauseMenuDialog Instance { get; private set; }

    /// <summary>True while the modal dialog is visible.</summary>
    public static bool IsOpen => Instance != null && Instance._isOpen;

    [Header("Layout")]
    public float PanelWidth  = 480f;
    public float PanelHeight = 340f;
    public float ButtonWidth  = 300f;
    public float ButtonHeight = 56f;
    public float ButtonGap    = 16f;

    [Header("Scene flow")]
    [Tooltip("Name of the main menu scene. Must be in Build Settings.")]
    public string MainMenuSceneName = "MainMenu";

    private bool _isOpen;
        private bool _bagMenuExpanded;

    private GUIStyle _panelBoxStyle;
    private GUIStyle _titleStyle;
    private GUIStyle _buttonStyle;
    private GUIStyle _hintStyle;
    private Texture2D _dimTex;
    private Texture2D _buttonTex;
    private Texture2D _buttonHoverTex;
    private Texture2D _accentTex;
    private Texture2D _panelTex;

    // ============================================================
    // Lifecycle
    // ============================================================

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;

        SafeDestroy(_dimTex);
        SafeDestroy(_buttonTex);
        SafeDestroy(_buttonHoverTex);
        SafeDestroy(_accentTex);
        SafeDestroy(_panelTex);
    }

        private void Update()
    {
        if (!Input.GetKeyDown(KeyCode.Escape)) return;

        // If the bag panel is open, Esc closes it and leaves the pause
        // dialog open underneath. Second Esc then closes the pause dialog.
        if (BagPanelUI.IsOpen)
        {
            BagPanelUI.Instance.Close();
            return;
        }

        if (_isOpen) Close();
        else         Open();
    }

    // ============================================================
    // Public API
    // ============================================================

        public void Open()
    {
        if (_isOpen) return;
        _isOpen = true;
        _bagMenuExpanded = false;
    }

    public void Close()
    {
        if (!_isOpen) return;
        _isOpen = false;
        _bagMenuExpanded = false;
    }

    // ============================================================
    // IMGUI
    // ============================================================

    private void OnGUI()
    {
        if (!_isOpen) return;

        // If the bag editor is open, let it draw cleanly on top with no dim.
        if (BagPanelUI.IsOpen) return;

        EnsureStyles();
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _dimTex);

        Rect panel = new Rect(
            (Screen.width  - PanelWidth)  * 0.5f,
            (Screen.height - PanelHeight) * 0.5f,
            PanelWidth, PanelHeight);

        if (Event.current.type == EventType.MouseDown &&
            Event.current.button == 0 &&
            !panel.Contains(Event.current.mousePosition))
        {
            if (BagPanelUI.IsOpen)
            {
                // Bag panel owns the click while it's open.
                return;
            }
            Close();
            Event.current.Use();
            return;
        }

        GUI.Box(panel, GUIContent.none, _panelBoxStyle);

        GUI.Label(new Rect(panel.x, panel.y + 20f, panel.width, 50f),
                  "Paused", _titleStyle);

        float cx = panel.x + panel.width * 0.5f;
        float y  = panel.y + 90f;




                if (GUI.Button(new Rect(cx - ButtonWidth * 0.5f, y,
                                ButtonWidth, ButtonHeight),
                       "Main Menu", _buttonStyle))
        {
            Close();
            ReturnToMainMenu();
        }
        y += ButtonHeight + ButtonGap;

        if (!_bagMenuExpanded)
        {
            if (GUI.Button(new Rect(cx - ButtonWidth * 0.5f, y,
                                    ButtonWidth, ButtonHeight),
                           "Bag", _buttonStyle))
            {
                _bagMenuExpanded = true;
            }
        }
        else
        {
            float halfW = (ButtonWidth - 8f) * 0.5f;
            if (GUI.Button(new Rect(cx - ButtonWidth * 0.5f, y,
                                    halfW, ButtonHeight),
                           "Regular Bag", _buttonStyle))
            {
                _bagMenuExpanded = false;
                if (BagPanelUI.Instance != null) BagPanelUI.Instance.Open(BagKind.Regular);
            }
            if (GUI.Button(new Rect(cx - ButtonWidth * 0.5f + halfW + 8f, y,
                                    halfW, ButtonHeight),
                           "Monster Bag", _buttonStyle))
            {
                _bagMenuExpanded = false;
                if (BagPanelUI.Instance != null) BagPanelUI.Instance.Open(BagKind.Monster);
            }
        }
        y += ButtonHeight + ButtonGap;

        if (GUI.Button(new Rect(cx - ButtonWidth * 0.5f, y,
                                ButtonWidth, ButtonHeight),
                       "Quit", _buttonStyle))
        {
            Close();
            QuitGame();
        }




        GUI.Label(new Rect(panel.x + 20f, panel.yMax - 40f,
                           panel.width - 40f, 24f),
                  "Press Esc again to resume",
                  _hintStyle);
    }

    // ============================================================
    // Actions
    // ============================================================

    private async void ReturnToMainMenu()
    {
        // Close the multiplayer socket but keep its resume token so the player
        // can reconnect to this match during the server's 90-second grace period.
        Time.timeScale = 1f;
        PlayModeMultiplayerClient multiplayer = PlayModeMultiplayerClient.Instance;
        if (multiplayer != null)
            await multiplayer.DisconnectForMainMenuAsync();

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

    // ============================================================
    // Styles
    // ============================================================

    private void EnsureStyles()
    {
        if (_titleStyle != null) return;

        _dimTex         = SolidTex(new Color(0f, 0f, 0f, 0.6f));
        _buttonTex      = SolidTex(new Color(0.14f, 0.17f, 0.21f, 1f));
        _buttonHoverTex = SolidTex(new Color(0.18f, 0.24f, 0.30f, 1f));
        _accentTex      = SolidTex(new Color(0.12f, 0.48f, 0.42f, 1f));
        _panelTex       = SolidTex(new Color(0.10f, 0.12f, 0.14f, 0.98f));

        _panelBoxStyle = new GUIStyle(GUI.skin.box);
        _panelBoxStyle.normal.background = _panelTex;

        _titleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize  = 32,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
        };
        _titleStyle.normal.textColor = Color.white;

        _buttonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize  = 20,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
        };
        _buttonStyle.normal.background = _buttonTex;
        _buttonStyle.hover.background  = _buttonHoverTex;
        _buttonStyle.active.background = _accentTex;
        _buttonStyle.normal.textColor  = Color.white;
        _buttonStyle.hover.textColor   = Color.white;
        _buttonStyle.active.textColor  = Color.white;

        _hintStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize  = 12,
            alignment = TextAnchor.MiddleCenter,
        };
        _hintStyle.normal.textColor = new Color(0.65f, 0.70f, 0.75f);
    }

    private static Texture2D SolidTex(Color c)
    {
        var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
        t.SetPixel(0, 0, c);
        t.Apply();
        return t;
    }

    private static void SafeDestroy(Object o)
    {
        if (o != null) Destroy(o);
    }
}