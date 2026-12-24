using UnityEngine;

/// <summary>
/// Minimal context menu for single-player Play Mode. It exposes only selection
/// copy/paste and the protected mini-board clear action.
/// </summary>
public sealed class PlayMenuUI : BaseMenuUI
{
    private GUIStyle _actionButtonStyle;

    private void OnGUI()
    {
        if (!isOpen) return;

        EnsureBaseStyles();
        if (_actionButtonStyle == null)
        {
            _actionButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                fixedHeight = 38
            };
        }

        Rect rect = GetMenuRect();
        GUI.Box(rect, GUIContent.none, windowStyle);
        GUILayout.BeginArea(new Rect(rect.x + 12f, rect.y + 8f, rect.width - 24f, rect.height - 16f));
        DrawBaseHeader("PLAY MODE");
        if (GUILayout.Toggle(true, "BUTTONS", GUI.skin.button, GUILayout.Height(30)))
        {
            // The Play menu intentionally has only this one tab.
        }
        GUILayout.Space(10f);

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("COPY", _actionButtonStyle) && board != null)
            LassoSelection.CopyFormation(board);
        if (GUILayout.Button("PASTE", _actionButtonStyle) && board != null)
            LassoSelection.PasteFormation(board, originCell);
        GUILayout.EndHorizontal();

        GUILayout.Space(8f);
        if (GUILayout.Button("CLEAR MINI", _actionButtonStyle))
            BagActions.ClearMiniBoard();

        GUILayout.EndArea();
    }
}
