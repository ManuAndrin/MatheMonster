using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Top-level start menu. Six buttons in a row at the top:
///   Puzzle | Monster | Rules | Single Player | Multiplayer | Quit
/// Big centered title below, and a primary "Play" button in the
/// bottom-right corner that launches the game directly.
///
/// Play buttons load the GameCore scene. Nothing from the gameplay world
/// is built here — this scene is a pure menu.
/// </summary>
public class MainMenuUI : MonoBehaviour
{
    public enum MenuScreen
    {
        Root, Puzzle, Monster, Rules, SinglePlayer, Multiplayer
    }

    [Header("Scene flow")]
    [Tooltip("Name of the gameplay scene to load on Play. Must be in Build Settings.")]
    public string GameSceneName = "GameCore";

    [Header("Top bar layout")]
    public float TopBarButtonWidth  = 180f;
    public float TopBarButtonHeight = 56f;
    public float TopBarButtonGap    = 10f;
    public float TopBarMargin       = 16f;

    [Header("Panel layout")]
    public float PanelButtonWidth  = 360f;
    public float PanelButtonHeight = 64f;
    public float PanelButtonGap    = 18f;

    private MenuScreen _screen = MenuScreen.Root;
    private GUIStyle _titleStyle;
    private GUIStyle _topButtonStyle;
    private GUIStyle _panelButtonStyle;
    private GUIStyle _backStyle;
    private GUIStyle _panelBoxStyle;
    private GUIStyle _hintStyle;
    private GUIStyle _bottomPlayStyle;
    private Texture2D _bgTex;
    private Texture2D _buttonTex;
    private Texture2D _buttonHoverTex;
    private Texture2D _accentTex;
    private Texture2D _topBarTex;

    // ============================================================
    // Public API
    // ============================================================

    public void Open()  { enabled = true;  _screen = MenuScreen.Root; }
    public void Close() { enabled = false; }

    // ============================================================
    // Lifecycle
    // ============================================================

    private void OnDestroy()
    {
        SafeDestroy(_bgTex);
        SafeDestroy(_buttonTex);
        SafeDestroy(_buttonHoverTex);
        SafeDestroy(_accentTex);
        SafeDestroy(_topBarTex);
    }

    // ============================================================
    // IMGUI
    // ============================================================

    private void OnGUI()
    {
        EnsureStyles();

        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _bgTex);

        DrawTopBar();

