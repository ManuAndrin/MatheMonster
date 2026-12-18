using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Runtime test menu drawn with Unity IMGUI. Right-click+Shift on a board
/// cell opens it near the cursor.
/// </summary>
public class DevMenuUI : BaseMenuUI
{
    public TestSpawner testSpawner;
    private Vector2 testListScrollPosition;
    private Vector2 categoryScrollPosition;
    private string selectedCategory = "SUM";
    private enum MainSection { Buttons, BallTest }
    private MainSection selectedSection = MainSection.BallTest;
    private Vector2 buttonScrollPosition;
    private float lockedBallLimit = 18f;

    private readonly string[] categories =
    {
        "SUM", "PRODUCT", "FUNCTIONS",
        "SYNTAX", "VALID", "STUCK", "COMPLEX", "POSITIONAL",
        "FRACTIONS", "POWERS", "EQUALS", "DANGLING", "BRACKETS3",
        "MACHINES"
    };

    private GUIStyle categoryStyle;
    private GUIStyle selectedCategoryStyle;
    private GUIStyle testButtonStyle;
    private GUIStyle expectedStyle;
    private GUIStyle actionButtonStyle;
    private GUIStyle warnStyle;

    // ---- Replace / Cancel modal ----
    private bool _confirmOpen;
    private int _confirmCollisions;
    private System.Action _confirmOnReplace;

    // ---- Save construction modal ----
    private bool _saveMonsterOpen;
    private string _newMonsterName = "New Monster";
    private string _saveMonsterError = string.Empty;

    private void Awake()
    {
        if (testSpawner == null) testSpawner = GetComponent<TestSpawner>();
        if (testSpawner == null)
            Debug.LogError("DevMenuUI needs a TestSpawner component on the same GameObject.", this);
    }

    protected override bool HasModalDialog => _confirmOpen || _saveMonsterOpen;

    // ============================================================
    // Styles
    // ============================================================

    private void EnsureStyles()
    {
        EnsureBaseStyles();
        if (categoryStyle != null) return;

        categoryStyle = new GUIStyle(GUI.skin.button)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 12,
            padding = new RectOffset(8, 6, 7, 7)
        };
        categoryStyle.normal.textColor = Color.white;

        selectedCategoryStyle = new GUIStyle(categoryStyle);
        selectedCategoryStyle.normal.background = MakeTexture(new Color(0.12f, 0.48f, 0.42f, 1f));

