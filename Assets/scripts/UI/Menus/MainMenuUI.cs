using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Main menu with three permanent top-level sections: Play, Settings and Collection.
/// </summary>
public class MainMenuUI : MonoBehaviour
{
    public enum MenuScreen { Play, Settings, Collection }
    private enum PlayPage { Overview, SinglePlayer, Multiplayer, Puzzles }
    private enum CollectionPage { Overview, Math, Bags, Tiles }

    [Header("Scene flow")]
    public string GameSceneName = "GameCore";

    [Header("Layout")]
    public float TopBarButtonWidth = 240f;
    public float TopBarButtonHeight = 60f;
    public float TopBarButtonGap = 16f;
    public float TopBarMargin = 16f;
    public float PanelButtonWidth = 360f;
    public float PanelButtonHeight = 64f;
    public float PanelButtonGap = 18f;

    private MenuScreen _screen = MenuScreen.Play;
    private PlayPage _playPage = PlayPage.Overview;
    private CollectionPage _collectionPage = CollectionPage.Overview;
    private Vector2 _settingsScroll;
    private Vector2 _tilesScroll;
    private int _settingsTarget = -1;
    private int _tilesTarget = -1;

    private GUIStyle _titleStyle, _topButtonStyle, _panelButtonStyle, _backStyle;
    private GUIStyle _panelBoxStyle, _hintStyle, _sectionStyle, _sideButtonStyle;
    private Texture2D _bgTex, _buttonTex, _buttonHoverTex, _accentTex, _topBarTex;

    public void Open() { enabled = true; _screen = MenuScreen.Play; }
    public void Close() { enabled = false; }

    private void OnDestroy()
    {
        SafeDestroy(_bgTex); SafeDestroy(_buttonTex); SafeDestroy(_buttonHoverTex);
        SafeDestroy(_accentTex); SafeDestroy(_topBarTex);
    }

    private void OnGUI()
    {
        EnsureStyles();
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _bgTex);
        DrawTopBar();

