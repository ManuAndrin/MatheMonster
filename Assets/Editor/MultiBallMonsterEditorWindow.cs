using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Small board-style authoring window for assembling a multi-ball monster
/// from the game's ordinary ball tokens. The saved data is relative to (0,0).
/// </summary>
public sealed class MultiBallMonsterEditorWindow : EditorWindow
{
    private GameSceneSetup setup;
    private int definitionIndex;
    private MultiBallMonsterDefinition workingCopy;
    private Vector2Int selectedCell = Vector2Int.zero;
    private string newComponentContent = "1";
    private DirectionalOperator.Facing newComponentFacing = DirectionalOperator.Facing.North;
    private Vector2 scroll;

    public static void Open(GameSceneSetup target, int index)
    {
        if (target == null || target.MultiBallMonsterTypes == null ||
            index < 0 || index >= target.MultiBallMonsterTypes.Count) return;

        var window = GetWindow<MultiBallMonsterEditorWindow>(true, "Multi-Ball Monster Board", true);
        window.setup = target;
        window.definitionIndex = index;
        window.workingCopy = CloneDefinition(target.MultiBallMonsterTypes[index]);
        window.minSize = new Vector2(520f, 560f);
        window.Show();
    }

    private MultiBallMonsterDefinition Definition
    {
        get
        {
            if (setup == null || setup.MultiBallMonsterTypes == null ||
                definitionIndex < 0 || definitionIndex >= setup.MultiBallMonsterTypes.Count)
                return null;
            return workingCopy;
        }
    }

