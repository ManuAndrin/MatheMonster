using UnityEngine;

/// <summary>
/// Build-mode context menu. Shares placement, visibility, input handling,
/// and panel/header styling with DevMenuUI while owning Build-specific content.
/// The content is intentionally a placeholder for the later UI redesign.
/// </summary>
public class BuildMenuUI : BaseMenuUI
{
    private GUIStyle _hintStyle;

    private void OnGUI()
    {
        if (!isOpen) return;
        EnsureBaseStyles();
        if (_hintStyle == null)
        {
            _hintStyle = new GUIStyle(GUI.skin.label)
            { fontSize = 13, wordWrap = true, alignment = TextAnchor.MiddleCenter };
            _hintStyle.normal.textColor = new Color(0.72f, 0.78f, 0.80f);
        }

        Rect rect = GetMenuRect();
        GUI.Box(rect, GUIContent.none, windowStyle);
        GUILayout.BeginArea(new Rect(rect.x + 12, rect.y + 8, rect.width - 24, rect.height - 16));
        DrawBaseHeader("BUILDER");
        GUILayout.FlexibleSpace();
        GUILayout.Label("Build tools will go here.", _hintStyle);
        GUILayout.FlexibleSpace();
        GUILayout.EndArea();
    }
}