        switch (_screen)
        {
            case MenuScreen.Play: DrawPlay(); break;
            case MenuScreen.Settings: DrawSettings(); break;
            case MenuScreen.Collection: DrawCollection(); break;
        }
    }

    private void DrawTopBar()
    {
        float barHeight = TopBarButtonHeight + TopBarMargin * 2f;
        GUI.DrawTexture(new Rect(0, 0, Screen.width, barHeight), _topBarTex);
        string[] labels = { "Play", "Settings", "Collection" };
        MenuScreen[] targets = { MenuScreen.Play, MenuScreen.Settings, MenuScreen.Collection };
        float available = Screen.width - TopBarMargin * 2f;
        float width = Mathf.Min(TopBarButtonWidth,
            (available - TopBarButtonGap * 2f) / 3f);
        float x = (Screen.width - (width * 3f + TopBarButtonGap * 2f)) * 0.5f;

        for (int i = 0; i < labels.Length; i++)
        {
            bool active = _screen == targets[i];
            GUI.backgroundColor = active ? new Color(0.4f, 0.9f, 0.8f) : Color.white;
            if (GUI.Button(new Rect(x, TopBarMargin, width, TopBarButtonHeight),
                labels[i], _topButtonStyle))
            {
                _screen = targets[i];
                if (_screen == MenuScreen.Play) _playPage = PlayPage.Overview;
                if (_screen == MenuScreen.Collection) _collectionPage = CollectionPage.Overview;
            }
            GUI.backgroundColor = Color.white;
            x += width + TopBarButtonGap;
        }
    }

    private void DrawPlay()
    {
        if (_playPage == PlayPage.Overview)
        {
            Rect panel = CenteredPanel(760f, 500f);
            GUI.Box(panel, GUIContent.none, _panelBoxStyle);
            GUI.Label(new Rect(panel.x, panel.y + 24f, panel.width, 60f), "Play", _titleStyle);
            float y = panel.y + 125f;
            DrawPanelButton(panel, ref y, "Singleplayer", () => _playPage = PlayPage.SinglePlayer);
            DrawPanelButton(panel, ref y, "Multiplayer", () => _playPage = PlayPage.Multiplayer);
            DrawPanelButton(panel, ref y, "Puzzles", () => _playPage = PlayPage.Puzzles);
            return;
        }

        if (_playPage == PlayPage.SinglePlayer) { DrawSinglePlayer(); return; }
        if (_playPage == PlayPage.Multiplayer) { DrawMultiplayer(); return; }
        DrawComingSoon("Puzzles", () => _playPage = PlayPage.Overview);
    }

    private void DrawSinglePlayer()
    {
        Rect panel = CenteredPanel(760f, 520f);
        GUI.Box(panel, GUIContent.none, _panelBoxStyle);
        GUI.Label(new Rect(panel.x, panel.y + 20f, panel.width, 50f), "Singleplayer", _titleStyle);
        float y = panel.y + 110f;
        DrawPanelButton(panel, ref y, "Play", () => StartGame());
        DrawPanelButton(panel, ref y, "Play (Dev)", () => StartGame(dev: true));
        DrawPanelButton(panel, ref y, "Build Mode", () => StartGame(build: true));
        GUI.Label(new Rect(panel.x + 24f, panel.yMax - 60f, panel.width - 48f, 40f),
            "Dev spawns SUM tests. Build mode starts empty for sandboxing.", _hintStyle);
        DrawBackButton(panel, () => _playPage = PlayPage.Overview);
    }

    private void DrawMultiplayer()
    {
        Rect panel = CenteredPanel(760f, 500f);
        GUI.Box(panel, GUIContent.none, _panelBoxStyle);
        GUI.Label(new Rect(panel.x, panel.y + 20f, panel.width, 50f), "Multiplayer", _titleStyle);
        float y = panel.y + 120f;
        if (PlayModeMultiplayerClient.HasSavedResumeToken())
        {
            DrawPanelButton(panel, ref y, "Reconnect to Game", () => StartGame(multiplayer: true));
            GUI.Label(new Rect(panel.x + 30f, y, panel.width - 60f, 48f),
                "Your previous game may still be available to reconnect to.", _hintStyle);
            y += 58f;
        }
        DrawPanelButton(panel, ref y, "Host / Join Match", () => StartGame(multiplayer: true));
        GUI.Label(new Rect(panel.x + 30f, panel.yMax - 115f, panel.width - 60f, 70f),
            "Host a new game, join a friend's match, or find an open custom game.", _hintStyle);
        DrawBackButton(panel, () => _playPage = PlayPage.Overview);
    }

    private void DrawSettings()
    {
        Rect area = ContentArea();
        GUI.Box(area, GUIContent.none, _panelBoxStyle);
        float sideWidth = Mathf.Clamp(area.width * 0.25f, 170f, 250f);
        Rect side = new Rect(area.x + 14f, area.y + 14f, sideWidth, area.height - 28f);
        Rect right = new Rect(side.xMax + 14f, side.y, area.xMax - side.xMax - 42f, side.height);

        GUI.Label(new Rect(side.x, side.y, side.width, 42f), "Settings", _titleStyle);
        string[] categories = { "Keybinds", "Video", "Audio", "Gameplay" };
        float y = side.y + 58f;
        for (int i = 0; i < categories.Length; i++)
        {
            if (GUI.Button(new Rect(side.x, y, side.width, 46f), categories[i], _sideButtonStyle))
                _settingsTarget = i;
            y += 54f;
        }

        float contentHeight = 4f * 190f;
        _settingsScroll = GUI.BeginScrollView(right, _settingsScroll,
            new Rect(0, 0, right.width - 18f, contentHeight));
        DrawSettingsSection(0, "Keybinds", "Keybind customization will be available here.");
        DrawSettingsSection(1, "Video", "Video settings will be available here.");
        DrawSettingsSection(2, "Audio", "Audio settings will be available here.");
        DrawSettingsSection(3, "Gameplay", "");
        GUI.Label(new Rect(24f, 3 * 190f + 76f, right.width - 60f, 28f), "Mini Board", _sectionStyle);
        DrawToggle(new Rect(24f, 3 * 190f + 110f, right.width - 60f, 32f), "Mini Board",
            "MatheMonster.Settings.MiniBoard", true);
        DrawToggle(new Rect(24f, 3 * 190f + 150f, right.width - 60f, 32f), "Calculator",
            "MatheMonster.Settings.Calculator", true);
        GUI.EndScrollView();

        if (_settingsTarget >= 0)
        {
            _settingsScroll.y = _settingsTarget * 190f;
            _settingsTarget = -1;
        }
    }

    private void DrawSettingsSection(int index, string title, string description)
    {
        float y = index * 190f;
        GUI.Label(new Rect(24f, y + 12f, 500f, 44f), title, _sectionStyle);
        if (!string.IsNullOrEmpty(description))
            GUI.Label(new Rect(24f, y + 58f, 500f, 70f), description, _hintStyle);
        GUI.Box(new Rect(20f, y + 174f, 500f, 1f), GUIContent.none);
    }

    private void DrawToggle(Rect rect, string label, string key, bool defaultValue)
    {
        bool value = PlayerPrefs.GetInt(key, defaultValue ? 1 : 0) != 0;
        bool next = GUI.Toggle(rect, value, label);
        if (next != value)
        {
            PlayerPrefs.SetInt(key, next ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    private void DrawCollection()
    {
        if (_collectionPage == CollectionPage.Overview)
        {
            Rect panel = CenteredPanel(760f, 500f);
            GUI.Box(panel, GUIContent.none, _panelBoxStyle);
            GUI.Label(new Rect(panel.x, panel.y + 24f, panel.width, 60f), "Collection", _titleStyle);
            float y = panel.y + 125f;
            DrawPanelButton(panel, ref y, "Math", () => _collectionPage = CollectionPage.Math);
            DrawPanelButton(panel, ref y, "Bags", () => _collectionPage = CollectionPage.Bags);
            DrawPanelButton(panel, ref y, "Tiles", () => _collectionPage = CollectionPage.Tiles);
            return;
        }
        if (_collectionPage == CollectionPage.Math)
        {
            DrawComingSoon("Math", () => _collectionPage = CollectionPage.Overview);
            return;
        }
        if (_collectionPage == CollectionPage.Bags)
        {
            DrawComingSoon("Bags", () => _collectionPage = CollectionPage.Overview);
            return;
        }
        DrawTiles();
    }

    private void DrawTiles()
    {
        Rect area = ContentArea();
        GUI.Box(area, GUIContent.none, _panelBoxStyle);
        float sideWidth = Mathf.Clamp(area.width * 0.25f, 170f, 250f);
        Rect side = new Rect(area.x + 14f, area.y + 14f, sideWidth, area.height - 28f);
        Rect right = new Rect(side.xMax + 14f, side.y, area.xMax - side.xMax - 42f, side.height);
        GUI.Label(new Rect(side.x, side.y, side.width, 42f), "Tiles", _titleStyle);

        string[] categories = { "Monster", "Operators", "  Directional Operators", "  Non-directional Operators", "Functions", "Numbers" };
        float y = side.y + 58f;
        for (int i = 0; i < categories.Length; i++)
        {
            if (GUI.Button(new Rect(side.x, y, side.width, 42f), categories[i], _sideButtonStyle))
                _tilesTarget = i;
            y += 48f;
        }

        const float sectionHeight = 170f;
        _tilesScroll = GUI.BeginScrollView(right, _tilesScroll,
            new Rect(0, 0, right.width - 18f, categories.Length * sectionHeight));
        for (int i = 0; i < categories.Length; i++)
        {
            float sy = i * sectionHeight;
            GUI.Label(new Rect(24f, sy + 12f, right.width - 60f, 42f), categories[i].Trim(), _sectionStyle);
            GUI.Label(new Rect(24f, sy + 58f, right.width - 60f, 82f),
                "Tile reference information will be populated from the game's tile definitions.", _hintStyle);
            GUI.Box(new Rect(20f, sy + 160f, right.width - 50f, 1f), GUIContent.none);
        }
        GUI.EndScrollView();
        if (_tilesTarget >= 0)
        {
            _tilesScroll.y = _tilesTarget * sectionHeight;
            _tilesTarget = -1;
        }
    }

    private void DrawComingSoon(string title, System.Action back)
    {
        Rect panel = CenteredPanel(760f, 360f);
        GUI.Box(panel, GUIContent.none, _panelBoxStyle);
        GUI.Label(new Rect(panel.x, panel.y + 20f, panel.width, 50f), title, _titleStyle);
        GUI.Label(new Rect(panel.x + 30f, panel.y + 130f, panel.width - 60f, 100f),
            "Coming Soon", _hintStyle);
        DrawBackButton(panel, back);
    }

    private void DrawPanelButton(Rect panel, ref float y, string label, System.Action action)
    {
        Rect r = new Rect(panel.center.x - PanelButtonWidth * 0.5f, y, PanelButtonWidth, PanelButtonHeight);
        if (GUI.Button(r, label, _panelButtonStyle)) action();
        y += PanelButtonHeight + PanelButtonGap;
    }

    private void DrawBackButton(Rect panel, System.Action action)
    {
        if (GUI.Button(new Rect(panel.x + 20f, panel.yMax - 70f, 160f, 46f), "← Back", _backStyle))
            action();
    }

    private Rect CenteredPanel(float w, float h) =>
        new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);

    private Rect ContentArea() =>
        new Rect(24f, TopBarButtonHeight + TopBarMargin * 2f + 18f,
            Screen.width - 48f, Screen.height - TopBarButtonHeight - TopBarMargin * 2f - 42f);

    private void StartGame(bool dev = false, bool build = false, bool multiplayer = false)
    {
        PendingGameLaunch.Mode = build ? PendingGameLaunch.LaunchMode.Build
            : dev ? PendingGameLaunch.LaunchMode.Dev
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

    private void EnsureStyles()
    {
        if (_titleStyle != null) return;
        _bgTex = SolidTex(new Color(0.06f, 0.08f, 0.10f, 1f));
        _buttonTex = SolidTex(new Color(0.14f, 0.17f, 0.21f, 1f));
        _buttonHoverTex = SolidTex(new Color(0.18f, 0.24f, 0.30f, 1f));
        _accentTex = SolidTex(new Color(0.12f, 0.48f, 0.42f, 1f));
        _topBarTex = SolidTex(new Color(0.10f, 0.12f, 0.15f, 1f));
        _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 42, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        _titleStyle.normal.textColor = Color.white;
        _topButtonStyle = new GUIStyle(GUI.skin.button) { fontSize = 20, fontStyle = FontStyle.Bold };
        _panelButtonStyle = new GUIStyle(GUI.skin.button) { fontSize = 22, fontStyle = FontStyle.Bold };
        _sideButtonStyle = new GUIStyle(GUI.skin.button) { fontSize = 15, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(12, 8, 4, 4) };
        foreach (GUIStyle style in new[] { _topButtonStyle, _panelButtonStyle, _sideButtonStyle })
        {
            style.alignment = style == _sideButtonStyle ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            style.normal.background = _buttonTex; style.hover.background = _buttonHoverTex; style.active.background = _accentTex;
            style.normal.textColor = Color.white; style.hover.textColor = Color.white; style.active.textColor = Color.white;
        }
        _backStyle = new GUIStyle(_panelButtonStyle) { fontSize = 16 };
        _sectionStyle = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
        _sectionStyle.normal.textColor = new Color(0.55f, 0.85f, 0.78f);
        _panelBoxStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(12, 12, 12, 12) };
        _panelBoxStyle.normal.background = SolidTex(new Color(0.10f, 0.12f, 0.14f, 0.98f));
        _hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true, alignment = TextAnchor.MiddleLeft };
        _hintStyle.normal.textColor = new Color(0.78f, 0.82f, 0.86f);
    }

    private static Texture2D SolidTex(Color color)
    {
        var texture = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
        texture.SetPixel(0, 0, color); texture.Apply(); return texture;
    }

    private static void SafeDestroy(Object value) { if (value != null) Destroy(value); }
}