        switch (_screen)
        {
            case MenuScreen.Root:         DrawRoot();                       break;
            case MenuScreen.Puzzle:       DrawNotImplemented("Puzzle");     break;
            case MenuScreen.Monster:      DrawNotImplemented("Monster");    break;
            case MenuScreen.Rules:        DrawRules();                      break;
            case MenuScreen.SinglePlayer: DrawSinglePlayer();               break;
            case MenuScreen.Multiplayer:  DrawMultiplayer();                break;
        }
    }

    // ------------------------------------------------------------
    // TOP BAR
    // ------------------------------------------------------------

    private void DrawTopBar()
    {
        float barHeight = TopBarButtonHeight + TopBarMargin * 2f;
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, barHeight), _topBarTex);

        var labels = new (string text, MenuScreen target)[]
        {
            ("Puzzle",        MenuScreen.Puzzle),
            ("Monster",       MenuScreen.Monster),
            ("Rules",         MenuScreen.Rules),
            ("Single Player", MenuScreen.SinglePlayer),
            ("Multiplayer",   MenuScreen.Multiplayer),
            ("Quit",          MenuScreen.Root),
        };

        int n = labels.Length;
        float sideMargin = TopBarMargin;
        float availableWidth = Screen.width - sideMargin * 2f;
        float totalGaps = (n - 1) * TopBarButtonGap;

        float fitWidth = (availableWidth - totalGaps) / n;
        float buttonWidth = Mathf.Clamp(fitWidth, 90f, TopBarButtonWidth);

        float rowWidth = n * buttonWidth + totalGaps;
        float x = (Screen.width - rowWidth) * 0.5f;
        float y = TopBarMargin;

        foreach (var (text, target) in labels)
        {
            var r = new Rect(x, y, buttonWidth, TopBarButtonHeight);

            bool isActive = (target == _screen && target != MenuScreen.Root);
            if (isActive) GUI.backgroundColor = new Color(0.4f, 0.9f, 0.8f, 1f);

            if (GUI.Button(r, text, _topButtonStyle))
            {
                if (text == "Quit") QuitGame();
                else _screen = target;
            }

            if (isActive) GUI.backgroundColor = Color.white;

            x += buttonWidth + TopBarButtonGap;
        }
    }

    // ------------------------------------------------------------
    // ROOT
    // ------------------------------------------------------------

    private void DrawRoot()
    {
        GUI.Label(
            new Rect(0f, Screen.height * 0.5f - 80f, Screen.width, 160f),
            "MatheMonster",
            _titleStyle);

        DrawBottomRightPlayButton();
    }

    private void DrawBottomRightPlayButton()
    {
        const float w = 200f;
        const float h = 60f;
        const float margin = 24f;

        var r = new Rect(
            Screen.width  - w - margin,
            Screen.height - h - margin,
            w, h);

        if (GUI.Button(r, "Play", _bottomPlayStyle))
            StartGame();
    }

    // ------------------------------------------------------------
    // NOT IMPLEMENTED placeholder
    // ------------------------------------------------------------

    private void DrawNotImplemented(string name)
    {
        Rect panel = CenteredPanel(760f, 360f);
        GUI.Box(panel, GUIContent.none, _panelBoxStyle);

        GUI.Label(new Rect(panel.x, panel.y + 20f, panel.width, 50f),
                  name, _titleStyle);

        GUI.Label(new Rect(panel.x + 30f, panel.y + 130f,
                           panel.width - 60f, 120f),
                  "Not implemented yet.",
                  _hintStyle);

        DrawBackButton(panel);
    }

    // ------------------------------------------------------------
    // SINGLE PLAYER
    // ------------------------------------------------------------

    private void DrawSinglePlayer()
    {
        Rect panel = CenteredPanel(760f, 520f);
        GUI.Box(panel, GUIContent.none, _panelBoxStyle);

        GUI.Label(new Rect(panel.x, panel.y + 20f, panel.width, 50f),
                  "Single Player", _titleStyle);

        float cx = panel.x + panel.width * 0.5f;
        float y  = panel.y + 110f;

        if (GUI.Button(new Rect(cx - PanelButtonWidth * 0.5f, y,
                                PanelButtonWidth, PanelButtonHeight),
                       "Play", _panelButtonStyle))
            StartGame();
        y += PanelButtonHeight + PanelButtonGap;

        if (GUI.Button(new Rect(cx - PanelButtonWidth * 0.5f, y,
                                PanelButtonWidth, PanelButtonHeight),
                       "Play (Dev)", _panelButtonStyle))
            StartGame(dev: true);
        y += PanelButtonHeight + PanelButtonGap;

        if (GUI.Button(new Rect(cx - PanelButtonWidth * 0.5f, y,
                                PanelButtonWidth, PanelButtonHeight),
                       "Build Mode", _panelButtonStyle))
            StartGame(build: true);

        GUI.Label(new Rect(panel.x + 20f, panel.yMax - 60f, panel.width - 40f, 40f),
                  "Dev spawns SUM tests. Build mode starts empty for sandboxing.",
                  _hintStyle);

        DrawBackButton(panel);
    }

    // ------------------------------------------------------------
    // MULTIPLAYER
    // ------------------------------------------------------------

    private void DrawMultiplayer()
    {
        Rect panel = CenteredPanel(760f, 500f);
        GUI.Box(panel, GUIContent.none, _panelBoxStyle);

        GUI.Label(new Rect(panel.x, panel.y + 20f, panel.width, 50f),
                  "Multiplayer", _titleStyle);

        float cx = panel.x + panel.width * 0.5f;
        float y = panel.y + 120f;

        if (PlayModeMultiplayerClient.HasSavedResumeToken())
        {
            if (GUI.Button(new Rect(cx - PanelButtonWidth * 0.5f, y,
                                    PanelButtonWidth, PanelButtonHeight),
                           "Reconnect to Game", _panelButtonStyle))
                StartGame(multiplayer: true);
            y += PanelButtonHeight + PanelButtonGap;

            GUI.Label(new Rect(panel.x + 30f, y,
                               panel.width - 60f, 48f),
                      "Your previous game is waiting for you. Reconnect is available for up to 90 seconds after disconnecting.",
                      _hintStyle);
            y += 62f;
        }

        if (GUI.Button(new Rect(cx - PanelButtonWidth * 0.5f, y,
                                PanelButtonWidth, PanelButtonHeight),
                       "Host / Join Match", _panelButtonStyle))
            StartGame(multiplayer: true);

        GUI.Label(new Rect(panel.x + 30f, panel.yMax - 115f,
                           panel.width - 60f, 70f),
                  "Host a new game, join a friend's match, or find an open custom game.",
                  _hintStyle);

        DrawBackButton(panel);
    }

    // ------------------------------------------------------------
    // RULES
    // ------------------------------------------------------------

    private void DrawRules()
    {
        Rect panel = CenteredPanel(900f, 600f);
        GUI.Box(panel, GUIContent.none, _panelBoxStyle);

        GUI.Label(new Rect(panel.x, panel.y + 20f, panel.width, 50f),
                  "Rules", _titleStyle);

        const string body =
            "Place balls on the grid to form equations.\n\n" +
            "• Numbers merge when adjacent.\n" +
            "• +, *, -, / and ^ combine operands.\n" +
            "• Triangles (-, /, ^) point at their output.\n" +
            "• Use = to split an equation into sides.\n" +
            "• Empty (blank) balls solve for their value.\n" +
            "• Variable balls (x, y, …) resolve if the equation\n" +
            "  determines a unique value.\n" +
            "• Right-click or press Space over an empty cell to\n" +
            "  spawn a blank ball and start typing.\n" +
            "• Tab cycles bracket levels on a ball (1–3).\n" +
            "• Shift+click/drag to lasso-select balls.";

        GUI.Label(new Rect(panel.x + 30f, panel.y + 90f,
                           panel.width - 60f, panel.height - 180f),
                  body, _hintStyle);

        DrawBackButton(panel);
    }

    // ------------------------------------------------------------
    // Shared helpers
    // ------------------------------------------------------------

    private void DrawBackButton(Rect panel)
    {
        var r = new Rect(panel.x + 20f, panel.yMax - 70f, 160f, 46f);
        if (GUI.Button(r, "← Back", _backStyle))
            _screen = MenuScreen.Root;
    }

    private Rect CenteredPanel(float w, float h)
    {
        return new Rect(
            (Screen.width  - w) * 0.5f,
            (Screen.height - h) * 0.5f,
            w, h);
    }

    private void StartGame(bool dev = false, bool build = false, bool multiplayer = false)
    {
        // GameCore loads the selected mode scene additively after building
        // the shared gameplay systems.
        PendingGameLaunch.Mode = build ? PendingGameLaunch.LaunchMode.Build
                              : dev   ? PendingGameLaunch.LaunchMode.Dev
                              : multiplayer ? PendingGameLaunch.LaunchMode.Multiplayer
                                            : PendingGameLaunch.LaunchMode.Play;

        SceneManager.LoadScene(GameSceneName);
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

        _bgTex          = SolidTex(new Color(0.06f, 0.08f, 0.10f, 1f));
        _buttonTex      = SolidTex(new Color(0.14f, 0.17f, 0.21f, 1f));
        _buttonHoverTex = SolidTex(new Color(0.18f, 0.24f, 0.30f, 1f));
        _accentTex      = SolidTex(new Color(0.12f, 0.48f, 0.42f, 1f));
        _topBarTex      = SolidTex(new Color(0.10f, 0.12f, 0.15f, 1f));

        _titleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize  = 72,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
        };
        _titleStyle.normal.textColor = Color.white;

        _topButtonStyle   = new GUIStyle(GUI.skin.button) { fontSize = 16, fontStyle = FontStyle.Bold };
        _panelButtonStyle = new GUIStyle(GUI.skin.button) { fontSize = 22, fontStyle = FontStyle.Bold };

        foreach (var s in new[] { _topButtonStyle, _panelButtonStyle })
        {
            s.alignment         = TextAnchor.MiddleCenter;
            s.normal.background = _buttonTex;
            s.hover.background  = _buttonHoverTex;
            s.active.background = _accentTex;
            s.normal.textColor  = Color.white;
            s.hover.textColor   = Color.white;
            s.active.textColor  = Color.white;
        }

        _backStyle = new GUIStyle(_panelButtonStyle) { fontSize = 16 };

        _bottomPlayStyle = new GUIStyle(_panelButtonStyle)
        {
            fontSize  = 26,
            fontStyle = FontStyle.Bold,
        };
        _bottomPlayStyle.normal.background = _accentTex;
        _bottomPlayStyle.hover.background  = _buttonHoverTex;
        _bottomPlayStyle.active.background = _accentTex;

        _panelBoxStyle = new GUIStyle(GUI.skin.box)
        {
            padding = new RectOffset(12, 12, 12, 12),
        };
        _panelBoxStyle.normal.background = SolidTex(new Color(0.10f, 0.12f, 0.14f, 0.98f));

        _hintStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize  = 15,
            wordWrap  = true,
            alignment = TextAnchor.UpperLeft,
        };
        _hintStyle.normal.textColor = new Color(0.78f, 0.82f, 0.86f);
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