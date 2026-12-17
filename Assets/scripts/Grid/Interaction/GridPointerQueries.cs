using UnityEngine;

internal sealed class GridPointerQueries
{
    private readonly GridDragController controller;

    internal GridPointerQueries(GridDragController controller)
    {
        this.controller = controller;
    }

    internal bool FindBoardAtScreenPos(
        Vector2 screenPos, out GridDragController.BoardContext context)
    {
        if ((controller.RegularBagButtonRef != null &&
             controller.RegularBagButtonRef.IsMouseOver()) ||
            (controller.MonsterBagButtonRef != null &&
             controller.MonsterBagButtonRef.IsMouseOver()))
        {
            context = null;
            return false;
        }

        foreach (var boardContext in controller.Boards)
        {
            if (boardContext.UiRect == null) continue;
            if (RectTransformUtility.RectangleContainsScreenPoint(
                    boardContext.UiRect, screenPos, null))
            {
                context = boardContext;
                return true;
            }
        }

        foreach (var boardContext in controller.Boards)
        {
            if (boardContext.Camera == null) continue;
            if (boardContext.UiRect != null) continue;
            if (boardContext.Camera.pixelRect.Contains(screenPos))
            {
                context = boardContext;
                return true;
            }
        }

        context = null;
        return false;
    }

    internal GridBall FindBallUnderCursor(
        out GridDragController.BoardContext context)
        => FindBallUnderCursorInternal(out context, false);

    internal GridBall FindEditableBallUnderCursor(
        out GridDragController.BoardContext context)
        => FindBallUnderCursorInternal(out context, true);

    private GridBall FindBallUnderCursorInternal(
        out GridDragController.BoardContext context, bool includeOccupiedCellFallback)
    {
        context = null;
        if (!FindBoardAtScreenPos(Input.mousePosition, out var boardContext))
            return null;

        Vector3 world = controller.ScreenToWorldOnBoard(
            boardContext, Input.mousePosition);
        int mask = 1 << boardContext.LayerIndex;
        var hits = Physics2D.OverlapPointAll(world, mask);

        // A ball sprite is the highest-priority target, even when it has
        // visually drifted away from the cell it occupies.
        foreach (var hit in hits)
        {
            var gridBall = hit.GetComponentInParent<GridBall>();
            if (gridBall != null && gridBall.IsPlaced &&
                gridBall.Board == boardContext.Board)
            {
                context = boardContext;
                return gridBall;
            }
        }

        if (!includeOccupiedCellFallback)
            return null;

        // Editing can fall back to the ball registered in the occupied cell.
        // Dragging keeps using sprite hits only.
        Vector2Int cell = boardContext.Board.WorldToCell(world);
        BallNumber occupant = boardContext.Board.GetOrNull(cell);
        if (occupant != null)
        {
            var gridBall = occupant.GetComponent<GridBall>();
            if (gridBall != null && gridBall.IsPlaced &&
                gridBall.Board == boardContext.Board)
            {
                context = boardContext;
                return gridBall;
            }
        }
        return null;
    }
}
