using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// IMGUI bag editor, opened from PauseMenuDialog's Bag button.
/// Draws after PauseMenuDialog (DefaultExecutionOrder). While open,
/// PauseMenuDialog hides its own panel body (but keeps _isOpen true so
/// input guards stay active). Esc closes the editor first, then pause.
///
/// Contents: bag selector, live pool listing with +/−/✕, add-entry row.
/// Clear/reset live in the in-game action strip (BagActions).
/// </summary>
[DefaultExecutionOrder(100)]
public class BagPanelUI : MonoBehaviour
{
    public static BagPanelUI Instance { get; private set; }

    public float PanelWidth  = 640f;
    public float PanelHeight = 620f;

    private bool _isOpen;
    public static bool IsOpen => Instance != null && Instance._isOpen;

    private Vector2 _poolScroll;
    private string _newEntryContent = "";
    private string _newEntryCount   = "1";
        private BagKind _currentKind = BagKind.Regular;

    private GUIStyle _panelBoxStyle;
    private GUIStyle _titleStyle;
    private GUIStyle _sectionStyle;
    private GUIStyle _buttonStyle;
    private GUIStyle _bagSelectStyle;
    private GUIStyle _bagSelectedStyle;
    private GUIStyle _rowStyle;
    private GUIStyle _countStyle;
    private GUIStyle _hintStyle;
    private GUIStyle _smallButtonStyle;
    private GUIStyle _dangerButtonStyle;
    private GUIStyle _textFieldStyle;

