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
        EditorGUILayout.HelpBox(
            "Construct monsters on the DevMode board, select them with the lasso, then use SAVE AS MULTI-BALL MONSTER in the DevMode menu. Saved assets are permanent project files.",
            MessageType.Info);

        const string assetFolder = "Assets/Resources/MultiBallMonsters";
        if (!AssetDatabase.IsValidFolder(assetFolder))
        {
            EditorGUILayout.LabelField("No saved multi-ball monsters yet.", EditorStyles.miniLabel);
            return;
        }

        string[] guids = AssetDatabase.FindAssets(
            "t:MultiBallMonsterAsset",
            new[] { assetFolder });

        if (guids.Length == 0)
        {
            EditorGUILayout.LabelField("No saved multi-ball monsters yet.", EditorStyles.miniLabel);
            return;
        }

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var asset = AssetDatabase.LoadAssetAtPath<MultiBallMonsterAsset>(path);
            if (asset == null) continue;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.ObjectField(asset, typeof(MultiBallMonsterAsset), false);
            if (GUILayout.Button("Select", GUILayout.Width(55)))
                Selection.activeObject = asset;
            if (GUILayout.Button("Delete", GUILayout.Width(55)))
            {
                if (EditorUtility.DisplayDialog(
                    "Delete Multi-Ball Monster",
                    "Permanently delete '" + asset.name + "'?",
                    "Delete", "Cancel"))
                    AssetDatabase.DeleteAsset(path);
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                GUIUtility.ExitGUI();
            }
            EditorGUILayout.EndHorizontal();

            if (asset.Definition != null)
            {
                EditorGUILayout.LabelField("Bag key: " + asset.Definition.MonsterKey, EditorStyles.miniLabel);
                int count = asset.Definition.Components != null ? asset.Definition.Components.Count : 0;
                EditorGUILayout.LabelField("Components: " + count, EditorStyles.miniLabel);
            }
            EditorGUILayout.EndVertical();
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

}
