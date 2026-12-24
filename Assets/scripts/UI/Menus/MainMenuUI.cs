using System.Collections.Generic;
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
    private string _renameCustomBag = "";
    private Vector2 _bagEditorScroll;
    private int _selectedOfficialBagIndex = -1;
    private BagKind _selectedOfficialBagKind = BagKind.Regular;
    private string _bagLibrarySearch = "";
    private string _bagLibraryCategory = "All";
    private bool _bagLibraryFilterOpen;
    private Vector2 _bagAddScroll;
    private bool _isDraggingBagTile;
    private string _draggedTileContent = "";
    private string _libraryCreateInput = "";
    private readonly List<string> _generatedLibraryTiles = new List<string>();
    private bool _generatedLibraryTilesLoaded;
    [System.Serializable]
    private class GeneratedLibraryTileSave
    {
        public List<string> tiles = new List<string>();
    }
    private const string GeneratedLibraryTilesPrefsKey = "MatheMonster.GeneratedLibraryTiles";
    private Rect _regularBagDropScreenRect;
    private Rect _monsterBagDropScreenRect;
    private string _regularBagDropCustomId = "";
    private string _monsterBagDropCustomId = "";
    private string _regularBagDropReference = "";
    private string _monsterBagDropReference = "";
    private string _regularBagDropSetId = "";
    private string _monsterBagDropSetId = "";
    private Vector2 _numberBagEditorScroll;
    private Vector2 _monsterBagEditorScroll;
    private Vector2 _numberBagAddScroll;
    private Vector2 _monsterBagAddScroll;
    private string _selectedBagSetId = "default-level-one";
    private string _renameBagSetName = "My Set";
    private readonly Dictionary<string, string> _bagRenameDrafts = new Dictionary<string, string>();
    private BagKind _bagPickerKind = BagKind.Regular;
    private bool _bagPickerOpen;
    private Vector2 _bagPickerScroll;
    private bool _bagSetSelectionInitialized;
    private enum BagEditorTab { Sets, NormalBags, MonsterBags }
    private class BagLibraryTile
    {
        public string content;
    }

    private enum CopyDialogKind { None, Bag, Set }
    private CopyDialogKind _copyDialogKind;
    private string _copyDialogName = "";
    private string _copySourceBagReference = "";
    private BagKind _copySourceBagKind = BagKind.Regular;
    private string _copySourceSetId = "";
    private BagEditorTab _bagEditorTab = BagEditorTab.Sets;
    private bool _showCustomBagSets;
    private string _editingBagSetId = "";
    private bool _bagSetDetailOpen;
    private Vector2 _bagSetListScroll;
    private Vector2 _individualBagListScroll;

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

        _regularBagDropScreenRect = _monsterBagDropScreenRect = new Rect();
        _regularBagDropCustomId = _monsterBagDropCustomId = "";
        _regularBagDropReference = _monsterBagDropReference = "";
        _regularBagDropSetId = _monsterBagDropSetId = "";
        if (_copyDialogKind != CopyDialogKind.None)
        {
            DrawCopyDialog();
        }
        else
        {
            switch (_screen)
            {
                case MenuScreen.Play: DrawPlay(); break;
                case MenuScreen.Settings: DrawSettings(); break;
                case MenuScreen.Collection: DrawCollection(); break;
            }
            HandleBagTileDrop();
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
        EnsureSelectedBagSet();
        Rect panel = CenteredPanel(760f, 600f);
        GUI.Box(panel, GUIContent.none, _panelBoxStyle);
        GUI.Label(new Rect(panel.x, panel.y + 12f, panel.width, 50f), "Singleplayer", _titleStyle);
        GUI.Label(new Rect(panel.x + 28f, panel.y + 70f, panel.width - 56f, 30f),
            "Choose a Bag Set", _sectionStyle);

        var sets = BagSetLibraryStore.Sets;
        float setY = panel.y + 106f;
        float buttonGap = 8f;
        float buttonWidth = (panel.width - 72f - buttonGap) * 0.5f;
        for (int i = 0; i < sets.Count; i++)
        {
            var set = sets[i];
            if (set == null) continue;
            int row = i / 2;
            int col = i % 2;
            Rect buttonRect = new Rect(panel.x + 28f + col * (buttonWidth + buttonGap),
                setY + row * 38f, buttonWidth, 32f);
            bool selected = set.id == _selectedBagSetId;
            GUI.backgroundColor = selected ? new Color(0.4f, 0.9f, 0.8f) : Color.white;
            if (GUI.Button(buttonRect, set.displayName, _sideButtonStyle))
                SelectBagSet(set);
            GUI.backgroundColor = Color.white;
        }

        float actionsY = setY + Mathf.Max(2, (sets.Count + 1) / 2) * 42f + 8f;
        float y = actionsY;
        DrawPanelButton(panel, ref y, "Play", () => StartGame());
        DrawPanelButton(panel, ref y, "Play (Dev)", () => StartGame(dev: true));
        DrawPanelButton(panel, ref y, "Build Mode", () => StartGame(build: true));
        GUI.Label(new Rect(panel.x + 24f, panel.yMax - 54f, panel.width - 48f, 30f),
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
        EnsureSelectedBagSet();
        Rect area = ContentArea();
        GUI.Box(area, GUIContent.none, _panelBoxStyle);

        Rect tabs = new Rect(area.x + 14f, area.y + 12f, area.width - 28f, 44f);
        float tabWidth = (tabs.width - 16f) / 3f;
        DrawBagEditorTab(new Rect(tabs.x, tabs.y, tabWidth, tabs.height), "Sets", BagEditorTab.Sets);
        DrawBagEditorTab(new Rect(tabs.x + tabWidth + 8f, tabs.y, tabWidth, tabs.height), "Normal Bags", BagEditorTab.NormalBags);
        DrawBagEditorTab(new Rect(tabs.x + (tabWidth + 8f) * 2f, tabs.y, tabWidth, tabs.height), "Monster Bags", BagEditorTab.MonsterBags);

        Rect body = new Rect(area.x + 14f, tabs.yMax + 12f, area.width - 28f, area.height - (tabs.yMax - area.y) - 26f);
        if (_bagEditorTab == BagEditorTab.Sets)
            DrawBagSetsTab(body);
        else
            DrawIndividualBagsTab(body, _bagEditorTab == BagEditorTab.MonsterBags ? BagKind.Monster : BagKind.Regular);
    }

    private void DrawBagEditorTab(Rect rect, string label, BagEditorTab tab)
    {
        bool active = _bagEditorTab == tab;
        GUI.backgroundColor = active ? new Color(0.25f, 0.55f, 0.78f) : Color.white;
        if (GUI.Button(rect, label, _topButtonStyle))
        {
            _bagEditorTab = tab;
            _bagSetDetailOpen = false;
            _bagPickerOpen = false;
            _selectedCustomBagId = "";
            _selectedOfficialBagIndex = -1;
            _individualBagListScroll = Vector2.zero;
        }
        GUI.backgroundColor = Color.white;
    }

    private void DrawBagSetsTab(Rect body)
    {
        if (_bagSetDetailOpen)
        {
            DrawBagSetDetail(body);
            return;
        }

        float sideWidth = 142f;
        Rect side = new Rect(body.x, body.y, sideWidth, body.height);
        Rect list = new Rect(side.xMax + 12f, body.y, body.width - sideWidth - 12f, body.height);
        GUI.Box(side, GUIContent.none, _panelBoxStyle);
        GUI.Label(new Rect(side.x + 8f, side.y + 10f, side.width - 16f, 30f), "Sets", _sectionStyle);

        if (GUI.Button(new Rect(side.x + 8f, side.y + 54f, side.width - 16f, 40f), "Default", _sideButtonStyle))
            _bagSetListScroll.y = 0f;
        if (GUI.Button(new Rect(side.x + 8f, side.y + 102f, side.width - 16f, 40f), "Custom", _sideButtonStyle))
            _bagSetListScroll.y = _defaultBagSetSectionHeight;

        GUI.Box(list, GUIContent.none, _panelBoxStyle);
        var sets = BagSetLibraryStore.Sets;
        int defaults = 0, customs = 0;
        foreach (var set in sets)
            if (set != null) { if (set.isDefault) defaults++; else customs++; }

        float rowHeight = 112f;
        float defaultSectionHeight = 42f + defaults * rowHeight + 16f;
        _defaultBagSetSectionHeight = defaultSectionHeight;
        float totalHeight = defaultSectionHeight + 42f + customs * rowHeight + 62f;
        Rect viewport = new Rect(list.x + 8f, list.y + 8f, list.width - 16f, list.height - 16f);
        Rect view = new Rect(0f, 0f, viewport.width - 18f, Mathf.Max(viewport.height, totalHeight));
        _bagSetListScroll = GUI.BeginScrollView(viewport, _bagSetListScroll, view);

        float y = 4f;
        GUI.Label(new Rect(4f, y, view.width - 12f, 32f), "Default Sets", _sectionStyle);
        y += 38f;
        foreach (var set in sets)
        {
            if (set == null || !set.isDefault) continue;
            DrawBagSetOverviewRow(new Rect(4f, y, view.width - 12f, 102f), set);
            y += rowHeight;
        }

        y = defaultSectionHeight;
        GUI.Label(new Rect(4f, y, view.width - 12f, 32f), "Custom Sets", _sectionStyle);
        y += 38f;
        foreach (var set in sets)
        {
            if (set == null || set.isDefault) continue;
            DrawBagSetOverviewRow(new Rect(4f, y, view.width - 12f, 102f), set);
            y += rowHeight;
        }
        if (GUI.Button(new Rect(4f, y + 4f, Mathf.Min(220f, view.width - 16f), 40f), "+ New Set", _sideButtonStyle))
        {
            var created = BagSetLibraryStore.Create("My Set");
            SelectBagSet(created);
            _editingBagSetId = created.id;
            _bagSetDetailOpen = true;
            _bagPickerOpen = false;
        }
        GUI.EndScrollView();
    }

    private float _defaultBagSetSectionHeight;

    private void DrawBagSetOverviewRow(Rect rect, BagSetLibraryStore.SetData set)
    {
        if (GUI.Button(rect, GUIContent.none, _panelBoxStyle))
        {
            SelectBagSet(set);
            _editingBagSetId = set.id;
            _bagSetDetailOpen = true;
            _bagPickerOpen = false;
            return;
        }

        GUI.Label(new Rect(rect.x + 14f, rect.y + 8f, rect.width - 28f, 30f), set.displayName, _sectionStyle);
        float gap = 12f;
        float slotWidth = (rect.width - 40f - gap) * 0.5f;
        Rect normal = new Rect(rect.x + 14f, rect.y + 46f, slotWidth, 44f);
        Rect monster = new Rect(normal.xMax + gap, normal.y, slotWidth, 44f);
        DrawBagSetOverviewSlot(normal, set, BagKind.Regular, new Color(0.16f, 0.38f, 0.62f));
        DrawBagSetOverviewSlot(monster, set, BagKind.Monster, new Color(0.72f, 0.34f, 0.13f));
    }

    private void DrawBagSetOverviewSlot(Rect rect, BagSetLibraryStore.SetData set, BagKind kind, Color color)
    {
        string bagName = BagSetLibraryStore.GetBagDisplayName(set, kind);
        Color old = GUI.backgroundColor;
        GUI.backgroundColor = color;
        GUI.Box(rect, bagName, _sideButtonStyle);
        GUI.backgroundColor = old;
    }

    private void DrawBagSetDetail(Rect body)
    {
        BagSetLibraryStore.SetData set = BagSetLibraryStore.Find(_editingBagSetId);
        if (set == null)
        {
            _bagSetDetailOpen = false;
            return;
        }

        if (GUI.Button(new Rect(body.x, body.y, 92f, 34f), "← Sets", _backStyle))
        {
            _bagSetDetailOpen = false;
            _bagPickerOpen = false;
            return;
        }

        GUI.Label(new Rect(body.x + 104f, body.y, body.width - 230f, 36f), set.displayName, _sectionStyle);
        if (GUI.Button(new Rect(body.xMax - 116f, body.y, 108f, 32f), "Copy Set", _sideButtonStyle))
            BeginSetCopy(set);
        if (!set.isDefault)
        {
            if (!_bagRenameDrafts.TryGetValue(set.id, out _renameBagSetName))
                _renameBagSetName = set.displayName;
            _renameBagSetName = GUI.TextField(new Rect(body.x + 104f, body.y + 38f, body.width - 230f, 30f), _renameBagSetName);
            _bagRenameDrafts[set.id] = _renameBagSetName;
            if (GUI.Button(new Rect(body.xMax - 116f, body.y + 38f, 108f, 30f), "Rename", _sideButtonStyle))
            {
                BagSetLibraryStore.Rename(set.id, _renameBagSetName);
            }
            if (GUI.Button(new Rect(body.xMax - 116f, body.y + 74f, 108f, 30f), "Delete Set", _sideButtonStyle))
            {
                BagSetLibraryStore.Delete(set.id);
                SelectBagSet(BagSetLibraryStore.Find("default-level-one"));
                _editingBagSetId = "";
                _bagSetDetailOpen = false;
                return;
            }
        }

        float top = body.y + (set.isDefault ? 46f : 112f);
        float gap = 12f;
        float width = (body.width - gap * 2f) / 3f;
        Rect normal = new Rect(body.x, top, width, body.yMax - top);
        Rect monster = new Rect(normal.xMax + gap, top, width, normal.height);
        Rect library = new Rect(monster.xMax + gap, top, width, normal.height);
        DrawBagSetSidePanel(normal, set, BagKind.Regular, "Normal Bag");
        DrawBagSetSidePanel(monster, set, BagKind.Monster, "Monster Bag");
        DrawBagLibrary(library, BagManager.Instance);
    }

    private void DrawIndividualBagsTab(Rect body, BagKind kind)
    {
        BagManager manager = BagManager.Instance;
        BagLibrary library = manager == null ? null : (kind == BagKind.Monster ? manager.MonsterLibrary : manager.Library);
        string title = kind == BagKind.Monster ? "Monster Bags" : "Normal Bags";
        float leftWidth = Mathf.Clamp(body.width * 0.24f, 180f, 250f);
        Rect left = new Rect(body.x, body.y, leftWidth, body.height);
        Rect right = new Rect(left.xMax + 12f, body.y, body.width - leftWidth - 12f, body.height);
        GUI.Box(left, GUIContent.none, _panelBoxStyle);
        GUI.Label(new Rect(left.x + 10f, left.y + 8f, left.width - 20f, 32f), title, _sectionStyle);

        int officialCount = library != null ? library.Count : 0;
        int customCount = 0;
        foreach (var bag in CustomBagLibraryStore.Bags)
            if (bag != null && bag.kind == kind) customCount++;
        float rowHeight = 40f;
        float totalHeight = (officialCount + customCount + 2) * rowHeight + 74f;
        Rect listRect = new Rect(left.x + 8f, left.y + 46f, left.width - 16f, left.height - 54f);
        _individualBagListScroll = GUI.BeginScrollView(listRect, _individualBagListScroll,
            new Rect(0f, 0f, listRect.width - 18f, Mathf.Max(listRect.height, totalHeight)));
        float y = 2f;
        GUI.Label(new Rect(4f, y, listRect.width - 28f, 26f), "Official", _hintStyle);
        y += 30f;
        if (library != null)
        {
            for (int i = 0; i < library.Count; i++)
            {
                int index = i;
                bool selected = string.IsNullOrEmpty(_selectedCustomBagId) &&
                    _selectedOfficialBagKind == kind && _selectedOfficialBagIndex == index;
                GUI.backgroundColor = selected ? new Color(0.25f, 0.55f, 0.78f) : Color.white;
                if (GUI.Button(new Rect(4f, y, listRect.width - 28f, 34f), library.GetName(i), _sideButtonStyle))
                {
                    _selectedCustomBagId = "";
                    _selectedOfficialBagKind = kind;
                    _selectedOfficialBagIndex = index;
                }
                GUI.backgroundColor = Color.white;
                y += rowHeight;
            }
        }

        y += 6f;
        GUI.Label(new Rect(4f, y, listRect.width - 28f, 26f), "Custom", _hintStyle);
        y += 30f;
        foreach (var bag in CustomBagLibraryStore.Bags)
        {
            if (bag == null || bag.kind != kind) continue;
            string bagId = bag.id;
            GUI.backgroundColor = _selectedCustomBagId == bagId ? new Color(0.25f, 0.55f, 0.78f) : Color.white;
            if (GUI.Button(new Rect(4f, y, listRect.width - 28f, 34f), bag.displayName, _sideButtonStyle))
            {
                _selectedCustomBagId = bagId;
                _selectedOfficialBagKind = kind;
                _selectedOfficialBagIndex = -1;
            }
            GUI.backgroundColor = Color.white;
            y += rowHeight;
        }

        if (GUI.Button(new Rect(4f, y + 6f, listRect.width - 28f, 36f), "+ Create Bag", _sideButtonStyle))
        {
            var created = CustomBagLibraryStore.Create(kind, kind == BagKind.Monster ? "My Monster Bag" : "My Normal Bag");
            _selectedCustomBagId = created.id;
            _selectedOfficialBagKind = kind;
            _selectedOfficialBagIndex = -1;
        }
        GUI.EndScrollView();

        string savedSetId = _selectedBagSetId;
        _selectedBagSetId = "";
        DrawSelectedBagDetails(right, manager);
        _selectedBagSetId = savedSetId;
    }

    private void DrawBagSetSidePanel(Rect rect, BagSetLibraryStore.SetData set, BagKind kind, string title)
    {
        string reference = BagSetLibraryStore.GetBag(set, kind);

        // Official set contents and pairings come only from their assets.
        // They can be inspected, but not replaced, removed, or edited here.
        if (set.isDefault)
        {
            GUI.Box(rect, GUIContent.none, _panelBoxStyle);
            GUI.Label(new Rect(rect.x + 14f, rect.y + 12f, rect.width - 28f, 34f), title, _sectionStyle);
            GUI.Label(new Rect(rect.x + 16f, rect.y + 48f, rect.width - 32f, 36f),
                BagSetLibraryStore.GetBagDisplayName(set, kind), _sectionStyle);
            DrawBagSlotPreview(new Rect(rect.x + 14f, rect.y + 88f, rect.width - 28f, 76f),
                kind, reference, set);
            GUI.Label(new Rect(rect.x + 14f, rect.yMax - 44f, rect.width - 28f, 36f),
                "Official asset — read-only. Copy this set to customize it.", _hintStyle);
            return;
        }

        if (_bagPickerOpen && _bagPickerKind == kind)
        {
            DrawBagPicker(rect, set, kind);
            return;
        }

        if (string.IsNullOrEmpty(reference))
        {
            GUI.Box(rect, GUIContent.none, _panelBoxStyle);
            RegisterBagDropTarget(kind, new Rect(rect.x + 8f, rect.y + 8f, rect.width - 16f, rect.height - 16f),
                "", "", set.id);
            GUI.Label(new Rect(rect.x + 14f, rect.y + 12f, rect.width - 28f, 38f), title, _sectionStyle);
            GUI.Label(new Rect(rect.x + 16f, rect.y + 66f, rect.width - 32f, 54f),
                "This slot is empty.", _hintStyle);
            if (GUI.Button(new Rect(rect.x + 16f, rect.y + 128f, rect.width - 32f, 46f),
                "＋ Add Bag", _panelButtonStyle))
            {
                _bagPickerKind = kind;
                _bagPickerOpen = true;
            }
            return;
        }

        OpenBagReference(kind, reference);
        DrawSelectedBagDetails(rect, BagManager.Instance, false);
    }

    private void DrawBagSetButton(Rect rect, BagSetLibraryStore.SetData set)
    {
        bool selected = _selectedBagSetId == set.id;
        GUI.backgroundColor = selected ? new Color(0.4f, 0.9f, 0.8f) : Color.white;
        if (GUI.Button(rect, set.displayName, _sideButtonStyle))
            SelectBagSet(set);
        GUI.backgroundColor = Color.white;
    }

    private void EnsureSelectedBagSet()
    {
        if (_bagSetSelectionInitialized) return;

        string savedId = PlayerPrefs.GetString("SelectedBagSetId", _selectedBagSetId);
        BagSetLibraryStore.SetData selected = BagSetLibraryStore.Find(savedId);
        if (selected == null)
            selected = BagSetLibraryStore.Find("default-level-one");

        if (selected != null)
        {
            _selectedBagSetId = selected.id;
            _renameBagSetName = selected.displayName;
            ApplyBagSet(selected);
        }

        _bagSetSelectionInitialized = true;
    }

    private void SelectBagSet(BagSetLibraryStore.SetData set)
    {
        if (set == null) return;
        _selectedBagSetId = set.id;
        _renameBagSetName = set.displayName;
        PlayerPrefs.SetString("SelectedBagSetId", set.id);
        PlayerPrefs.Save();
        ApplyBagSet(set);
        _bagPickerOpen = false;
        _selectedCustomBagId = "";
        _selectedOfficialBagIndex = -1;
    }

    private void ApplyBagSet(BagSetLibraryStore.SetData set)
    {
        BagManager manager = BagManager.Instance;
        if (manager == null || manager.IsOnline || set == null) return;
        ApplyBagReference(manager, BagKind.Regular, BagSetLibraryStore.GetBag(set, BagKind.Regular));
        ApplyBagReference(manager, BagKind.Monster, BagSetLibraryStore.GetBag(set, BagKind.Monster));
    }

    private void ApplyBagReference(BagManager manager, BagKind kind, string reference)
    {
        if (string.IsNullOrEmpty(reference))
        {
            manager.RequestClearBag(kind);
            return;
        }
        if (reference.StartsWith("official:"))
        {
            int index;
            if (int.TryParse(reference.Substring("official:".Length), out index))
                manager.RequestSelectBag(kind, index);
        }
        else if (reference.StartsWith("custom:"))
        {
            manager.RequestSelectCustomBag(kind, reference.Substring("custom:".Length));
        }
    }

    private string GetBagReferenceName(BagManager manager, BagKind kind, string reference)
    {
        if (string.IsNullOrEmpty(reference)) return "Empty";
        if (reference.StartsWith("official:"))
        {
            int index;
            BagLibrary library = manager == null ? null :
                (kind == BagKind.Monster ? manager.MonsterLibrary : manager.Library);
            if (int.TryParse(reference.Substring("official:".Length), out index) &&
                library != null && index >= 0 && index < library.Count)
                return library.GetName(index);
        }
        else if (reference.StartsWith("custom:"))
        {
            var bag = CustomBagLibraryStore.Find(reference.Substring("custom:".Length));
            if (bag != null) return bag.displayName;
        }
        return "Missing Bag";
    }

    private void DrawBagSetSlot(Rect rect, BagSetLibraryStore.SetData set, BagKind kind, string title)
    {
        GUI.Box(rect, GUIContent.none, _panelBoxStyle);
        GUI.Label(new Rect(rect.x + 8f, rect.y + 8f, rect.width - 16f, 32f), title, _sectionStyle);
        string reference = BagSetLibraryStore.GetBag(set, kind);
        string bagName = BagSetLibraryStore.GetBagDisplayName(set, kind);

        if (set.isDefault)
        {
            GUI.Label(new Rect(rect.x + 12f, rect.y + 54f, rect.width - 24f, 42f), bagName, _sectionStyle);
            DrawBagSlotPreview(new Rect(rect.x + 12f, rect.y + 98f, rect.width - 24f, 72f),
                kind, reference, set);
            GUI.Label(new Rect(rect.x + 12f, rect.yMax - 42f, rect.width - 24f, 34f),
                "Official bag — read-only.", _hintStyle);
            return;
        }

        if (string.IsNullOrEmpty(reference))
        {
            GUI.Label(new Rect(rect.x + 12f, rect.y + 58f, rect.width - 24f, 42f),
                "This slot is empty.", _hintStyle);
            if (GUI.Button(new Rect(rect.x + 12f, rect.y + 108f, rect.width - 24f, 44f),
                "＋ Add Bag", _panelButtonStyle))
            {
                _bagPickerKind = kind;
                _bagPickerOpen = true;
                _selectedCustomBagId = "";
                _selectedOfficialBagIndex = -1;
            }
            return;
        }

        GUI.Label(new Rect(rect.x + 12f, rect.y + 54f, rect.width - 24f, 42f), bagName, _sectionStyle);
        DrawBagSlotPreview(new Rect(rect.x + 12f, rect.y + 98f, rect.width - 24f, 72f), kind, reference, set);
        if (GUI.Button(new Rect(rect.x + 12f, rect.y + 176f, rect.width - 24f, 34f), "Edit Bag", _sideButtonStyle))
        {
            OpenBagReference(kind, reference);
            _bagPickerOpen = false;
        }
        if (GUI.Button(new Rect(rect.x + 12f, rect.y + 214f, rect.width - 24f, 34f), "Replace Bag", _sideButtonStyle))
        {
            _bagPickerKind = kind;
            _bagPickerOpen = true;
            _selectedCustomBagId = "";
            _selectedOfficialBagIndex = -1;
        }
        if (GUI.Button(new Rect(rect.x + 12f, rect.y + 252f, rect.width - 24f, 34f), "Remove Bag", _sideButtonStyle))
        {
            BagSetLibraryStore.SetBag(set.id, kind, "");
            ApplyBagSet(set);
        }
    }

    private void OpenBagReference(BagKind kind, string reference)
    {
        _selectedOfficialBagKind = kind;
        _selectedCustomBagId = "";
        _selectedOfficialBagIndex = -1;
        if (reference.StartsWith("official:"))
            int.TryParse(reference.Substring("official:".Length), out _selectedOfficialBagIndex);
        else if (reference.StartsWith("custom:"))
        {
            _selectedCustomBagId = reference.Substring("custom:".Length);
            var custom = CustomBagLibraryStore.Find(_selectedCustomBagId);
            _renameCustomBag = custom != null ? custom.displayName : "";
        }
    }

    private void DrawBagSlotPreview(Rect rect, BagKind kind, string reference,
        BagSetLibraryStore.SetData set = null)
    {
        BagDefinition definition = set != null && set.isDefault
            ? BagSetLibraryStore.GetOfficialDefinition(set, kind)
            : null;
        CustomBagLibraryStore.CustomBagData custom = null;
        BagManager manager = BagManager.Instance;
        if (definition == null && reference.StartsWith("official:"))
        {
            int index;
            BagLibrary library = manager == null ? null :
                (kind == BagKind.Monster ? manager.MonsterLibrary : manager.Library);
            if (int.TryParse(reference.Substring("official:".Length), out index) &&
                library != null && index >= 0 && index < library.Count)
                definition = library.Get(index);
        }
        else if (reference.StartsWith("custom:"))
            custom = CustomBagLibraryStore.Find(reference.Substring("custom:".Length));

        int count = custom != null && custom.entries != null ? custom.entries.Count :
            definition != null && definition.entries != null ? definition.entries.Count : 0;
        if (count == 0)
        {
            GUI.Label(rect, "No tiles in this bag.", _hintStyle);
            return;
        }

        int shown = Mathf.Min(3, count);
        float rowWidth = rect.width / shown;
        for (int i = 0; i < shown; i++)
        {
            string content;
            int amount;
            if (custom != null)
            {
                content = custom.entries[i].content;
                amount = custom.entries[i].count;
            }
            else
            {
                content = definition.entries[i].content;
                amount = definition.entries[i].count;
            }
            DrawBallIcon(new Rect(rect.x + i * rowWidth, rect.y + 4f, 34f, 34f), content, kind);
            GUI.Label(new Rect(rect.x + i * rowWidth + 38f, rect.y + 6f,
                Mathf.Max(24f, rowWidth - 40f), 30f), amount.ToString(), _hintStyle);
        }
        if (count > shown)
            GUI.Label(new Rect(rect.x, rect.y + 42f, rect.width, 24f), "+" + (count - shown) + " more tile types", _hintStyle);
    }

    private void DrawBagPicker(Rect rect, BagSetLibraryStore.SetData set, BagKind kind)
    {
        GUI.Box(rect, GUIContent.none, _panelBoxStyle);
        GUI.Label(new Rect(rect.x + 12f, rect.y + 8f, rect.width - 124f, 36f),
            "Add " + (kind == BagKind.Monster ? "Monster" : "Number") + " Bag", _sectionStyle);
        if (GUI.Button(new Rect(rect.xMax - 104f, rect.y + 8f, 88f, 30f), "Cancel", _sideButtonStyle))
        {
            _bagPickerOpen = false;
            return;
        }

        BagManager manager = BagManager.Instance;
        BagLibrary library = manager == null ? null :
            (kind == BagKind.Monster ? manager.MonsterLibrary : manager.Library);
        int officialCount = library != null ? library.Count : 0;
        int customCount = 0;
        foreach (var bag in CustomBagLibraryStore.Bags)
            if (bag != null && bag.kind == kind) customCount++;

        Rect listRect = new Rect(rect.x + 8f, rect.y + 48f, rect.width - 16f, rect.height - 104f);
        float contentHeight = 72f + (officialCount + customCount) * 38f;
        _bagPickerScroll = GUI.BeginScrollView(listRect, _bagPickerScroll,
            new Rect(0f, 0f, listRect.width - 18f, Mathf.Max(listRect.height, contentHeight)));

        float y = 4f;
        GUI.Label(new Rect(4f, y, listRect.width - 30f, 28f), "Official Bags", _sectionStyle);
        y += 34f;
        if (library != null)
        {
            for (int i = 0; i < library.Count; i++)
            {
                int index = i;
                if (GUI.Button(new Rect(4f, y, listRect.width - 30f, 34f), library.GetName(i), _sideButtonStyle))
                {
                    string reference = "official:" + index;
                    BagSetLibraryStore.SetBag(set.id, kind, reference);
                    ApplyBagSet(set);
                    OpenBagReference(kind, reference);
                    _bagPickerOpen = false;
                }
                y += 38f;
            }
        }

        y += 8f;
        GUI.Label(new Rect(4f, y, listRect.width - 30f, 28f), "Custom Bags", _sectionStyle);
        y += 34f;
        foreach (var bag in CustomBagLibraryStore.Bags)
        {
            if (bag == null || bag.kind != kind) continue;
            string bagId = bag.id;
            if (GUI.Button(new Rect(4f, y, listRect.width - 30f, 34f), bag.displayName, _sideButtonStyle))
            {
                string reference = "custom:" + bagId;
                BagSetLibraryStore.SetBag(set.id, kind, reference);
                ApplyBagSet(set);
                OpenBagReference(kind, reference);
                _bagPickerOpen = false;
            }
            y += 38f;
        }
        GUI.EndScrollView();

        if (GUI.Button(new Rect(rect.x + 12f, rect.yMax - 48f, rect.width - 24f, 36f),
            "+ Create Empty " + (kind == BagKind.Monster ? "Monster" : "Number") + " Bag", _sideButtonStyle))
        {
            var created = CustomBagLibraryStore.Create(kind,
                kind == BagKind.Monster ? "My Monster Bag" : "My Number Bag");
            string reference = "custom:" + created.id;
            BagSetLibraryStore.SetBag(set.id, kind, reference);
            ApplyBagSet(set);
            OpenBagReference(kind, reference);
            _bagPickerOpen = false;
        }
    }

    private void DrawBagListColumn(Rect rect, string title, BagKind kind, BagLibrary library)
    {
        GUI.Box(rect, GUIContent.none, _panelBoxStyle);
        GUI.Label(new Rect(rect.x + 8f, rect.y + 8f, rect.width - 16f, 34f), title, _sectionStyle);
        Rect listRect = new Rect(rect.x + 8f, rect.y + 48f, rect.width - 16f, rect.height - 58f);
        GUILayout.BeginArea(listRect);
        if (library == null || library.Count == 0)
        {
            GUILayout.Label("No official bags available.", _hintStyle);
        }
        else
        {
            BagManager manager = BagManager.Instance;
            for (int i = 0; i < library.Count; i++)
            {
                bool selected = _selectedCustomBagId.Length == 0 &&
                    _selectedOfficialBagKind == kind && _selectedOfficialBagIndex == i;
                bool active = manager != null &&
                    string.IsNullOrEmpty(manager.GetActiveCustomBagId(kind)) &&
                    manager.GetActiveIndex(kind) == i;
                GUI.backgroundColor = selected ? new Color(0.4f, 0.9f, 0.8f) : Color.white;
                string label = (active ? "✓  " : "") + library.GetName(i);
                if (GUILayout.Button(label, _sideButtonStyle, GUILayout.Height(38f)))
                {
                    _selectedCustomBagId = "";
                    _selectedOfficialBagKind = kind;
                    _selectedOfficialBagIndex = i;
                }
                GUI.backgroundColor = Color.white;
            }
        }
        GUILayout.EndArea();
    }

    private void DrawCustomBagListColumn(Rect rect, string title, BagKind kind)
    {
        GUI.Box(rect, GUIContent.none, _panelBoxStyle);
        GUI.Label(new Rect(rect.x + 8f, rect.y + 8f, rect.width - 16f, 34f), title, _sectionStyle);
        Rect listRect = new Rect(rect.x + 8f, rect.y + 48f, rect.width - 16f, rect.height - 58f);
        GUILayout.BeginArea(listRect);
        var bags = CustomBagLibraryStore.Bags;
        bool found = false;
        foreach (var bag in bags)
        {
            if (bag == null || bag.kind != kind) continue;
            found = true;
            bool selected = bag.id == _selectedCustomBagId;
            GUI.backgroundColor = selected ? new Color(0.4f, 0.9f, 0.8f) : Color.white;
            if (GUILayout.Button(bag.displayName, _sideButtonStyle, GUILayout.Height(38f)))
            {
                _selectedCustomBagId = bag.id;
                _renameCustomBag = bag.displayName;
                _selectedOfficialBagIndex = -1;
            }
            GUI.backgroundColor = Color.white;
        }
        if (!found) GUILayout.Label("No custom bags yet.", _hintStyle);
        GUILayout.Space(10f);
        if (GUILayout.Button("+ Create " + (kind == BagKind.Monster ? "Monster" : "Number") + " Bag",
            _sideButtonStyle, GUILayout.Height(36f)))
        {
            var created = CustomBagLibraryStore.Create(kind,
                kind == BagKind.Monster ? "My Monster Bag" : "My Number Bag");
            _selectedCustomBagId = created.id;
            _renameCustomBag = created.displayName;
            _selectedOfficialBagIndex = -1;
        }
        GUILayout.EndArea();
    }

    private void DrawSelectedBagDetails(Rect right, BagManager manager, bool showLibrary = true)
    {
        GUI.Box(right, GUIContent.none, _panelBoxStyle);
        bool isCustom = !string.IsNullOrEmpty(_selectedCustomBagId);
        var custom = isCustom ? CustomBagLibraryStore.Find(_selectedCustomBagId) : null;
        BagKind kind = custom != null ? custom.kind : _selectedOfficialBagKind;
        BagDefinition official = null;
        string bagName = "";

        if (custom != null) bagName = custom.displayName;
        else if (_selectedOfficialBagIndex >= 0)
        {
            BagLibrary library = manager == null ? null :
                (kind == BagKind.Monster ? manager.MonsterLibrary : manager.Library);
            if (library != null && _selectedOfficialBagIndex < library.Count)
            {
                official = library.Get(_selectedOfficialBagIndex);
                bagName = library.GetName(_selectedOfficialBagIndex);
            }
        }

        if (string.IsNullOrEmpty(bagName))
        {
            GUI.Label(new Rect(right.x + 20f, right.y + 24f, right.width - 40f, 48f),
                "Select a bag to view its contents.", _hintStyle);
            return;
        }

        GUI.Label(new Rect(right.x + 16f, right.y + 8f, right.width - 126f, 34f), bagName, _sectionStyle);
        if (GUI.Button(new Rect(right.xMax - 102f, right.y + 8f, 86f, 28f),
            custom != null ? "Copy Bag" : "Copy to Custom", _sideButtonStyle))
        {
            string editSourceReference = custom != null
                ? "custom:" + custom.id
                : "official:" + _selectedOfficialBagIndex;
            BeginBagCopy(kind, editSourceReference, bagName);
        }
        float top = right.y + 48f;
        if (custom != null)
        {
            string renameDraft;
            if (!_bagRenameDrafts.TryGetValue(custom.id, out renameDraft)) renameDraft = custom.displayName;
            renameDraft = GUI.TextField(new Rect(right.x + 16f, top, right.width - 126f, 28f), renameDraft);
            _bagRenameDrafts[custom.id] = renameDraft;
            if (GUI.Button(new Rect(right.xMax - 102f, top, 86f, 28f), "Rename", _sideButtonStyle))
            {
                CustomBagLibraryStore.Rename(custom.id, renameDraft);
                var renamedBag = CustomBagLibraryStore.Find(custom.id);
                if (renamedBag != null) _bagRenameDrafts[custom.id] = renamedBag.displayName;
            }
            top += 34f;
        }
        else
        {
            GUI.Label(new Rect(right.x + 16f, top, right.width - 32f, 26f), "Official bag (read-only)", _hintStyle);
            top += 30f;
        }

        BagSetLibraryStore.SetData ownerSet = BagSetLibraryStore.Find(_selectedBagSetId);
        if (ownerSet != null && !ownerSet.isDefault)
        {
            if (GUI.Button(new Rect(right.x + 16f, top, 112f, 28f), "Replace Bag", _sideButtonStyle))
            {
                _bagPickerKind = kind;
                _bagPickerOpen = true;
            }
            if (GUI.Button(new Rect(right.x + 136f, top, 112f, 28f), "Remove Bag", _sideButtonStyle))
            {
                BagSetLibraryStore.SetBag(ownerSet.id, kind, "");
                ApplyBagSet(ownerSet);
                _selectedCustomBagId = "";
                _selectedOfficialBagIndex = -1;
                return;
            }
        }
        top += ownerSet != null && !ownerSet.isDefault ? 34f : 4f;

        float gap = 10f;
        float panelWidth = showLibrary ? (right.width - 30f - gap) * 0.5f : right.width - 20f;
        Rect contentsPanel = new Rect(right.x + 10f, top, panelWidth, right.yMax - top - 10f);
        Rect libraryPanel = showLibrary ? new Rect(contentsPanel.xMax + gap, top,
            right.xMax - contentsPanel.xMax - gap - 10f, contentsPanel.height) : new Rect();
        GUI.Box(contentsPanel, GUIContent.none, _panelBoxStyle);
        if (showLibrary) GUI.Box(libraryPanel, GUIContent.none, _panelBoxStyle);
        GUI.Label(new Rect(contentsPanel.x + 8f, contentsPanel.y + 6f, contentsPanel.width - 16f, 26f),
            "Contents", _sectionStyle);

        Rect rowsRect = new Rect(contentsPanel.x + 6f, contentsPanel.y + 34f,
            contentsPanel.width - 12f, contentsPanel.height - 42f);
        string sourceReference = custom != null ? "custom:" + custom.id :
            official != null ? "official:" + _selectedOfficialBagIndex : "";
        BagSetLibraryStore.SetData dropOwnerSet = BagSetLibraryStore.Find(_selectedBagSetId);
        string dropSetId = dropOwnerSet != null &&
            BagSetLibraryStore.GetBag(dropOwnerSet, kind) == sourceReference ? dropOwnerSet.id : "";
        RegisterBagDropTarget(kind, rowsRect, custom != null ? custom.id : "",
            sourceReference, dropSetId);
        int entryCount = GetSelectedEntryCount(custom, official);
        float entryRowHeight = 58f;
        Rect rowsContent = new Rect(0f, 0f, rowsRect.width - 18f,
            Mathf.Max(rowsRect.height - 4f, entryCount * entryRowHeight + 8f));
        if (kind == BagKind.Monster)
            _monsterBagEditorScroll = GUI.BeginScrollView(rowsRect, _monsterBagEditorScroll, rowsContent);
        else
            _numberBagEditorScroll = GUI.BeginScrollView(rowsRect, _numberBagEditorScroll, rowsContent);

        float rowY = 4f;
        if (custom != null && custom.entries != null)
        {
            foreach (var entry in custom.entries)
            {
                if (entry == null) continue;
                DrawBagEntryRow(new Rect(4f, rowY, rowsRect.width - 34f, 52f),
                    entry.content, entry.count, kind, true, custom.id);
                rowY += entryRowHeight;
            }
        }
        else if (official != null && official.entries != null)
        {
            foreach (var entry in official.entries)
            {
                if (entry == null) continue;
                DrawBagEntryRow(new Rect(4f, rowY, rowsRect.width - 34f, 52f),
                    entry.content, entry.count, kind, false, "");
                rowY += entryRowHeight;
            }
        }
        GUI.EndScrollView();

        if (showLibrary) DrawBagLibrary(libraryPanel, manager);
    }

    private void BeginBagCopy(BagKind kind, string reference, string sourceName)
    {
        if (string.IsNullOrEmpty(reference)) return;
        _copyDialogKind = CopyDialogKind.Bag;
        _copySourceBagKind = kind;
        _copySourceBagReference = reference;
        _copySourceSetId = "";
        _copyDialogName = "Copy of " + sourceName;
    }

    private void BeginSetCopy(BagSetLibraryStore.SetData set)
    {
        if (set == null) return;
        _copyDialogKind = CopyDialogKind.Set;
        _copySourceSetId = set.id;
        _copySourceBagReference = "";
        _copyDialogName = "Copy of " + set.displayName;
    }

    private void DrawCopyDialog()
    {
        GUI.Box(new Rect(0f, 0f, Screen.width, Screen.height), GUIContent.none);
        float width = Mathf.Min(460f, Screen.width - 40f);
        float height = 190f;
        Rect panel = new Rect((Screen.width - width) * 0.5f,
            (Screen.height - height) * 0.5f, width, height);
        GUI.Box(panel, GUIContent.none, _panelBoxStyle);
        string heading = _copyDialogKind == CopyDialogKind.Set
            ? "New Custom Set" : "New Custom Bag";
        GUI.Label(new Rect(panel.x + 20f, panel.y + 18f, panel.width - 40f, 38f),
            heading, _sectionStyle);
        GUI.Label(new Rect(panel.x + 20f, panel.y + 66f, panel.width - 40f, 24f),
            "Name", _hintStyle);
        _copyDialogName = GUI.TextField(
            new Rect(panel.x + 20f, panel.y + 92f, panel.width - 40f, 34f),
            _copyDialogName ?? "");

        float buttonWidth = 112f;
        float buttonY = panel.yMax - 48f;
        if (GUI.Button(new Rect(panel.xMax - 20f - buttonWidth, buttonY,
            buttonWidth, 34f), "Save", _sideButtonStyle))
            SaveCopyDialog();
        if (GUI.Button(new Rect(panel.xMax - 20f - buttonWidth * 2f - 10f, buttonY,
            buttonWidth, 34f), "Cancel", _sideButtonStyle))
            CancelCopyDialog();
    }

    private void CancelCopyDialog()
    {
        _copyDialogKind = CopyDialogKind.None;
        _copyDialogName = "";
        _copySourceBagReference = "";
        _copySourceSetId = "";
    }

    private void SaveCopyDialog()
    {
        string newName = (_copyDialogName ?? "").Trim();
        if (newName.Length == 0) return;

        if (_copyDialogKind == CopyDialogKind.Bag)
        {
            CustomBagLibraryStore.CustomBagData copiedBag =
                CloneBagReference(_copySourceBagKind, _copySourceBagReference, newName);
            if (copiedBag == null) return;

            string newReference = "custom:" + copiedBag.id;
            BagSetLibraryStore.SetData ownerSet = BagSetLibraryStore.Find(_selectedBagSetId);
            if (ownerSet != null &&
                BagSetLibraryStore.GetBag(ownerSet, _copySourceBagKind) == _copySourceBagReference)
            {
                BagSetLibraryStore.SetBag(ownerSet.id, _copySourceBagKind, newReference);
                ApplyBagSet(ownerSet);
            }
            else
            {
                BagManager manager = BagManager.Instance;
                if (manager != null) manager.RequestSelectCustomBag(_copySourceBagKind, copiedBag.id);
            }

            _selectedCustomBagId = copiedBag.id;
            _selectedOfficialBagIndex = -1;
            _selectedOfficialBagKind = _copySourceBagKind;
            _renameCustomBag = copiedBag.displayName;
        }
        else if (_copyDialogKind == CopyDialogKind.Set)
        {
            BagSetLibraryStore.SetData source = BagSetLibraryStore.Find(_copySourceSetId);
            if (source == null) return;
            BagSetLibraryStore.SetData copiedSet = BagSetLibraryStore.Create(newName);
            foreach (BagKind kind in new[] { BagKind.Regular, BagKind.Monster })
            {
                string sourceReference = BagSetLibraryStore.GetBag(source, kind);
                if (string.IsNullOrEmpty(sourceReference)) continue;
                CustomBagLibraryStore.CustomBagData copiedBag =
                    CloneBagReference(kind, sourceReference,
                        newName + (kind == BagKind.Monster ? " - Monster Bag" : " - Normal Bag"));
                if (copiedBag != null)
                    BagSetLibraryStore.SetBag(copiedSet.id, kind, "custom:" + copiedBag.id);
            }
            SelectBagSet(copiedSet);
            _editingBagSetId = copiedSet.id;
            _bagSetDetailOpen = true;
            _bagPickerOpen = false;
        }

        CancelCopyDialog();
    }

    private CustomBagLibraryStore.CustomBagData CloneBagReference(
        BagKind kind, string reference, string newName)
    {
        if (string.IsNullOrEmpty(reference)) return null;
        List<(string content, int count)> entries = new List<(string content, int count)>();
        if (reference.StartsWith("custom:"))
        {
            CustomBagLibraryStore.CustomBagData source =
                CustomBagLibraryStore.Find(reference.Substring("custom:".Length));
            if (source == null || source.kind != kind) return null;
            if (source.entries != null)
                foreach (var entry in source.entries)
                    if (entry != null && !string.IsNullOrEmpty(entry.content) && entry.count > 0)
                        entries.Add((entry.content, entry.count));
        }
        else if (reference.StartsWith("official:"))
        {
            int index;
            if (!int.TryParse(reference.Substring("official:".Length), out index)) return null;
            BagManager manager = BagManager.Instance;
            BagLibrary library = manager == null ? null :
                (kind == BagKind.Monster ? manager.MonsterLibrary : manager.Library);
            BagDefinition definition = library != null ? library.Get(index) : null;
            if (definition == null || definition.entries == null) return null;
            foreach (var entry in definition.entries)
                if (entry != null && !string.IsNullOrEmpty(entry.content) && entry.count > 0)
                    entries.Add((entry.content, entry.count));
        }
        else return null;

        CustomBagLibraryStore.CustomBagData copy = CustomBagLibraryStore.Create(kind, newName);
        foreach (var entry in entries)
        {
            if (!CustomBagLibraryStore.AddEntry(copy.id, entry.content, entry.count))
            {
                CustomBagLibraryStore.Delete(copy.id);
                return null;
            }
        }
        return CustomBagLibraryStore.Find(copy.id);
    }

    private void DrawBagLibrary(Rect panel, BagManager manager)
    {
        GUI.Label(new Rect(panel.x + 8f, panel.y + 6f, panel.width - 16f, 26f),
            "Library", _sectionStyle);

        float createY = panel.y + 36f;
        Rect createRect = new Rect(panel.x + 8f, createY, panel.width - 76f, 30f);
        _libraryCreateInput = GUI.TextField(createRect, _libraryCreateInput ?? "", 32);
        if (string.IsNullOrEmpty(_libraryCreateInput))
            GUI.Label(new Rect(createRect.x + 6f, createRect.y + 5f, createRect.width - 12f, 20f),
                _bagLibraryCategory == "Text" ? "Type any text..." : "Create a tile (e.g. 12, -3, root 2)", _hintStyle);
        if (GUI.Button(new Rect(panel.xMax - 62f, createY, 54f, 30f), "Add", _sideButtonStyle))
            CreateLibraryTileFromInput();

        float controlsY = createY + 36f;
        Rect searchRect = new Rect(panel.x + 8f, controlsY, panel.width - 54f, 30f);
        _bagLibrarySearch = GUI.TextField(searchRect, _bagLibrarySearch);
        if (string.IsNullOrEmpty(_bagLibrarySearch))
            GUI.Label(new Rect(searchRect.x + 6f, searchRect.y + 5f, searchRect.width - 12f, 20f),
                "Search tiles...", _hintStyle);

        Rect filterButton = new Rect(panel.xMax - 40f, controlsY, 32f, 30f);
        if (GUI.Button(filterButton, "☷", _sideButtonStyle))
            _bagLibraryFilterOpen = !_bagLibraryFilterOpen;

        string[] categories = {
            "All", "Positive Numbers", "Negative Numbers", "Irrational Numbers",
            "Fractions", "Decimals", "Imaginary Numbers", "Operators",
            "Functions", "Letters", "Text", "Monster", "Other"
        };
        if (System.Array.IndexOf(categories, _bagLibraryCategory) < 0)
            _bagLibraryCategory = "All";

        GUI.Label(new Rect(panel.x + 8f, controlsY + 34f, panel.width - 16f, 22f),
            "Filter: " + _bagLibraryCategory, _hintStyle);

        Rect listRect = new Rect(panel.x + 6f, controlsY + 58f,
            panel.width - 12f, panel.yMax - (controlsY + 58f) - 8f);
        List<BagLibraryTile> catalog = BuildBagLibraryCatalog(manager);
        catalog.RemoveAll(tile =>
            (_bagLibraryCategory != "All" && !LibraryTileMatchesCategory(tile.content, _bagLibraryCategory)) ||
            (!string.IsNullOrEmpty(_bagLibrarySearch) &&
             tile.content.IndexOf(_bagLibrarySearch, System.StringComparison.OrdinalIgnoreCase) < 0));
        float rowHeight = 54f;
        Rect view = new Rect(0f, 0f, listRect.width - 18f,
            Mathf.Max(listRect.height, catalog.Count * rowHeight + 8f));
        Vector2 scroll = _bagAddScroll;
        scroll = GUI.BeginScrollView(listRect, scroll, view);

        float y = 4f;
        foreach (BagLibraryTile tile in catalog)
        {
            Rect itemRect = new Rect(4f, y, view.width - 8f, 50f);
            GUI.Box(itemRect, GUIContent.none, _panelBoxStyle);
            DrawBallIcon(new Rect(itemRect.x + 5f, itemRect.y + 4f, 42f, 42f),
                tile.content, BagKind.Regular, neutralLibraryTile: true);
            GUI.Label(new Rect(itemRect.x + 54f, itemRect.y + 4f,
                Mathf.Max(30f, itemRect.width - 62f), 42f), tile.content, _hintStyle);

            Event current = Event.current;
            if (current.type == EventType.MouseDown && current.button == 0 && itemRect.Contains(current.mousePosition))
            {
                _isDraggingBagTile = true;
                _draggedTileContent = tile.content;
                current.Use();
            }
            y += rowHeight;
        }
        if (catalog.Count == 0)
            GUI.Label(new Rect(8f, 8f, view.width - 16f, 42f),
                "No matching tiles.", _hintStyle);

        GUI.EndScrollView();

        if (_bagLibraryFilterOpen)
        {
            float popupHeight = categories.Length * 30f + 8f;
            Rect popup = new Rect(panel.xMax - Mathf.Min(176f, panel.width - 16f) - 8f,
                controlsY + 32f, Mathf.Min(176f, panel.width - 16f), popupHeight);
            GUI.Box(popup, GUIContent.none, _panelBoxStyle);
            for (int i = 0; i < categories.Length; i++)
            {
                string category = categories[i];
                if (GUI.Button(new Rect(popup.x + 4f, popup.y + 4f + i * 30f,
                    popup.width - 8f, 28f), category, _sideButtonStyle))
                {
                    _bagLibraryCategory = category;
                    _bagLibraryFilterOpen = false;
                }
            }
        }
        _bagAddScroll = scroll;
    }

    private void CreateLibraryTileFromInput()
    {
        EnsureGeneratedLibraryTilesLoaded();
        string raw = (_libraryCreateInput ?? "").Trim();
        if (raw.Length == 0) return;

        string content = raw;
        if (_bagLibraryCategory != "Text")
        {
            content = NormalizeLibraryNumberInput(raw);
            if (string.IsNullOrEmpty(content)) return;
            BallClassification classification = BallClassifier.ClassifyMath(content);
            bool isNumber = classification.Category == BallCategory.Numbers ||
                LooksLikeIrrationalNumber(content);
            if (_bagLibraryCategory == "Positive Numbers" ||
                _bagLibraryCategory == "Negative Numbers" ||
                _bagLibraryCategory == "Irrational Numbers" ||
                _bagLibraryCategory == "Fractions" ||
                _bagLibraryCategory == "Decimals" ||
                _bagLibraryCategory == "Imaginary Numbers")
            {
                if (!isNumber || BagCatalogCategory(content) != _bagLibraryCategory) return;
            }
        }

        if (!_generatedLibraryTiles.Exists(x => string.Equals(x, content, System.StringComparison.OrdinalIgnoreCase)))
        {
            _generatedLibraryTiles.Add(content);
            SaveGeneratedLibraryTiles();
        }
        _libraryCreateInput = "";
        _bagLibrarySearch = "";
        _bagAddScroll = Vector2.zero;
    }

    private string NormalizeLibraryNumberInput(string input)
    {
        string value = (input ?? "").Trim();
        string lower = value.ToLowerInvariant();
        if (lower == "pi") return "π";
        if (lower == "phi") return "φ";
        if (lower.StartsWith("root "))
            return "√" + value.Substring(5).Trim();
        if (lower.StartsWith("sqrt "))
            return "√" + value.Substring(5).Trim();
        if (lower.StartsWith("sqrt(") && value.EndsWith(")"))
            return "√" + value.Substring(5, value.Length - 6).Trim();
        if (lower.StartsWith("root(") && value.EndsWith(")"))
            return "√" + value.Substring(5, value.Length - 6).Trim();
        return value;
    }

    private bool LooksLikeIrrationalNumber(string content)
    {
        string value = (content ?? "").Trim().ToLowerInvariant();
        return value.StartsWith("√") || value == "π" || value == "φ" ||
            value == "pi" || value == "phi" || value == "e";
    }

    private List<BagLibraryTile> BuildBagLibraryCatalog(BagManager manager)
    {
        EnsureGeneratedLibraryTilesLoaded();
        var catalog = new List<BagLibraryTile>();
        AddLibraryTiles(catalog, manager == null ? null : manager.Library);
        AddLibraryTiles(catalog, manager == null ? null : manager.MonsterLibrary);

        // Custom bags can contain arbitrary user-created tiles. Keep those
        // discoverable in the shared library regardless of which bag holds them.
        foreach (CustomBagLibraryStore.CustomBagData bag in CustomBagLibraryStore.Bags)
        {
            if (bag == null || bag.entries == null) continue;
            foreach (CustomBagLibraryStore.CustomBagEntryData entry in bag.entries)
                if (entry != null) AddUniqueLibraryTile(catalog, entry.content);
        }

        foreach (string monster in MonsterRegistry.Monsters)
            AddUniqueLibraryTile(catalog, monster);

        BallSpriteFactory factory = BallSpriteFactory.Instance;
        if (factory != null)
        {
            AddDefinitionTokens(catalog, factory.BallTypes);
            AddDefinitionTokens(catalog, factory.MonsterBallTypes);
        }

        foreach (string function in new[] { "root", "sqrt", "log", "factorial", "ln",
            "sin", "cos", "tan", "asin", "acos", "atan", "lim", "1/x" })
            AddUniqueLibraryTile(catalog, function);
        for (char letter = 'A'; letter <= 'Z'; letter++)
            AddUniqueLibraryTile(catalog, letter.ToString());

        foreach (string generated in _generatedLibraryTiles)
            AddUniqueLibraryTile(catalog, generated);

        catalog.Sort((a, b) => System.StringComparer.OrdinalIgnoreCase.Compare(a.content, b.content));
        return catalog;
    }

    private void EnsureGeneratedLibraryTilesLoaded()
    {
        if (_generatedLibraryTilesLoaded) return;
        _generatedLibraryTilesLoaded = true;
        string json = PlayerPrefs.GetString(GeneratedLibraryTilesPrefsKey, "");
        if (string.IsNullOrEmpty(json)) return;
        try
        {
            GeneratedLibraryTileSave saved = JsonUtility.FromJson<GeneratedLibraryTileSave>(json);
            if (saved == null || saved.tiles == null) return;
            foreach (string tile in saved.tiles)
                if (!string.IsNullOrWhiteSpace(tile) &&
                    !_generatedLibraryTiles.Exists(x => string.Equals(x, tile, System.StringComparison.OrdinalIgnoreCase)))
                    _generatedLibraryTiles.Add(tile.Trim());
        }
        catch (System.Exception exception)
        {
            Debug.LogWarning("[MainMenuUI] Could not load generated library tiles: " + exception.Message);
        }
    }

    private void SaveGeneratedLibraryTiles()
    {
        var saved = new GeneratedLibraryTileSave { tiles = new List<string>(_generatedLibraryTiles) };
        PlayerPrefs.SetString(GeneratedLibraryTilesPrefsKey, JsonUtility.ToJson(saved));
        PlayerPrefs.Save();
    }

    private void AddLibraryTiles(List<BagLibraryTile> catalog, BagLibrary library)
    {
        if (library == null) return;
        for (int i = 0; i < library.Count; i++)
        {
            BagDefinition definition = library.Get(i);
            if (definition == null || definition.entries == null) continue;
            foreach (var entry in definition.entries)
                if (entry != null && !string.IsNullOrWhiteSpace(entry.content))
                    AddUniqueLibraryTile(catalog, entry.content);
        }
    }

    private void AddDefinitionTokens(List<BagLibraryTile> catalog, List<BallTypeDefinition> definitions)
    {
        if (definitions == null) return;
        foreach (BallTypeDefinition definition in definitions)
        {
            if (definition == null || string.IsNullOrWhiteSpace(definition.ContentTokens)) continue;
            foreach (string token in definition.ContentTokens.Split(','))
                AddUniqueLibraryTile(catalog, token);
        }
    }

    private void AddUniqueLibraryTile(List<BagLibraryTile> catalog, string content)
    {
        if (string.IsNullOrWhiteSpace(content)) return;
        if (catalog.Exists(tile => string.Equals(tile.content, content, System.StringComparison.OrdinalIgnoreCase)))
            return;
        catalog.Add(new BagLibraryTile { content = content.Trim() });
    }

    private bool LibraryTileMatchesCategory(string content, string category)
    {
        if (category == "Monster") return MonsterRegistry.IsMonster(content);
        return BagCatalogCategory(content) == category;
    }

    private string BagCatalogCategory(string content)
    {
        string token = (content ?? "").Trim();
        if (LooksLikeIrrationalNumber(token)) return "Irrational Numbers";

        double numericValue;
        if (double.TryParse(token, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out numericValue))
        {
            if (numericValue < 0) return "Negative Numbers";
            if (token.IndexOf('.') >= 0) return "Decimals";
            return "Positive Numbers";
        }
        if (MathSyntax.IsFractionLiteral(token, out _) || MathSyntax.IsFractionBall(token))
            return "Fractions";

        BallClassification classification = BallClassifier.ClassifyMath(token);
        switch (classification.Category)
        {
            case BallCategory.Numbers:
                return classification.Subcategory == BallSubcategory.ImaginaryNumbers
                    ? "Imaginary Numbers" : "Positive Numbers";
            case BallCategory.MathOperators: return "Operators";
            case BallCategory.MathFunctions: return "Functions";
            case BallCategory.AlgebraicLetters: return "Letters";
            default:
                return BallClassifier.ClassifyText(token).Category == BallCategory.Text ? "Text" : "Other";
        }
    }

    private void RegisterBagDropTarget(BagKind kind, Rect guiRect, string customId,
        string sourceReference, string setId)
    {
        Vector2 screenPosition = GUIUtility.GUIToScreenPoint(guiRect.position);
        Rect screenRect = new Rect(screenPosition, guiRect.size);
        if (kind == BagKind.Monster)
        {
            _monsterBagDropScreenRect = screenRect;
            _monsterBagDropCustomId = customId;
            _monsterBagDropReference = sourceReference;
            _monsterBagDropSetId = setId;
        }
        else
        {
            _regularBagDropScreenRect = screenRect;
            _regularBagDropCustomId = customId;
            _regularBagDropReference = sourceReference;
            _regularBagDropSetId = setId;
        }
    }

    private void HandleBagTileDrop()
    {
        Event current = Event.current;
        if (!_isDraggingBagTile || (current.type != EventType.MouseUp && current.rawType != EventType.MouseUp)) return;

        Vector2 screenMouse = GUIUtility.GUIToScreenPoint(current.mousePosition);
        bool hitTarget = false;
        string customId = "";
        string sourceReference = "";
        string setId = "";
        BagKind destinationKind = BagKind.Regular;

        if (_regularBagDropScreenRect.Contains(screenMouse))
        {
            hitTarget = true;
            customId = _regularBagDropCustomId;
            sourceReference = _regularBagDropReference;
            setId = _regularBagDropSetId;
        }
        else if (_monsterBagDropScreenRect.Contains(screenMouse))
        {
            hitTarget = true;
            destinationKind = BagKind.Monster;
            customId = _monsterBagDropCustomId;
            sourceReference = _monsterBagDropReference;
            setId = _monsterBagDropSetId;
        }

        if (hitTarget)
        {
            if (string.IsNullOrEmpty(customId))
            {
                string bagName = destinationKind == BagKind.Monster ? "My Monster Bag" : "My Normal Bag";
                CustomBagLibraryStore.CustomBagData created = null;
                if (!string.IsNullOrEmpty(sourceReference))
                    created = CloneBagReference(destinationKind, sourceReference, bagName);
                else if (!string.IsNullOrEmpty(setId))
                    created = CustomBagLibraryStore.Create(destinationKind, bagName);

                if (created != null)
                {
                    customId = created.id;
                    if (!string.IsNullOrEmpty(setId))
                    {
                        BagSetLibraryStore.SetBag(setId, destinationKind, "custom:" + customId);
                        BagSetLibraryStore.SetData owner = BagSetLibraryStore.Find(setId);
                        if (owner != null) ApplyBagSet(owner);
                    }
                    else
                    {
                        BagManager manager = BagManager.Instance;
                        if (manager != null) manager.RequestSelectCustomBag(destinationKind, customId);
                    }
                }
            }

            if (!string.IsNullOrEmpty(customId) &&
                CustomBagLibraryStore.AddEntry(customId, _draggedTileContent, 1))
            {
                BagManager manager = BagManager.Instance;
                if (manager != null) manager.RequestSelectCustomBag(destinationKind, customId);
            }
        }

        _isDraggingBagTile = false;
        _draggedTileContent = "";
        current.Use();
    }

    private int GetSelectedEntryCount(CustomBagLibraryStore.CustomBagData custom, BagDefinition official)
    {
        if (custom != null) return custom.entries != null ? custom.entries.Count : 0;
        return official != null && official.entries != null ? official.entries.Count : 0;
    }

    private void DrawBagEntryRow(Rect rect, string content, int count, BagKind kind, bool editable, string customId)
    {
        GUI.Box(rect, GUIContent.none, _panelBoxStyle);
        float iconSize = Mathf.Min(46f, rect.height - 6f);
        DrawBallIcon(new Rect(rect.x + 4f, rect.y + (rect.height - iconSize) * 0.5f,
            iconSize, iconSize), content, kind);
        GUI.Label(new Rect(rect.xMax - 52f, rect.y + 8f, 44f, 34f),
            count.ToString(), _sectionStyle);
        if (!editable) return;
        if (GUI.Button(new Rect(rect.xMax - 106f, rect.y + 12f, 24f, 28f), "−", _sideButtonStyle))
        {
            CustomBagLibraryStore.SetEntryCount(customId, content, count - 1);
            if (BagManager.Instance != null) BagManager.Instance.RequestSelectCustomBag(kind, customId);
        }
        if (GUI.Button(new Rect(rect.xMax - 78f, rect.y + 12f, 24f, 28f), "+", _sideButtonStyle))
        {
            CustomBagLibraryStore.AddEntry(customId, content, 1);
            if (BagManager.Instance != null) BagManager.Instance.RequestSelectCustomBag(kind, customId);
        }
    }

    private void DrawBallIcon(Rect rect, string content, BagKind kind, bool neutralLibraryTile = false)
    {
        // Keep the bag/library tint consistent with the rack, but resolve the
        // sprite using the exact same content -> BallShape -> BallTypeDefinition
        // rules as TileRackUI.BuildTile.
        bool isMonster = !neutralLibraryTile && kind == BagKind.Monster;
        Color tileColor = neutralLibraryTile
            ? Color.white
            : isMonster
                ? new Color(0xE5 / 255f, 0xBE / 255f, 0x3E / 255f, 1f)
                : new Color(0x0B / 255f, 0x54 / 255f, 0x72 / 255f, 1f);

        string displayContent = (content ?? string.Empty).Trim();
        var multiDefinition = isMonster
            ? MultiBallMonsterFactory.FindDefinition(displayContent)
            : null;
        bool isMultiBall = multiDefinition != null &&
            multiDefinition.Components != null &&
            multiDefinition.Components.Count > 0;
        string spriteContent = isMultiBall
            ? multiDefinition.Components[0].Content
            : displayContent;

        BallClassification interpretation = GameModeHost.CurrentMode != null
            ? GameModeHost.CurrentMode.InterpretContent(spriteContent)
            : BallInterpreter.Interpret(spriteContent, null);
        bool isTextBall = interpretation.Category == BallCategory.Text;

        BallSpriteFactory factory = BallSpriteFactory.Instance;
        Sprite sprite = null;
        if (factory != null)
        {
            // This intentionally mirrors TileRackUI.BuildTile.
            BallShape shape = isTextBall
                ? BallShape.Text
                : BallShapes.ShapeOf(spriteContent);
            BallTypeDefinition monsterDefinition =
                isMonster && !isMultiBall
                    ? factory.FindMonsterDefinition(displayContent)
                    : null;

            if (monsterDefinition != null &&
                monsterDefinition.OverrideDefaults &&
                monsterDefinition.Sprite != null)
            {
                sprite = monsterDefinition.Sprite;
            }
            else
            {
                BallTypeDefinition definition =
                    factory.FindDefinition(spriteContent, shape);
                sprite = definition != null && definition.Sprite != null
                    ? definition.Sprite
                    : shape switch
                    {
                        BallShape.DirectionalOperatorTurn => factory.DirectionalOperatorTurn,
                        BallShape.DirectionalOperatorStraight => factory.DirectionalOperatorStraight,
                        BallShape.Function => factory.Function,
                        BallShape.NonDirectionalOperator => factory.NonDirectionalOperator,
                        BallShape.FunctionalOperator => factory.FunctionalOperator,
                        BallShape.Text => factory.Text,
                        _ => string.IsNullOrEmpty(displayContent)
                            ? factory.Empty
                            : factory.Number
                    };
            }
        }

        // Draw the actual sprite silhouette (not a square tile background),
        // exactly as the rack's Image component does with preserveAspect.
        if (sprite != null && sprite.texture != null)
        {
            Texture2D texture = sprite.texture;
            Rect textureRect = sprite.textureRect;
            Rect uvRect = new Rect(
                textureRect.x / texture.width,
                textureRect.y / texture.height,
                textureRect.width / texture.width,
                textureRect.height / texture.height);

            float maxWidth = rect.width * 0.88f;
            float maxHeight = rect.height * 0.88f;
            float aspect = sprite.rect.height > 0f
                ? sprite.rect.width / sprite.rect.height
                : 1f;
            float drawWidth = maxWidth;
            float drawHeight = drawWidth / Mathf.Max(0.01f, aspect);
            if (drawHeight > maxHeight)
            {
                drawHeight = maxHeight;
                drawWidth = drawHeight * aspect;
            }

            Rect spriteRect = new Rect(
                rect.center.x - drawWidth * 0.5f,
                rect.center.y - drawHeight * 0.5f,
                drawWidth,
                drawHeight);

            Color previousColor = GUI.color;
            GUI.color = tileColor;
            GUI.DrawTextureWithTexCoords(spriteRect, texture, uvRect, true);
            GUI.color = previousColor;
        }
        else
        {
            // Keep the tile visible if the sprite factory is not available.
            Color previousColor = GUI.color;
            GUI.color = tileColor;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previousColor;
        }

        string fullLabel = isMultiBall && multiDefinition != null
            ? multiDefinition.TypeName
            : (isTextBall ? spriteContent : BallShapes.DisplayGlyph(spriteContent));
        string label = BallLabelFormatter.ToDisplayString(fullLabel);
        if (!string.IsNullOrEmpty(label))
        {
            GUIStyle labelStyle = new GUIStyle(_sectionStyle);
            labelStyle.alignment = TextAnchor.MiddleCenter;
            labelStyle.fontSize = isMultiBall ? 12 :
                label.Length >= 5 ? 12 :
                label.Length == 4 ? 14 :
                label.Length == 3 ? 17 : 20;
            labelStyle.fontStyle = FontStyle.Bold;
            labelStyle.normal.textColor =
                (neutralLibraryTile || isMonster) ? Color.black : Color.white;

            Rect labelRect = new Rect(
                rect.x + 2f,
                rect.y + rect.height * 0.57f,
                rect.width - 4f,
                rect.height * 0.39f);
            GUI.Label(labelRect, label, labelStyle);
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