    private Texture2D _panelTex;
    private Texture2D _buttonTex;
    private Texture2D _buttonHoverTex;
    private Texture2D _accentTex;
    private Texture2D _dangerTex;
    private Texture2D _fieldTex;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        SafeDestroy(_panelTex);
        SafeDestroy(_buttonTex);
        SafeDestroy(_buttonHoverTex);
        SafeDestroy(_accentTex);
        SafeDestroy(_dangerTex);
        SafeDestroy(_fieldTex);
    }

        public void Open(BagKind kind)
    {
        _currentKind = kind;
        BagManager.Instance.ActiveDrawBag = kind;
        _isOpen = true;
    }

    public void Open() => Open(BagKind.Regular);

    public void Close() { if (_isOpen) _isOpen = false; }

    private void OnGUI()
    {
        if (!_isOpen) return;
                if (BagManager.Instance != null)
            BagManager.Instance.ActiveDrawBag = _currentKind;
        EnsureStyles();

        Rect panel = new Rect(
            (Screen.width  - PanelWidth)  * 0.5f,
            (Screen.height - PanelHeight) * 0.5f,
            PanelWidth, PanelHeight);

        GUI.Box(panel, GUIContent.none, _panelBoxStyle);

        GUILayout.BeginArea(new Rect(
            panel.x + 16, panel.y + 12,
            panel.width - 32, panel.height - 24));

        DrawHeader();
        DrawBagSelector();
        DrawPool();
        DrawAddRow();
        DrawFooter();

        GUILayout.EndArea();
    }

    private void DrawHeader()
    {
                GUILayout.Label(_currentKind == BagKind.Regular ? "Regular Bag" : "Monster Bag",
                        _titleStyle, GUILayout.Height(32));
        GUILayout.BeginHorizontal();
        GUILayout.Label("Bag", _titleStyle, GUILayout.Height(32));
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("Close", _smallButtonStyle,
                             GUILayout.Width(80), GUILayout.Height(28)))
        {
            Close();
            Event.current.Use();
        }
        GUILayout.EndHorizontal();
        GUILayout.Space(8);
    }

    private void DrawBagSelector()
    {
        var bagManager = BagManager.Instance;
        if (bagManager == null) return;

        var library = _currentKind == BagKind.Regular
            ? bagManager.Library
            : bagManager.MonsterLibrary;
        if (library == null)
        {
            GUILayout.Label("No BagLibrary assigned on BagManager.", _hintStyle);
            GUILayout.Space(8);
            return;
        }

        GUILayout.Label("Bag", _sectionStyle);
        GUILayout.Space(4);

        int active = bagManager.GetActiveIndex(_currentKind);
        int n = library.Count;

        const int perRow = 3;
        for (int rowStart = 0; rowStart < n; rowStart += perRow)
        {
            GUILayout.BeginHorizontal();
            for (int i = rowStart; i < rowStart + perRow && i < n; i++)
            {
                GUIStyle style = (i == active) ? _bagSelectedStyle : _bagSelectStyle;
                string label = library.GetName(i);
                if (GUILayout.Button(label, style, GUILayout.Height(32)))
                {
                    if (i != active) bagManager.RequestSelectBag(_currentKind, i);
                }
            }
            GUILayout.EndHorizontal();
        }

        if (bagManager.IsBeingEditedBySomeone)
            GUILayout.Label("(locked by another player — editing disabled)", _hintStyle);

        GUILayout.Space(10);
    }

    private void DrawPool()
    {
        var bagManager = BagManager.Instance;
        if (bagManager == null) return;

        bool canEdit = !bagManager.IsOnline &&
            !string.IsNullOrEmpty(bagManager.GetActiveCustomBagId(_currentKind));
        GUILayout.Label("Pool", _sectionStyle);
        GUILayout.Label($"{bagManager.RemainingCount(_currentKind)} balls remaining" +
            (canEdit ? "" : " — read-only"), _hintStyle);
        GUILayout.Space(4);

        _poolScroll = GUILayout.BeginScrollView(_poolScroll, GUILayout.Height(220));

        var snapshot = bagManager.GetEntriesSnapshot(_currentKind);
        if (snapshot.Count == 0)
        {
            GUILayout.Label("(empty)", _hintStyle);
        }
        else
        {
            foreach (var (content, count) in snapshot)
            {
                GUILayout.BeginHorizontal(_rowStyle);

                GUILayout.Label(string.IsNullOrEmpty(content) ? "␣" : content,
                                _countStyle, GUILayout.Width(80));
                GUILayout.Label("× " + count, _countStyle, GUILayout.Width(60));
                GUILayout.FlexibleSpace();

                if (canEdit)
                {
                    if (GUILayout.Button("−", _smallButtonStyle,
                                         GUILayout.Width(32), GUILayout.Height(28)))
                    {
                        bagManager.RequestSetEntryCount(_currentKind, content, count - 1);
                        GUIUtility.ExitGUI();
                        return;
                    }
                    if (GUILayout.Button("+", _smallButtonStyle,
                                         GUILayout.Width(32), GUILayout.Height(28)))
                    {
                        bagManager.RequestAddEntry(_currentKind, content, 1);
                        GUIUtility.ExitGUI();
                        return;
                    }
                    if (GUILayout.Button("✕", _dangerButtonStyle,
                                         GUILayout.Width(32), GUILayout.Height(28)))
                    {
                        bagManager.RequestSetEntryCount(_currentKind, content, 0);
                        GUIUtility.ExitGUI();
                        return;
                    }
                }

                GUILayout.EndHorizontal();
            }
        }

        GUILayout.EndScrollView();
        GUILayout.Space(10);
    }

    private void DrawAddRow()
    {
        var bagManager = BagManager.Instance;
        if (bagManager == null) return;

        bool canEdit = !bagManager.IsOnline &&
            !string.IsNullOrEmpty(bagManager.GetActiveCustomBagId(_currentKind));
        if (!canEdit)
        {
            GUILayout.Label(
                "Official bags are read-only. Copy an official bag to a custom bag in Collection to edit it.",
                _hintStyle);
            return;
        }

        GUILayout.Label("Add entry", _sectionStyle);
        GUILayout.Space(4);

        GUILayout.BeginHorizontal();
        GUILayout.Label("Content", _hintStyle, GUILayout.Width(70));
        _newEntryContent = GUILayout.TextField(
            _newEntryContent, _textFieldStyle, GUILayout.Width(180), GUILayout.Height(28));
        GUILayout.Space(10);
        GUILayout.Label("Count", _hintStyle, GUILayout.Width(50));
        _newEntryCount = GUILayout.TextField(
            _newEntryCount, _textFieldStyle, GUILayout.Width(70), GUILayout.Height(28));
        GUILayout.Space(10);

        if (GUILayout.Button("Add", _smallButtonStyle,
                             GUILayout.Width(80), GUILayout.Height(28)))
        {
            if (int.TryParse(_newEntryCount, out int count) && count > 0 &&
                _newEntryContent.Length > 0)
            {
                bagManager.RequestAddEntry(_currentKind, _newEntryContent, count);
                _newEntryContent = "";
                _newEntryCount = "1";
                GUIUtility.ExitGUI();
            }
        }
        GUILayout.EndHorizontal();
    }

    private void DrawFooter()
    {
        GUILayout.FlexibleSpace();
        GUILayout.Label("Press Esc to return to Pause, then Esc again to resume.",
                        _hintStyle);
    }

    private void EnsureStyles()
    {
        if (_titleStyle != null) return;

        _panelTex       = SolidTex(new Color(0.10f, 0.12f, 0.14f, 0.98f));
        _buttonTex      = SolidTex(new Color(0.14f, 0.17f, 0.21f, 1f));
        _buttonHoverTex = SolidTex(new Color(0.18f, 0.24f, 0.30f, 1f));
        _accentTex      = SolidTex(new Color(0.12f, 0.48f, 0.42f, 1f));
        _dangerTex      = SolidTex(new Color(0.55f, 0.18f, 0.20f, 1f));
        _fieldTex       = SolidTex(new Color(0.06f, 0.08f, 0.10f, 1f));

        _panelBoxStyle = new GUIStyle(GUI.skin.box);
        _panelBoxStyle.normal.background = _panelTex;

        _titleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 26, fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
        };
        _titleStyle.normal.textColor = Color.white;

        _sectionStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 15, fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
        };
        _sectionStyle.normal.textColor = new Color(0.55f, 0.85f, 0.78f);

        _buttonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
        };
        StyleButton(_buttonStyle, _buttonTex, _buttonHoverTex, _accentTex);

        _smallButtonStyle = new GUIStyle(_buttonStyle) { fontSize = 13 };
        StyleButton(_smallButtonStyle, _buttonTex, _buttonHoverTex, _accentTex);

        _dangerButtonStyle = new GUIStyle(_buttonStyle) { fontSize = 13 };
        StyleButton(_dangerButtonStyle, _dangerTex, _buttonHoverTex, _accentTex);

        _bagSelectStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 13, alignment = TextAnchor.MiddleCenter,
        };
        StyleButton(_bagSelectStyle, _buttonTex, _buttonHoverTex, _accentTex);

        _bagSelectedStyle = new GUIStyle(_bagSelectStyle);
        StyleButton(_bagSelectedStyle, _accentTex, _accentTex, _accentTex);

        _rowStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(6, 6, 3, 3) };
        _rowStyle.normal.background = _fieldTex;

        _countStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 14, alignment = TextAnchor.MiddleLeft,
        };
        _countStyle.normal.textColor = Color.white;

        _textFieldStyle = new GUIStyle(GUI.skin.textField)
        {
            fontSize = 13, alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(6, 6, 4, 4),
        };
        _textFieldStyle.normal.background = _fieldTex;
        _textFieldStyle.normal.textColor = Color.white;

        _hintStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12, wordWrap = true, alignment = TextAnchor.MiddleLeft,
        };
        _hintStyle.normal.textColor = new Color(0.70f, 0.75f, 0.78f);
    }

    private static void StyleButton(GUIStyle s, Texture2D normal, Texture2D hover, Texture2D active)
    {
        s.normal.background = normal;
        s.hover.background  = hover;
        s.active.background = active;
        s.normal.textColor  = Color.white;
        s.hover.textColor   = Color.white;
        s.active.textColor  = Color.white;
    }

    private static Texture2D SolidTex(Color c)
    {
        var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
        t.SetPixel(0, 0, c);
        t.Apply();
        return t;
    }

    private static void SafeDestroy(Object o) { if (o != null) Destroy(o); }
}