        testButtonStyle = new GUIStyle(GUI.skin.button)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 13,
            wordWrap = true,
            padding = new RectOffset(8, 8, 7, 7)
        };

        expectedStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 10,
            wordWrap = true
        };
        expectedStyle.normal.textColor = new Color(0.72f, 0.78f, 0.80f);

        actionButtonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 12,
            wordWrap = true,
            padding = new RectOffset(8, 8, 8, 8)
        };

        warnStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13,
            wordWrap = true
        };
        warnStyle.normal.textColor = new Color(1f, 0.72f, 0.35f);
    }

    // ============================================================
    // Drawing
    // ============================================================

    private void OnGUI()
    {
        if (!isOpen || testSpawner == null) return;

        EnsureStyles();
        Rect rect = GetMenuRect();
        GUI.Box(rect, GUIContent.none, windowStyle);

        GUILayout.BeginArea(new Rect(rect.x + 12, rect.y + 8, rect.width - 24, rect.height - 16));
        DrawHeader();
        if (_confirmOpen) DrawConfirmation();
        else if (_saveMonsterOpen) DrawSaveMonsterPrompt();
        else DrawMain();
        GUILayout.EndArea();
    }

    private void DrawHeader()
    {
        DrawBaseHeader(selectedSection == MainSection.Buttons ? "BUTTONS" : "BALL TEST");
        GUILayout.BeginHorizontal();
        if (GUILayout.Toggle(selectedSection == MainSection.Buttons, "BUTTONS", GUI.skin.button, GUILayout.Height(30))) selectedSection = MainSection.Buttons;
        if (GUILayout.Toggle(selectedSection == MainSection.BallTest, "BALL TEST", GUI.skin.button, GUILayout.Height(30))) selectedSection = MainSection.BallTest;
        GUILayout.EndHorizontal();
    }

    private void DrawMain()
    {
        GUILayout.Space(6);
        if (selectedSection == MainSection.Buttons) DrawButtonsSection();
        else DrawBallTestSection();
    }

    private void DrawButtonsSection()
    {
        buttonScrollPosition = GUILayout.BeginScrollView(buttonScrollPosition);
        GUILayout.Label("BOARD & RACK", titleStyle);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("CLEAR BOARD", actionButtonStyle, GUILayout.Height(38))) BagActions.ClearMainBoard();
        if (GUILayout.Button("CLEAR MINI", actionButtonStyle, GUILayout.Height(38))) BagActions.ClearMiniBoard();
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("CLEAR RACK", actionButtonStyle, GUILayout.Height(38))) BagActions.ClearRack();
        if (GUILayout.Button("RESET BAG", actionButtonStyle, GUILayout.Height(38))) BagActions.ResetBag();
        GUILayout.EndHorizontal();
        GUILayout.Space(10);
        GUILayout.Label("DRAW FROM BAG", titleStyle);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("REGULAR BAG", actionButtonStyle, GUILayout.Height(42))) DrawFromBag(BagKind.Regular);
        if (GUILayout.Button("MONSTER BAG", actionButtonStyle, GUILayout.Height(42))) DrawFromBag(BagKind.Monster);
        GUILayout.EndHorizontal();
        GUILayout.Space(10);
        GUILayout.Label("SELECTION & CONSTRUCTION", titleStyle);
        if (GUILayout.Button("SAVE AS MULTI-BALL MONSTER", actionButtonStyle, GUILayout.Height(38))) { _newMonsterName = "New Monster"; _saveMonsterError = string.Empty; _saveMonsterOpen = true; ShouldBlockSpawnerInput = true; }
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("COPY", actionButtonStyle, GUILayout.Height(36))) { if (board != null && LassoSelection.CopyFormation(board)) Debug.Log("[DevMenuUI] Selection copied for in-game paste."); }
        if (GUILayout.Button("COPY TO CLIPBOARD", actionButtonStyle, GUILayout.Height(36))) { if (board != null) CopyFormationToClipboard(); }
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("PASTE SELECTION", actionButtonStyle, GUILayout.Height(36))) { if (board != null) LassoSelection.PasteFormation(board, originCell); }
        if (GUILayout.Button("CUT SELECTION", actionButtonStyle, GUILayout.Height(36))) { if (board != null && LassoSelection.CopyFormation(board)) { LassoSelection.DeleteSelection(board); Debug.Log("[DevMenuUI] Selection cut."); } }
        GUILayout.EndHorizontal();
        GUILayout.Space(10);
        GUILayout.Label("BAG BALL TYPES", titleStyle);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("MAKE SELECTED MATH BALLS", actionButtonStyle, GUILayout.Height(38))) SetSelectedBagBallType(false);
        if (GUILayout.Button("MAKE SELECTED MONSTER BALLS", actionButtonStyle, GUILayout.Height(38))) SetSelectedBagBallType(true);
        GUILayout.EndHorizontal();
        GUILayout.Space(10);
        GUILayout.Label("LOCK BALLS", titleStyle);
        GUILayout.Label("Lock limit: " + Mathf.RoundToInt(lockedBallLimit));
        lockedBallLimit = GUILayout.HorizontalSlider(lockedBallLimit, 0f, 100f);
        GUILayout.Label("Placeholder: lock-limit behaviour is not currently exposed by the game code.");
        GUILayout.EndScrollView();
    }

    private void DrawFromBag(BagKind kind)
    {
        if (BagManager.Instance == null) return;
        TileRackUI rack = FindFirstObjectByType<TileRackUI>();
        if (rack == null) return;
        BagManager.Instance.RequestDraw(kind, content => { if (!string.IsNullOrEmpty(content)) rack.AddTile(content, true, kind == BagKind.Monster); });
    }

    private void DrawBallTestSection()
    {
        GUILayout.BeginHorizontal();
        GUILayout.BeginVertical(GUILayout.Width(150));
        if (GUILayout.Button("SPAWN ALL TESTS", actionButtonStyle, GUILayout.MinHeight(42))) { var all = new List<TestSpawner.TestSetup>(testSpawner.Tests); RequestSpawnWithCollisionCheck(all, () => testSpawner.SpawnAllTests(board, originCell)); return; }
        categoryScrollPosition = GUILayout.BeginScrollView(categoryScrollPosition, GUILayout.Width(150), GUILayout.ExpandHeight(true));
        foreach (string category in categories) { GUIStyle style = category == selectedCategory ? selectedCategoryStyle : categoryStyle; if (GUILayout.Button(category, style, GUILayout.Height(34))) selectedCategory = category; }
        GUILayout.EndScrollView();
        GUILayout.EndVertical();
        GUILayout.Space(12);
        GUILayout.BeginVertical();
        if (GUILayout.Button("SPAWN ALL " + selectedCategory + " TESTS", actionButtonStyle, GUILayout.MinHeight(38))) { var list = new List<TestSpawner.TestSetup>(); foreach (var setup in testSpawner.Tests) if (setup.category == selectedCategory) list.Add(setup); RequestSpawnWithCollisionCheck(list, () => testSpawner.SpawnCategoryTests(selectedCategory, board, originCell, null)); return; }
        testListScrollPosition = GUILayout.BeginScrollView(testListScrollPosition, GUILayout.ExpandHeight(true));
        foreach (var setup in testSpawner.Tests) { if (setup.category != selectedCategory) continue; if (GUILayout.Button(setup.name, testButtonStyle, GUILayout.MinHeight(32))) { RequestSpawnWithCollisionCheck(new List<TestSpawner.TestSetup> { setup }, () => testSpawner.SpawnTest(setup, board, originCell)); return; } GUILayout.Label("Expected: " + setup.expected, expectedStyle); GUILayout.Space(5); }
        GUILayout.EndScrollView();
        GUILayout.EndVertical();
        GUILayout.EndHorizontal();
    }
    private void DrawSaveMonsterPrompt()
    {
        GUILayout.Space(20);
        GUILayout.Label("SAVE MULTI-BALL MONSTER", titleStyle);
        GUILayout.Space(8);
        GUILayout.Label("Name this construction. It will be saved as a permanent Unity asset.");
        _newMonsterName = GUILayout.TextField(_newMonsterName ?? string.Empty, 32, GUILayout.Height(30));
        if (!string.IsNullOrEmpty(_saveMonsterError))
            GUILayout.Label(_saveMonsterError, warnStyle);
        GUILayout.Space(14);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Save", GUILayout.Height(34)))
            SaveSelectedConstruction();
        if (GUILayout.Button("Cancel", GUILayout.Height(34)))
        {
            _saveMonsterOpen = false;
            _saveMonsterError = string.Empty;
        }
        GUILayout.EndHorizontal();
    }

    private void SetSelectedBagBallType(bool isMonster)
    {
        if (board == null)
        {
            Debug.LogWarning("[DevMenuUI] No board is active.");
            return;
        }

        var selected = LassoSelection.GetSelectedCells(board);
        if (selected == null || selected.Count == 0)
        {
            Debug.LogWarning("[DevMenuUI] Select the balls with the lasso first.");
            return;
        }

        var history = board.GetComponent<BoardUndoHistory>();
        history?.BeginAction();

        int changed = 0;
        foreach (var cell in selected)
        {
            BallNumber ball = board.GetOrNull(cell);
            if (ball == null) continue;

            string content = ball.GetMathContent() ?? string.Empty;
            if (isMonster && string.IsNullOrWhiteSpace(content))
            {
                Debug.LogWarning($"[DevMenuUI] Skipped empty ball at {cell}; monster bag entries need a content key.");
                continue;
            }

            if (ball.GetComponent<BagBallMarker>() == null)
                ball.gameObject.AddComponent<BagBallMarker>();

            var monster = ball.GetComponent<MonsterBall>();
            if (isMonster)
            {
                if (monster == null) monster = ball.gameObject.AddComponent<MonsterBall>();
                // The ball keeps its mathematical content. Its monster identity
                // is a separate marker used by Monster Balls overrides and bag returns.
                monster.SetMonsterKey(content.Trim());
            }
            else if (monster != null)
            {
                Destroy(monster);
            }

            ball.RefreshDisplay();
            changed++;
        }

        if (changed > 0)
        {
            history?.Commit();
            Debug.Log($"[DevMenuUI] Converted {changed} selected ball(s) to {(isMonster ? "Monster" : "Math")} Bag Balls.");
        }
        else
        {
            history?.Cancel();
            Debug.LogWarning("[DevMenuUI] No selected balls were converted.");
        }
    }

    private void SaveSelectedConstruction()
    {
#if UNITY_EDITOR
        string displayName = (_newMonsterName ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(displayName))
        {
            _saveMonsterError = "Please enter a name.";
            return;
        }
        if (board == null)
        {
            _saveMonsterError = "No board is active.";
            return;
        }

        var selected = LassoSelection.GetSelectedCells(board);
        var cells = new List<Vector2Int>();
        if (selected != null)
            foreach (var cell in selected)
                if (board.GetOrNull(cell) != null && !cells.Contains(cell)) cells.Add(cell);

        if (cells.Count == 0)
        {
            _saveMonsterError = "Select the construction with the lasso first.";
            return;
        }

        cells.Sort((a, b) =>
        {
            if (a.y != b.y) return a.y.CompareTo(b.y);
            return a.x.CompareTo(b.x);
        });
        Vector2Int anchor = cells[0];

        string key = System.Text.RegularExpressions.Regex
            .Replace(displayName.ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-');
        if (string.IsNullOrEmpty(key))
        {
            _saveMonsterError = "The name must contain at least one letter or number.";
            return;
        }

        foreach (var existing in Resources.LoadAll<MultiBallMonsterAsset>("MultiBallMonsters"))
        {
            if (existing != null && existing.Definition != null &&
                string.Equals(existing.Definition.MonsterKey, key, System.StringComparison.OrdinalIgnoreCase))
            {
                _saveMonsterError = "A monster with this name already exists. Choose a different name.";
                return;
            }
        }

        var definition = new MultiBallMonsterDefinition
        {
            TypeName = displayName,
            MonsterKey = key,
            Components = new List<MultiBallComponentDefinition>()
        };

        foreach (var cell in cells)
        {
            BallNumber ball = board.GetOrNull(cell);
            if (ball == null) continue;

            var component = new MultiBallComponentDefinition
            {
                Content = ball.GetMathContent() ?? string.Empty,
                Offset = cell - anchor,
                RotationZ = ball.transform.eulerAngles.z
            };

            var dop = ball.GetComponent<DirectionalOperator>();
            if (dop != null && BallSides.CanRotate(ball))
            {
                component.HasFacing = true;
                component.Facing = dop.FacingDirection;
            }

            var renderer = ball.GetComponentInChildren<SpriteRenderer>();
            if (renderer != null) component.Sprite = renderer.sprite;

            var sides = BallSides.EnsureOn(ball);
            if (sides != null)
            {
                component.HasSavedSides = true;
                component.Top = sides.GetSide(Vector2Int.up);
                component.Right = sides.GetSide(Vector2Int.right);
                component.Bottom = sides.GetSide(Vector2Int.down);
                component.Left = sides.GetSide(Vector2Int.left);
            }

            definition.Components.Add(component);
        }

        if (!definition.IsValid)
        {
            _saveMonsterError = "The selected construction could not be saved.";
            return;
        }

        const string folder = "Assets/Resources/MultiBallMonsters";
        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
            AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder("Assets/Resources", "MultiBallMonsters");

        string safeAssetName = System.Text.RegularExpressions.Regex
            .Replace(displayName, @"[^a-zA-Z0-9 _-]", "-").Trim();
        if (string.IsNullOrEmpty(safeAssetName)) safeAssetName = "MultiBallMonster";
        string assetPath = AssetDatabase.GenerateUniqueAssetPath(
            folder + "/" + safeAssetName + ".asset");
        var asset = ScriptableObject.CreateInstance<MultiBallMonsterAsset>();
        asset.Definition = definition;
        AssetDatabase.CreateAsset(asset, assetPath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[DevMenuUI] Saved multi-ball monster '{displayName}' ({cells.Count} components) to {assetPath}.");
        _saveMonsterOpen = false;
        _saveMonsterError = string.Empty;
        Close();
#else
        _saveMonsterError = "Saving multi-ball assets is available in the Unity Editor.";
#endif
    }

    private void DrawConfirmation()
    {
        GUILayout.Space(20);
        GUILayout.Label("Replace existing balls?", titleStyle);
        GUILayout.Space(8);
        GUILayout.Label(
            $"{_confirmCollisions} cell(s) in this test's footprint are already occupied. " +
            "Replacing will remove the balls currently in those cells.",
            warnStyle);
        GUILayout.Space(16);

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Replace", GUILayout.Height(34)))
        {
            var action = _confirmOnReplace;
            _confirmOpen = false;
            _confirmOnReplace = null;
            action?.Invoke();
        }
        if (GUILayout.Button("Cancel", GUILayout.Height(34)))
        {
            _confirmOpen = false;
            _confirmOnReplace = null;
        }
        GUILayout.EndHorizontal();
    }

    // ============================================================
    // Replace / Cancel routing
    // ============================================================

    public void ConfirmReplace(int collisions, System.Action onReplace)
    {
        _confirmCollisions = collisions;
        _confirmOnReplace = onReplace;
        _confirmOpen = true;
        ShouldBlockSpawnerInput = true;
    }

    private void RequestSpawnWithCollisionCheck(
        List<TestSpawner.TestSetup> setups, System.Action spawnAction)
    {
        if (board == null || setups == null || setups.Count == 0) return;

        var hits = testSpawner.GetOccupiedCells(setups, board, originCell);
        if (hits.Count == 0)
        {
            spawnAction?.Invoke();
            Close();
            return;
        }

        ConfirmReplace(hits.Count, () =>
        {
            foreach (var cell in hits)
            {
                var occupant = board.GetOrNull(cell);
                if (occupant == null) continue;
                board.Remove(cell);
                if (occupant.gameObject != null) Destroy(occupant.gameObject);
            }
            spawnAction?.Invoke();
            Close();
        });
    }

    private void CopyFormationToClipboard()
    {
        if (board == null) return;

        var cells = LassoSelection.GetSelectedCells(board);
        if (cells == null || cells.Count == 0)
        {
            Debug.LogWarning("[DevMenuUI] Select some balls with the lasso first.");
            return;
        }

        // Anchor at the bounding-box bottom-left, matching in-game paste.
        Vector2Int anchor = new Vector2Int(int.MaxValue, int.MaxValue);
        foreach (var cell in cells)
        {
            if (cell.x < anchor.x) anchor.x = cell.x;
            if (cell.y < anchor.y) anchor.y = cell.y;
        }
        if (anchor.x == int.MaxValue) return;

        var sb = new System.Text.StringBuilder();

        string blanksComment = BuildBlanksComment(board, cells, anchor);
        if (!string.IsNullOrEmpty(blanksComment))
            sb.AppendLine(blanksComment);

        string equalsComment = BuildEqualsComment(board, cells, anchor);
        if (!string.IsNullOrEmpty(equalsComment))
            sb.AppendLine(equalsComment);

        string varComment = BuildVariablesComment(board, cells, anchor);
        if (!string.IsNullOrEmpty(varComment))
            sb.AppendLine(varComment);

        string bracketComment = BuildBracketsComment(board, cells, anchor);
        if (!string.IsNullOrEmpty(bracketComment))
            sb.AppendLine(bracketComment);

        sb.AppendLine("tests.Add(new TestSetup(\"SUM\", \"My formation\", \"Expected result\",");

        var sortedCells = new List<Vector2Int>(cells);
        sortedCells.Sort((a, b) =>
        {
            if (a.y != b.y) return a.y.CompareTo(b.y);
            return a.x.CompareTo(b.x);
        });

        int emitted = 0;
        foreach (var cell in sortedCells)
        {
            var ball = board.GetOrNull(cell);
            if (ball == null) continue;

            string content = ball.GetMathContent();
            content = content
                .Replace("\\", "\\\\")
                .Replace("\"", "\\\"");

            int dx = cell.x - anchor.x;
            int dy = cell.y - anchor.y;

            string facingArg = string.Empty;
            var dop = ball.GetComponent<DirectionalOperator>();
            if (dop != null && dop.IsActive)
            {
                facingArg = ", DirectionalOperator.Facing." +
                            dop.FacingDirection.ToString();
            }

            int bracketLevel = board.GetBracketLevel(cell);
            string bracketArg = string.Empty;
            if (bracketLevel > 0)
            {
                if (facingArg.Length == 0) facingArg = ", null";
                bracketArg = ", " + bracketLevel;
            }

            sb.Append("    new BallPlacement(")
              .Append(dx).Append(", ")
              .Append(dy).Append(", \"")
              .Append(content).Append("\"")
              .Append(facingArg)
              .Append(bracketArg)
              .Append(")");

            emitted++;
            sb.AppendLine(",");
        }

        if (emitted == 0)
        {
            Debug.LogWarning("[DevMenuUI] Selection contained no balls.");
            return;
        }

        string text = sb.ToString();
        int lastComma = text.LastIndexOf(',');
        if (lastComma >= 0)
            text = text.Substring(0, lastComma) + "));\n";

        GUIUtility.systemCopyBuffer = text;
        Debug.Log($"[DevMenuUI] Copied {emitted} ball(s) to the system clipboard.");
    }

    private string BuildBlanksComment(
        GridBoardManager board, List<Vector2Int> cells, Vector2Int anchor)
    {
        var entries = new List<(Vector2Int cell, string val)>();
        foreach (var cell in cells)
        {
            var ball = board.GetOrNull(cell);
            if (ball == null) continue;
            if (ball.IsLocked) continue;
            bool isBlank = string.IsNullOrEmpty(ball.GetMathContent().Trim());
            if (!isBlank) continue;

            string val = ball.IsSolverOutput ? ball.GetSolverOutputContent() : "?";
            if (string.IsNullOrEmpty(val)) val = "?";
            entries.Add((cell, val));
        }

        entries.Sort((a, b) =>
        {
            if (a.cell.y != b.cell.y) return a.cell.y.CompareTo(b.cell.y);
            return a.cell.x.CompareTo(b.cell.x);
        });

        if (entries.Count == 0) return string.Empty;

        var parts = new List<string>();
        foreach (var (cell, val) in entries)
            parts.Add($"({cell.x - anchor.x},{cell.y - anchor.y})={val}");
        return "// blanks: " + string.Join(", ", parts);
    }

    private string BuildEqualsComment(
        GridBoardManager board, List<Vector2Int> cells, Vector2Int anchor)
    {
        var entries = new List<(Vector2Int cell, string text)>();
        foreach (var cell in cells)
        {
            var ball = board.GetOrNull(cell);
            if (ball == null) continue;
            if (ball.GetMathContent().Trim() != "=") continue;

            MathEquationBuilder.ConnectedEquation eq = null;
            if (board.CurrentEquations != null)
            {
                foreach (var candidate in board.CurrentEquations)
                    if (candidate?.equalsBall == ball) { eq = candidate; break; }
            }

            byte state = ball.EquationState;
            string word = state == 1 ? "green" : state == 2 ? "red" : "blue";

            string slots = BuildSlotDirections(board, cell, eq);
            string suffix = string.IsNullOrEmpty(slots) ? "" : ":" + slots;
            entries.Add((cell,
                $"({cell.x - anchor.x},{cell.y - anchor.y})={word}{suffix}"));
        }

        entries.Sort((a, b) =>
        {
            if (a.cell.y != b.cell.y) return a.cell.y.CompareTo(b.cell.y);
            return a.cell.x.CompareTo(b.cell.x);
        });

        if (entries.Count == 0) return string.Empty;

        var parts = new List<string>();
        foreach (var (_, text) in entries) parts.Add(text);
        return "// equals: " + string.Join(", ", parts);
    }

    private string BuildBracketsComment(
        GridBoardManager board, List<Vector2Int> cells, Vector2Int anchor)
    {
        var entries = new List<(Vector2Int cell, int level)>();
        foreach (var cell in cells)
        {
            int level = board.GetBracketLevel(cell);
            if (level <= 0) continue;
            entries.Add((cell, level));
        }

        if (entries.Count == 0) return string.Empty;

        entries.Sort((a, b) =>
        {
            if (a.cell.y != b.cell.y) return a.cell.y.CompareTo(b.cell.y);
            return a.cell.x.CompareTo(b.cell.x);
        });

        var parts = new List<string>();
        foreach (var (cell, level) in entries)
            parts.Add($"({cell.x - anchor.x},{cell.y - anchor.y})=L{level}");
        return "// brackets: " + string.Join(", ", parts);
    }

    private string BuildSlotDirections(
        GridBoardManager board, Vector2Int eqCell,
        MathEquationBuilder.ConnectedEquation eq)
    {
        var order = new (char tag, Vector2Int delta)[]
        {
            ('N', new Vector2Int( 0,  1)),
            ('E', new Vector2Int( 1,  0)),
            ('S', new Vector2Int( 0, -1)),
            ('W', new Vector2Int(-1,  0)),
        };

        var parts = new List<string>();
        foreach (var (tag, delta) in order)
        {
            var neighborCell = eqCell + delta;
            var neighbor = board.GetOrNull(neighborCell);
            if (neighbor == null) continue;

            string val = "?";
            if (eq != null && eq.slots != null && eq.slotBalls != null)
            {
                for (int i = 0; i < eq.slotBalls.Count; i++)
                {
                    if (eq.slotBalls[i] == null) continue;
                    if (!eq.slotBalls[i].Contains(neighbor)) continue;
                    if (TryEvaluateSlot(eq.slots[i], out double v))
                        val = FormatSlotValue(v);
                    break;
                }
            }
            parts.Add($"{tag}({val})");
        }

        return parts.Count > 0 ? string.Join(",", parts) : string.Empty;
    }

    private static bool TryEvaluateSlot(
        MathEquationBuilder.ExprNode node, out double v)
    {
        v = 0;
        if (node == null) return false;
        switch (node)
        {
            case MathEquationBuilder.NumberNode n:
                v = n.value; return true;

            case MathEquationBuilder.VarNode vn:
                if (vn.sourceBalls != null)
                {
                    foreach (var vb in vn.sourceBalls)
                    {
                        if (vb == null || !vb.HasResolvedVariable) continue;
                        v = vb.ResolvedVariableValue;
                        return true;
                    }
                }
                return false;

            case MathEquationBuilder.OpNode o when o.left != null && o.right != null:
                if (!TryEvaluateSlot(o.left, out double l)) return false;
                if (!TryEvaluateSlot(o.right, out double r)) return false;
                switch (o.op)
                {
                    case '+': v = l + r; return true;
                    case '-': v = l - r; return true;
                    case '*': v = l * r; return true;
                    case '/': if (r == 0) return false; v = l / r; return true;
                    case '^': v = System.Math.Pow(l, r); return true;
                }
                return false;

            case MathEquationBuilder.OpNode o when o.left != null && o.hasFixedExponent:
                if (!TryEvaluateSlot(o.left, out double b)) return false;
                if (!TryEvaluateSlot(o.fixedExponent, out double e)) return false;
                v = System.Math.Pow(b, e); return true;

            default:
                return false;
        }
    }

    private static string FormatSlotValue(double v)
    {
        double rounded = System.Math.Round(v, 9);
        if (System.Math.Abs(rounded - System.Math.Round(rounded)) < 1e-9)
            return System.Math.Round(rounded).ToString("G",
                System.Globalization.CultureInfo.InvariantCulture);
        return v.ToString("G6", System.Globalization.CultureInfo.InvariantCulture);
    }

    private string BuildVariablesComment(
        GridBoardManager board, List<Vector2Int> cells, Vector2Int anchor)
    {
        var parts = new List<string>();
        foreach (var cell in cells)
        {
            var ball = board.GetOrNull(cell);
            if (ball == null) continue;
            if (!ball.IsPureVariableBall(out char letter)) continue;

            string val = ball.HasResolvedVariable
                ? ball.ResolvedVariableValue.ToString("G", System.Globalization.CultureInfo.InvariantCulture)
                : "?";
            parts.Add($"({cell.x - anchor.x},{cell.y - anchor.y})={letter}:{val}");
        }
        return parts.Count > 0 ? "// variables: " + string.Join(", ", parts) : string.Empty;
    }

    // ============================================================
    // Utilities
    // ============================================================

    protected override void OnDestroy()
    {
        base.OnDestroy();
        DestroyStyleTexture(selectedCategoryStyle);
    }

    private void DestroyStyleTexture(GUIStyle style)
    {
        if (style != null && style.normal.background != null)
            Destroy(style.normal.background);
    }
}