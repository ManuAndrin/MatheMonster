using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(GameSceneSetup))]
public class GameSceneSetupEditor : Editor
{
    private SerializedProperty defaults;
    private SerializedProperty monsters;
    private SerializedProperty multiBallMonsters;

    private void OnEnable()
    {
        defaults = serializedObject.FindProperty("DefaultBallTypes");
        monsters = serializedObject.FindProperty("MonsterBallTypes");
        multiBallMonsters = serializedObject.FindProperty("MultiBallMonsterTypes");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        DrawPropertiesExcluding(serializedObject, "m_Script",
            "NumberSprite", "EmptyTextSprite", "DirectionalOperatorSprite",
            "FunctionSprite", "NonDirectionalOperatorSprite",
            "DirectionalOperatorDefaultDirection", "FunctionOperatorDefaultDirection",
            "MonsterSprite", "BallTypes", "BallTypesInitialized",
            "NewBallListsInitialized", "DefaultBallTypes", "MonsterBallTypes", "MultiBallMonsterTypes");

        EditorGUILayout.Space(8);
        DrawBallList("Default Balls", defaults, false);
        EditorGUILayout.Space(10);
        DrawBallList("Monster Balls", monsters, true);
        EditorGUILayout.Space(10);
        DrawMultiBallMonsterList();
        serializedObject.ApplyModifiedProperties();
    }


