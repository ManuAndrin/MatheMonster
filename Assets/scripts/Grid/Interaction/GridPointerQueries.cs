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
        if (TileRackUI.IsPointerOverRack(screenPos))
        {
            context = null;
            return false;
        }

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
        => FindBallUnderCursorAt(Input.mousePosition, out context);

    internal GridBall FindBallUnderCursorAt(
        Vector2 screenPos, out GridDragController.BoardContext context)
        => FindBallUnderCursorInternal(screenPos, out context, false);

    internal GridBall FindEditableBallUnderCursor(
        out GridDragController.BoardContext context)
        => FindBallUnderCursorInternal(Input.mousePosition, out context, true);

    private GridBall FindBallUnderCursorInternal(
        Vector2 screenPos, out GridDragController.BoardContext context,
        bool includeOccupiedCellFallback)
    {
        context = null;
        if (!FindBoardAtScreenPos(screenPos, out var boardContext) ||
            boardContext.Board == null)
            return null;

        Vector3 world = controller.ScreenToWorldOnBoard(
            boardContext, screenPos);

        // Pick against the visible SpriteRenderer bounds rather than the
        // prefab's collider. This keeps grabbing consistent with what the
        // player can actually see, even when the collider is much smaller.
        GridBall bestBall = null;
        int bestSortingOrder = int.MinValue;
        float bestDistance = float.PositiveInfinity;

        foreach (var entry in boardContext.Board.Board.AllCells)
        {
            BallNumber occupant = entry.Value;
            if (occupant == null) continue;

            var gridBall = occupant.GetComponent<GridBall>();
            if (gridBall == null || !gridBall.IsPlaced ||
                gridBall.Board != boardContext.Board)
                continue;

            var renderers = occupant.GetComponentsInChildren<SpriteRenderer>();
            foreach (var spriteRenderer in renderers)
            {
                if (spriteRenderer == null || !spriteRenderer.enabled ||
                    spriteRenderer.sprite == null)
                    continue;

                Bounds bounds = spriteRenderer.bounds;
                Vector3 point = new Vector3(world.x, world.y, bounds.center.z);
                if (!bounds.Contains(point))
                    continue;

                int sortingOrder = spriteRenderer.sortingOrder;
                float distance = ((Vector2)bounds.center - (Vector2)world).sqrMagnitude;
                if (sortingOrder > bestSortingOrder ||
                    (sortingOrder == bestSortingOrder && distance < bestDistance))
                {
                    bestBall = gridBall;
                    bestSortingOrder = sortingOrder;
                    bestDistance = distance;
                }
            }
        }

        if (bestBall != null)
        {
            context = boardContext;
            return bestBall;
        }

        if (!includeOccupiedCellFallback)
            return null;

        // Editing can still fall back to the ball registered in the logical
        // cell. Dragging intentionally requires a hit on the visible sprite.
        Vector2Int cell = boardContext.Board.WorldToCell(world);
        BallNumber cellOccupant = boardContext.Board.GetOrNull(cell);
        if (cellOccupant != null)
        {
            var gridBall = cellOccupant.GetComponent<GridBall>();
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
