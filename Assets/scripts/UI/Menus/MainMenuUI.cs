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
    private string _selectedCustomBagId = "";
    private string _newCustomBagName = "My Bag";
    private string _renameCustomBag = "";
    private string _newBagEntryContent = "";
    private string _newBagEntryCount = "1";
    private BagKind _newCustomBagKind = BagKind.Regular;
    private Vector2 _bagEditorScroll;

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

        if (GUI.Button(new Rect(Screen.width - 104f, Screen.height - 44f, 88f, 30f), "Quit", _sideButtonStyle))
            QuitGame();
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
            Rect area = ContentArea();
            GUI.Box(area, GUIContent.none, _panelBoxStyle);
            GUI.Label(new Rect(area.x, area.y + 24f, area.width, 60f), "Play", _titleStyle);
            float buttonWidth = Mathf.Min(PanelButtonWidth, area.width - 80f);
            float y = area.y + 125f;
            DrawContentButton(area, ref y, buttonWidth, "Singleplayer", () => _playPage = PlayPage.SinglePlayer);
            DrawContentButton(area, ref y, buttonWidth, "Multiplayer", () => _playPage = PlayPage.Multiplayer);
            DrawContentButton(area, ref y, buttonWidth, "Puzzles", () => _playPage = PlayPage.Puzzles);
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
            Rect area = ContentArea();
            GUI.Box(area, GUIContent.none, _panelBoxStyle);
            GUI.Label(new Rect(area.x, area.y + 24f, area.width, 60f), "Collection", _titleStyle);
            float buttonWidth = Mathf.Min(PanelButtonWidth, area.width - 80f);
            float y = area.y + 125f;
            DrawContentButton(area, ref y, buttonWidth, "Math", () => _collectionPage = CollectionPage.Math);
            DrawContentButton(area, ref y, buttonWidth, "Bags", () => _collectionPage = CollectionPage.Bags);
            DrawContentButton(area, ref y, buttonWidth, "Tiles", () => _collectionPage = CollectionPage.Tiles);
            return;
        }
        if (_collectionPage == CollectionPage.Math)
        {
            DrawComingSoon("Math", () => _collectionPage = CollectionPage.Overview);
            return;
        }
        if (_collectionPage == CollectionPage.Bags)
        {
            DrawBagEditor();
            return;
        }
        DrawTiles();
    }

    private void DrawBagEditor()
    {
        Rect area = ContentArea();
        GUI.Box(area, GUIContent.none, _panelBoxStyle);
        float sideWidth = Mathf.Clamp(area.width * 0.34f, 230f, 330f);
        Rect side = new Rect(area.x + 14f, area.y + 14f, sideWidth, area.height - 28f);
        Rect right = new Rect(side.xMax + 14f, side.y, area.xMax - side.xMax - 42f, side.height);

        GUI.Label(new Rect(side.x, side.y, side.width, 38f), "Bags", _titleStyle);
        if (GUI.Button(new Rect(side.x, side.yMax - 44f, 130f, 36f), "← Back", _backStyle))
        {
            _collectionPage = CollectionPage.Overview;
            return;
        }

        GUILayout.BeginArea(new Rect(side.x, side.y + 46f, side.width, side.height - 100f));
        GUILayout.Label("Official Bags (read-only)", _sectionStyle);
        BagManager manager = BagManager.Instance;
        if (manager != null)
        {
            DrawOfficialBagNames("Regular", manager.Library, BagKind.Regular);
            DrawOfficialBagNames("Monster", manager.MonsterLibrary, BagKind.Monster);
        }
        else GUILayout.Label("Official bag library is not available in this scene.", _hintStyle);

        GUILayout.Space(12);
        GUILayout.Label("Your Custom Bags", _sectionStyle);
        var customBags = CustomBagLibraryStore.Bags;
        if (customBags.Count == 0) GUILayout.Label("No custom bags yet.", _hintStyle);
        foreach (var bag in customBags)
        {
            GUI.backgroundColor = bag.id == _selectedCustomBagId ? new Color(0.4f, 0.9f, 0.8f) : Color.white;
            if (GUILayout.Button(bag.displayName + "  (" + bag.kind + ")", _sideButtonStyle, GUILayout.Height(38f)))
            {
                _selectedCustomBagId = bag.id;
                _renameCustomBag = bag.displayName;
            }
            GUI.backgroundColor = Color.white;
        }
        GUILayout.EndArea();

        _bagEditorScroll = GUI.BeginScrollView(right, _bagEditorScroll,
            new Rect(0, 0, right.width - 18f, 1000f));

        GUI.Label(new Rect(18f, 12f, right.width - 50f, 34f), "Create a Custom Bag", _sectionStyle);
        GUI.Label(new Rect(18f, 52f, 92f, 28f), "Name", _hintStyle);
        _newCustomBagName = GUI.TextField(new Rect(110f, 52f, right.width - 150f, 30f), _newCustomBagName);
        GUI.Label(new Rect(18f, 90f, 92f, 28f), "Type", _hintStyle);
        if (GUI.Button(new Rect(110f, 88f, 120f, 32f), _newCustomBagKind.ToString(), _sideButtonStyle))
            _newCustomBagKind = _newCustomBagKind == BagKind.Regular ? BagKind.Monster : BagKind.Regular;
        if (GUI.Button(new Rect(242f, 88f, 120f, 32f), "Create", _panelButtonStyle))
        {
            var created = CustomBagLibraryStore.Create(_newCustomBagKind, _newCustomBagName);
            _selectedCustomBagId = created.id;
            _renameCustomBag = created.displayName;
            _newCustomBagName = "My Bag";
        }

        GUI.Box(new Rect(18f, 136f, right.width - 54f, 1f), GUIContent.none);
        var selected = CustomBagLibraryStore.Find(_selectedCustomBagId);
        if (selected != null)
        {
            GUI.Label(new Rect(18f, 152f, right.width - 50f, 34f), "Edit Custom Bag", _sectionStyle);
            _renameCustomBag = GUI.TextField(new Rect(18f, 194f, right.width - 160f, 32f), _renameCustomBag);
            if (GUI.Button(new Rect(right.width - 128f, 194f, 110f, 32f), "Save Name", _sideButtonStyle))
                CustomBagLibraryStore.Rename(selected.id, _renameCustomBag);

            GUI.Label(new Rect(18f, 238f, right.width - 50f, 28f),
                selected.kind + " Bag  •  " + selected.entries.Count + " entry types", _hintStyle);

            float rowY = 276f;
            BagManager bagManager = BagManager.Instance;
            bool isActiveBag = bagManager != null &&
                bagManager.GetActiveCustomBagId(selected.kind) == selected.id;
            if (GUI.Button(new Rect(18f, rowY, 230f, 30f),
                isActiveBag ? "Selected for Gameplay ✓" : "Use for Gameplay", _sideButtonStyle))
            {
                if (bagManager != null)
                    bagManager.RequestSelectCustomBag(selected.kind, selected.id);
            }
            rowY += 40f;
            for (int i = 0; i < selected.entries.Count; i++)
            {
                var entry = selected.entries[i];
                GUI.Label(new Rect(18f, rowY, 100f, 30f),
                    string.IsNullOrEmpty(entry.content) ? "␣" : entry.content, _hintStyle);
                GUI.Label(new Rect(120f, rowY, 70f, 30f), "× " + entry.count, _hintStyle);
                if (GUI.Button(new Rect(194f, rowY, 34f, 28f), "−", _sideButtonStyle))
                {
                    CustomBagLibraryStore.SetEntryCount(selected.id, entry.content, entry.count - 1);
                    break;
                }
                if (GUI.Button(new Rect(234f, rowY, 34f, 28f), "+", _sideButtonStyle))
                {
                    CustomBagLibraryStore.AddEntry(selected.id, entry.content, 1);
                    break;
                }
                if (GUI.Button(new Rect(274f, rowY, 34f, 28f), "×", _sideButtonStyle))
                {
                    CustomBagLibraryStore.SetEntryCount(selected.id, entry.content, 0);
                    break;
                }
                rowY += 34f;
            }

            rowY += 12f;
            GUI.Label(new Rect(18f, rowY, right.width - 50f, 28f), "Add Entry", _sectionStyle);
            rowY += 34f;
            _newBagEntryContent = GUI.TextField(new Rect(18f, rowY, 140f, 30f), _newBagEntryContent);
            _newBagEntryCount = GUI.TextField(new Rect(168f, rowY, 58f, 30f), _newBagEntryCount);
            if (GUI.Button(new Rect(236f, rowY, 90f, 30f), "Add", _sideButtonStyle) &&
                int.TryParse(_newBagEntryCount, out int count) && count > 0 &&
                !string.IsNullOrWhiteSpace(_newBagEntryContent))
            {
                CustomBagLibraryStore.AddEntry(selected.id, _newBagEntryContent, count);
                _newBagEntryContent = "";
                _newBagEntryCount = "1";
            }

            if (GUI.Button(new Rect(18f, rowY + 52f, 150f, 34f), "Delete Custom Bag", _sideButtonStyle))
            {
                CustomBagLibraryStore.Delete(selected.id);
                _selectedCustomBagId = "";
                _renameCustomBag = "";
            }
        }
        else
        {
            GUI.Label(new Rect(18f, 158f, right.width - 50f, 90f),
                "Select one of your custom bags on the left to edit it. Official bags are defaults and cannot be changed.",
                _hintStyle);
        }
        GUI.EndScrollView();
    }

    private void DrawOfficialBagNames(string label, BagLibrary library, BagKind kind)
    {
        GUILayout.Label(label + " — Official (editable: no)", _hintStyle);
        if (library == null || library.Count == 0)
        {
            GUILayout.Label("  (none assigned)", _hintStyle);
            return;
        }

        BagManager manager = BagManager.Instance;
        for (int i = 0; i < library.Count; i++)
        {
            bool active = manager != null &&
                string.IsNullOrEmpty(manager.GetActiveCustomBagId(kind)) &&
                manager.GetActiveIndex(kind) == i;
            string buttonLabel = (active ? "✓  " : "") + library.GetName(i);
            if (GUILayout.Button(buttonLabel, _sideButtonStyle, GUILayout.Height(32f)) &&
                manager != null)
                manager.RequestSelectBag(kind, i);
        }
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
        string[] descriptions =
        {
            "Monster tiles are special values recognized by MonsterRegistry and are drawn from the Monster Bag. The current registry includes values such as 42, φ, √2, √3 and √5.",
            "Operators combine or transform values. MatheMonster distinguishes directional operators from non-directional operators because they use different connection rules.",
            "The -, / and ^ tiles are directional. Their triangular tip points toward the output; the flat side faces the input. Rotating the tile changes its direction.",
            "Non-directional operator tiles use the non-directional operator shape and connection rules. They do not use the triangular facing direction.",
            "Function tiles have one output side, set by their default orientation. Their other sides are input connections.",
            "Number tiles represent numeric values. The built-in number shape uses input connections on all four sides."
        };
        _tilesScroll = GUI.BeginScrollView(right, _tilesScroll,
            new Rect(0, 0, right.width - 18f, categories.Length * sectionHeight));
        for (int i = 0; i < categories.Length; i++)
        {
            float sy = i * sectionHeight;
            GUI.Label(new Rect(24f, sy + 12f, right.width - 60f, 42f), categories[i].Trim(), _sectionStyle);
            GUI.Label(new Rect(24f, sy + 58f, right.width - 60f, 82f), descriptions[i], _hintStyle);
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

    private void DrawContentButton(Rect area, ref float y, float buttonWidth, string label, System.Action action)
    {
        Rect r = new Rect(area.center.x - buttonWidth * 0.5f, y, buttonWidth, PanelButtonHeight);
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