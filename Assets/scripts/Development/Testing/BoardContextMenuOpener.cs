using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Opens whichever mode-specific BaseMenuUI is assigned when Shift+right-clicking
/// a cell on the main board.
/// </summary>
public class BoardContextMenuOpener : MonoBehaviour
{
    public GridBoardManager Board;
    public BaseMenuUI Menu;

    private void Awake()
    {
        if (Board == null) Board = FindFirstObjectByType<GridBoardManager>();
        if (Menu == null) Menu = FindFirstObjectByType<BaseMenuUI>();
    }

    private void Update()
    {
        if (Menu == null) Menu = FindFirstObjectByType<BaseMenuUI>();
        if (Menu == null) return;
        if (Board == null) Board = FindFirstObjectByType<GridBoardManager>();
        if (Board == null || Menu.IsOpen) return;

        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
        bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        if (!shift || !Input.GetMouseButtonDown(1)) return;

        var dragController = FindFirstObjectByType<GridDragController>();
        if (dragController == null || dragController.Boards == null) return;

        foreach (var context in dragController.Boards)
        {
            if (context == null || context.Board != Board || context.Camera == null) continue;
            Vector3 world = WorldPointFromContext(context, Input.mousePosition);
            Menu.OpenAt(Board, Board.WorldToCell(world));
            return;
        }
    }

    private static Vector3 WorldPointFromContext(GridDragController.BoardContext context, Vector2 screenPos)
    {
        if (context.UiRect != null)
        {
            var mini = context.Board.GetComponentInParent<MiniBoardWindow>();
            if (mini != null) return mini.ScreenToWorldPoint(screenPos);
        }
        Vector3 world = context.Camera.ScreenToWorldPoint(screenPos);
        world.z = 0f;
        return world;
    }
}