    private void OnGUI()
    {
        var definition = Definition;
        if (definition == null)
        {
            EditorGUILayout.HelpBox("The selected multi-ball definition no longer exists.", MessageType.Warning);
            if (GUILayout.Button("Close")) Close();
            return;
        }

        EditorGUILayout.LabelField("Assemble the monster on this board", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Click an occupied cell to select a ball. Then click an empty cell to move it. " +
            "Add pieces with the controls below. The centre cell (0,0) is the structure anchor.",
            MessageType.Info);

        EditorGUI.BeginChangeCheck();
        definition.TypeName = EditorGUILayout.TextField("Name", definition.TypeName);
        definition.MonsterKey = EditorGUILayout.TextField("Monster key", definition.MonsterKey);
        if (EditorGUI.EndChangeCheck()) MarkChanged();

        EditorGUILayout.Space(6);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        DrawBoard(definition);
        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space(8);
        DrawSelectedComponent(definition);
        DrawAddControls(definition);

        EditorGUILayout.Space(10);
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Cancel", GUILayout.Width(90)))
                Close();
            GUI.enabled = definition.IsValid;
            if (GUILayout.Button("Save", GUILayout.Width(110), GUILayout.Height(30)))
            {
                SaveDefinition();
                Close();
            }
            GUI.enabled = true;
        }
        if (!definition.IsValid)
            EditorGUILayout.HelpBox(
                "Set a monster key, add a ball at the anchor cell (0,0), and give every component content in a unique cell.",
                MessageType.Warning);
    }

    private void DrawBoard(MultiBallMonsterDefinition definition)
    {
        EditorGUILayout.LabelField("Board", EditorStyles.boldLabel);
        const int radius = 4;
        for (int y = radius; y >= -radius; y--)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                for (int x = -radius; x <= radius; x++)
                {
                    var cell = new Vector2Int(x, y);
                    var component = definition.FindAt(cell);
                    bool selected = cell == selectedCell;
                    string label = component != null
                        ? component.Content
                        : cell == Vector2Int.zero ? "ANCHOR" : "·";
                    var old = GUI.backgroundColor;
                    if (selected) GUI.backgroundColor = new Color(0.35f, 0.68f, 0.95f);
                    else if (component != null) GUI.backgroundColor = new Color(0.55f, 0.78f, 0.58f);
                    else if (cell == Vector2Int.zero) GUI.backgroundColor = new Color(0.85f, 0.75f, 0.4f);

                    if (GUILayout.Button(label, GUILayout.Width(48), GUILayout.Height(42)))
                        OnCellClicked(definition, cell);
                    GUI.backgroundColor = old;
                }
                GUILayout.FlexibleSpace();
            }
        }
        EditorGUILayout.LabelField("Selected cell: " + selectedCell, EditorStyles.miniLabel);
    }

    private void OnCellClicked(MultiBallMonsterDefinition definition, Vector2Int cell)
    {
        var clicked = definition.FindAt(cell);
        var selected = definition.FindAt(selectedCell);

        if (clicked != null)
        {
            selectedCell = cell;
            Repaint();
            return;
        }

        if (selected != null)
        {
            selected.Offset = cell;
            selectedCell = cell;
            MarkChanged();
        }
        else
        {
            selectedCell = cell;
        }
    }

    private void DrawSelectedComponent(MultiBallMonsterDefinition definition)
    {
        EditorGUILayout.LabelField("Selected ball", EditorStyles.boldLabel);
        var component = definition.FindAt(selectedCell);
        if (component == null)
        {
            EditorGUILayout.HelpBox("Select a ball on the board to edit its content and direction.", MessageType.None);
            return;
        }

        EditorGUI.BeginChangeCheck();
        component.Content = EditorGUILayout.TextField("Content", component.Content);
        component.HasFacing = EditorGUILayout.Toggle("Save facing", component.HasFacing);
        if (component.HasFacing)
            component.Facing = (DirectionalOperator.Facing)EditorGUILayout.EnumPopup("Facing", component.Facing);
        if (EditorGUI.EndChangeCheck()) MarkChanged();

        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Remove selected ball", GUILayout.Width(150)))
            {
                definition.Components.Remove(component);
                selectedCell = Vector2Int.zero;
                MarkChanged();
            }
        }
    }

    private void DrawAddControls(MultiBallMonsterDefinition definition)
    {
        EditorGUILayout.LabelField("Add a ball", EditorStyles.boldLabel);
        using (new EditorGUILayout.HorizontalScope())
        {
            newComponentContent = EditorGUILayout.TextField(newComponentContent);
            newComponentFacing = (DirectionalOperator.Facing)EditorGUILayout.EnumPopup(newComponentFacing, GUILayout.Width(105));
            if (GUILayout.Button("Add at selected cell", GUILayout.Width(145)))
            {
                if (definition.FindAt(selectedCell) == null && !string.IsNullOrWhiteSpace(newComponentContent))
                {
                    definition.Components.Add(new MultiBallComponentDefinition
                    {
                        Content = newComponentContent.Trim(),
                        Offset = selectedCell,
                        Facing = newComponentFacing,
                        HasFacing = SupportsFacing(newComponentContent)
                    });
                    MarkChanged();
                }
            }
        }
    }

    private static bool SupportsFacing(string content)
    {
        BallShape shape = BallShapes.ShapeOf(content);
        return shape == BallShape.DirectionalOperatorStraight ||
               shape == BallShape.DirectionalOperatorTurn ||
               shape == BallShape.Function;
    }

    private void SaveDefinition()
    {
        if (setup == null || setup.MultiBallMonsterTypes == null ||
            definitionIndex < 0 || definitionIndex >= setup.MultiBallMonsterTypes.Count)
            return;

        Undo.RecordObject(setup, "Save Multi-Ball Monster");
        setup.MultiBallMonsterTypes[definitionIndex] = CloneDefinition(workingCopy);
        EditorUtility.SetDirty(setup);
        if (setup.gameObject.scene.IsValid())
            EditorSceneManager.MarkSceneDirty(setup.gameObject.scene);
    }

    private static MultiBallMonsterDefinition CloneDefinition(MultiBallMonsterDefinition source)
    {
        if (source == null) return new MultiBallMonsterDefinition();
        var clone = new MultiBallMonsterDefinition
        {
            TypeName = source.TypeName,
            MonsterKey = source.MonsterKey,
            Components = new System.Collections.Generic.List<MultiBallComponentDefinition>()
        };
        if (source.Components != null)
        {
            foreach (var component in source.Components)
            {
                if (component == null) continue;
                clone.Components.Add(new MultiBallComponentDefinition
                {
                    Content = component.Content,
                    Offset = component.Offset,
                    Facing = component.Facing,
                    HasFacing = component.HasFacing
                });
            }
        }
        return clone;
    }

    private void MarkChanged()
    {
        Repaint();
    }
}