    private void DrawMultiBallMonsterList()
    {
        EditorGUILayout.LabelField("Multi Ball Monsters", EditorStyles.boldLabel);
        var setup = (GameSceneSetup)target;

        for (int i = 0; i < multiBallMonsters.arraySize; i++)
        {
            SerializedProperty item = multiBallMonsters.GetArrayElementAtIndex(i);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PropertyField(item.FindPropertyRelative("TypeName"), GUIContent.none, GUILayout.MinWidth(110));
            if (GUILayout.Button("Open Board Editor", GUILayout.Width(145)))
            {
                serializedObject.ApplyModifiedProperties();
                MultiBallMonsterEditorWindow.Open(setup, i);
                GUIUtility.ExitGUI();
            }
            if (GUILayout.Button("−", GUILayout.Width(24)))
            {
                multiBallMonsters.DeleteArrayElementAtIndex(i);
                break;
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.PropertyField(item.FindPropertyRelative("MonsterKey"), new GUIContent("Monster key (bag token)"));
            SerializedProperty components = item.FindPropertyRelative("Components");
            EditorGUILayout.LabelField("Components: " + components.arraySize, EditorStyles.miniLabel);
            EditorGUILayout.EndVertical();
        }

        if (GUILayout.Button("+ Add Multi Ball Monster"))
        {
            int index = multiBallMonsters.arraySize;
            multiBallMonsters.InsertArrayElementAtIndex(index);
            SerializedProperty item = multiBallMonsters.GetArrayElementAtIndex(index);
            item.FindPropertyRelative("TypeName").stringValue = "New Multi Ball Monster";
            item.FindPropertyRelative("MonsterKey").stringValue = "";
            SerializedProperty components = item.FindPropertyRelative("Components");
            components.ClearArray();
            components.InsertArrayElementAtIndex(0);
            var component = components.GetArrayElementAtIndex(0);
            component.FindPropertyRelative("Content").stringValue = "1";
            component.FindPropertyRelative("Offset").vector2IntValue = Vector2Int.zero;
            component.FindPropertyRelative("Facing").enumValueIndex = 0;
            component.FindPropertyRelative("HasFacing").boolValue = false;
        }
    }

    private void DrawBallList(string title, SerializedProperty list, bool isMonster)
    {
        EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
        for (int i = 0; i < list.arraySize; i++)
        {
            SerializedProperty item = list.GetArrayElementAtIndex(i);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PropertyField(item.FindPropertyRelative("TypeName"), GUIContent.none, GUILayout.MinWidth(90));
            EditorGUILayout.PropertyField(item.FindPropertyRelative("Sprite"), GUIContent.none, GUILayout.MinWidth(100));
            EditorGUILayout.PropertyField(item.FindPropertyRelative("DefaultOrientation"), GUIContent.none, GUILayout.Width(95));
            if (GUILayout.Button("−", GUILayout.Width(24))) { list.DeleteArrayElementAtIndex(i); break; }
            EditorGUILayout.EndHorizontal();

            if (isMonster)
            {
                EditorGUILayout.PropertyField(item.FindPropertyRelative("MonsterKey"), new GUIContent("Monster key (* = all)"));
                EditorGUILayout.PropertyField(item.FindPropertyRelative("OverrideDefaults"), new GUIContent("Override default appearance"));
            }
            else
            {
                EditorGUILayout.PropertyField(item.FindPropertyRelative("ContentTokens"), new GUIContent("Content tokens (optional)"));
                SerializedProperty matchShape = item.FindPropertyRelative("MatchByShape");
                EditorGUILayout.PropertyField(matchShape, new GUIContent("Match by shape"));
                if (matchShape.boolValue)
                    EditorGUILayout.PropertyField(item.FindPropertyRelative("MatchingShape"));
            }

            bool showOverrides = !isMonster || item.FindPropertyRelative("OverrideDefaults").boolValue;
            if (showOverrides)
            {
                SerializedProperty custom = item.FindPropertyRelative("UseCustomSides");
                EditorGUILayout.PropertyField(custom, new GUIContent("Configure sides"));
                if (custom.boolValue)
                {
                    EditorGUILayout.BeginHorizontal();
                    EditorGUILayout.PropertyField(item.FindPropertyRelative("Top"));
                    EditorGUILayout.PropertyField(item.FindPropertyRelative("Right"));
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.BeginHorizontal();
                    EditorGUILayout.PropertyField(item.FindPropertyRelative("Bottom"));
                    EditorGUILayout.PropertyField(item.FindPropertyRelative("Left"));
                    EditorGUILayout.EndHorizontal();
                }
                DrawFootprint(item.FindPropertyRelative("Footprint"));
            }
            EditorGUILayout.EndVertical();
        }

        if (GUILayout.Button(isMonster ? "+ Add Monster Ball" : "+ Add Default Ball"))
        {
            int index = list.arraySize;
            list.InsertArrayElementAtIndex(index);
            SerializedProperty item = list.GetArrayElementAtIndex(index);
            item.FindPropertyRelative("TypeName").stringValue = isMonster ? "New Monster" : "New Ball";
            item.FindPropertyRelative("MonsterKey").stringValue = "*";
            item.FindPropertyRelative("OverrideDefaults").boolValue = true;
            item.FindPropertyRelative("ContentTokens").stringValue = "";
            item.FindPropertyRelative("Sprite").objectReferenceValue = null;
            item.FindPropertyRelative("DefaultOrientation").enumValueIndex = 0;
            item.FindPropertyRelative("MatchByShape").boolValue = false;
            item.FindPropertyRelative("MatchingShape").enumValueIndex = 0;
            item.FindPropertyRelative("UseCustomSides").boolValue = true;
            foreach (string side in new[] { "Top", "Right", "Bottom", "Left" })
                item.FindPropertyRelative(side).enumValueIndex = 0;
            SerializedProperty footprint = item.FindPropertyRelative("Footprint");
            footprint.ClearArray();
            footprint.InsertArrayElementAtIndex(0);
            footprint.GetArrayElementAtIndex(0).vector2IntValue = Vector2Int.zero;
        }
    }

    private void DrawFootprint(SerializedProperty footprint)
    {
        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("Footprint (anchor is the centre cell)", EditorStyles.miniBoldLabel);
        const int radius = 3;
        for (int y = radius; y >= -radius; y--)
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            for (int x = -radius; x <= radius; x++)
            {
                Vector2Int cell = new Vector2Int(x, y);
                bool selected = Contains(footprint, cell);
                bool anchor = cell == Vector2Int.zero;
                GUI.enabled = !anchor;
                Color old = GUI.backgroundColor;
                if (selected) GUI.backgroundColor = new Color(0.45f, 0.75f, 1f);
                string label = anchor ? "●" : (selected ? "■" : "·");
                if (GUILayout.Button(label, GUILayout.Width(25), GUILayout.Height(23)))
                    SetCell(footprint, cell, !selected);
                GUI.backgroundColor = old;
                GUI.enabled = true;
            }
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.LabelField("Selected cells: " + footprint.arraySize, EditorStyles.miniLabel);
    }

    private static bool Contains(SerializedProperty list, Vector2Int value)
    {
        for (int i = 0; i < list.arraySize; i++)
            if (list.GetArrayElementAtIndex(i).vector2IntValue == value) return true;
        return false;
    }

    private static void SetCell(SerializedProperty list, Vector2Int value, bool enabled)
    {
        for (int i = list.arraySize - 1; i >= 0; i--)
            if (list.GetArrayElementAtIndex(i).vector2IntValue == value)
                list.DeleteArrayElementAtIndex(i);
        if (enabled)
        {
            int index = list.arraySize;
            list.InsertArrayElementAtIndex(index);
            list.GetArrayElementAtIndex(index).vector2IntValue = value;
        }
    }
}
