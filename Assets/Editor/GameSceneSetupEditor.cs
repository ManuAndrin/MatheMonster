using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(GameSceneSetup))]
public class GameSceneSetupEditor : Editor
{
    private SerializedProperty types;
    private SerializedProperty monster;
    private void OnEnable()
    {
        types = serializedObject.FindProperty("BallTypes");
        monster = serializedObject.FindProperty("MonsterSprite");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        DrawPropertiesExcluding(serializedObject, "m_Script", "NumberSprite",
            "EmptyTextSprite", "DirectionalOperatorSprite", "FunctionSprite",
            "NonDirectionalOperatorSprite", "DirectionalOperatorDefaultDirection",
            "FunctionOperatorDefaultDirection", "BallTypes", "MonsterSprite");

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Ball Type Editor", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(monster, new GUIContent("Monster Sprite"));
        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("Ball Types", EditorStyles.boldLabel);

        for (int i = 0; i < types.arraySize; i++)
        {
            SerializedProperty item = types.GetArrayElementAtIndex(i);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PropertyField(item.FindPropertyRelative("TypeName"), GUIContent.none, GUILayout.MinWidth(90));
            EditorGUILayout.PropertyField(item.FindPropertyRelative("Sprite"), GUIContent.none, GUILayout.MinWidth(100));
            EditorGUILayout.PropertyField(item.FindPropertyRelative("DefaultOrientation"), GUIContent.none, GUILayout.Width(95));
            if (GUILayout.Button("−", GUILayout.Width(24))) { types.DeleteArrayElementAtIndex(i); break; }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.PropertyField(item.FindPropertyRelative("ContentTokens"));
            SerializedProperty matchShape = item.FindPropertyRelative("MatchByShape");
            EditorGUILayout.PropertyField(matchShape, new GUIContent("Match by shape"));
            if (matchShape.boolValue)
                EditorGUILayout.PropertyField(item.FindPropertyRelative("MatchingShape"));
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
            EditorGUILayout.EndVertical();
        }

        if (GUILayout.Button("+ Add Ball Type"))
        {
            int i = types.arraySize;
            types.InsertArrayElementAtIndex(i);
            SerializedProperty item = types.GetArrayElementAtIndex(i);
            item.FindPropertyRelative("TypeName").stringValue = "New Ball";
            item.FindPropertyRelative("ContentTokens").stringValue = "";
            item.FindPropertyRelative("Sprite").objectReferenceValue = null;
            item.FindPropertyRelative("DefaultOrientation").enumValueIndex = 0;
            item.FindPropertyRelative("MatchByShape").boolValue = false;
            item.FindPropertyRelative("MatchingShape").enumValueIndex = 0;
            item.FindPropertyRelative("UseCustomSides").boolValue = true;
            item.FindPropertyRelative("Top").enumValueIndex = 0;
            item.FindPropertyRelative("Right").enumValueIndex = 0;
            item.FindPropertyRelative("Bottom").enumValueIndex = 0;
            item.FindPropertyRelative("Left").enumValueIndex = 0;
        }
        serializedObject.ApplyModifiedProperties();
    }
}
