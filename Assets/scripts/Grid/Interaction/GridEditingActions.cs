using UnityEngine;

internal sealed class GridEditingActions
{
    private readonly GridDragController controller;

    internal GridEditingActions(GridDragController controller)
    {
        this.controller = controller;
    }

    internal void TryDeleteUnderCursor()
    {
        bool locked = GridDragController.IsBagBallLockedInPlay();

        if (controller.FindBoardAtScreenPos(Input.mousePosition, out var context) &&
            LassoSelection.SelectedCount(context.Board) > 0)
        {
            if (locked)
            {
                var selected = LassoSelection.GetSelectedCells(context.Board);
                bool anyDeletable = false;
                foreach (var cell in selected)
                {
                    var ball = context.Board.GetOrNull(cell);
                    if (ball != null && ball.GetComponent<BagBallMarker>() == null)
                    {
                        anyDeletable = true;
                        break;
                    }
                }
                if (!anyDeletable) return;
            }

            GridDragController.HistoryFor(context.Board)?.BeginAction();
            LassoSelection.DeleteSelection(context.Board);
            GridDragController.HistoryFor(context.Board)?.Commit();
            return;
        }

        var clickedBall = controller.FindBallUnderCursor(out _);
        if (clickedBall == null) return;

        if (locked && clickedBall.GetComponent<BagBallMarker>() != null)
            return;

        GridDragController.HistoryFor(clickedBall.Board)?.BeginAction();
        var multiPart = clickedBall.GetComponent<MultiBallMonsterPart>();
        if (multiPart != null)
            MultiBallMonsterRuntime.DeleteGroup(clickedBall.Board, multiPart.GroupId);
        else
        {
            clickedBall.Board.ClearBracket(clickedBall.Cell);
            clickedBall.Board.Remove(clickedBall.Cell);
            Object.Destroy(clickedBall.gameObject);
        }
        GridDragController.HistoryFor(clickedBall.Board)?.Commit();
    }

    internal void TryClearContentUnderCursor()
    {
        bool locked = GridDragController.IsBagBallLockedInPlay();

        if (controller.FindBoardAtScreenPos(Input.mousePosition, out var context) &&
            LassoSelection.SelectedCount(context.Board) > 0)
        {
            if (locked)
            {
                var selected = LassoSelection.GetSelectedCells(context.Board);
                bool anyClearable = false;
                foreach (var cell in selected)
                {
                    var ball = context.Board.GetOrNull(cell);
                    if (ball != null && ball.GetComponent<BagBallMarker>() == null)
                    {
                        anyClearable = true;
                        break;
                    }
                }
                if (!anyClearable) return;
            }

            GridDragController.HistoryFor(context.Board)?.BeginAction();
            LassoSelection.ClearSelectionContent(context.Board);
            GridDragController.HistoryFor(context.Board)?.Commit();
            return;
        }

        var clickedBall = controller.FindBallUnderCursor(out _);
        if (clickedBall == null) return;

        if (locked && clickedBall.GetComponent<BagBallMarker>() != null)
            return;

        var ballNumber = clickedBall.GetComponent<BallNumber>();
        if (ballNumber == null) return;

        GridDragController.HistoryFor(clickedBall.Board)?.BeginAction();
        ballNumber.ClearContent();
        GridDragController.HistoryFor(clickedBall.Board)?.Commit();
    }

    internal void TryToggleBracketUnderCursor()
    {
        if (controller.Boards == null) return;

        if (controller.FindBoardAtScreenPos(Input.mousePosition, out var context) &&
            LassoSelection.SelectedCount(context.Board) > 0)
        {
            GridDragController.HistoryFor(context.Board)?.BeginAction();
            foreach (var cell in LassoSelection.GetSelectedCells(context.Board))
            {
                if (context.Board.GetOrNull(cell) == null) continue;
                int current = context.Board.GetBracketLevel(cell);
                int next = current >= 3 ? 0 : current + 1;
                context.Board.SetBracketLevel(cell, next);
            }
            GridDragController.HistoryFor(context.Board)?.Commit();
            return;
        }

        if (!controller.FindBoardAtScreenPos(Input.mousePosition, out var singleContext)) return;

        Vector3 world = controller.ScreenToWorldOnBoard(singleContext, Input.mousePosition);
        Vector2Int target = singleContext.Board.WorldToCell(world);

        if (singleContext.Board.GetOrNull(target) == null) return;

        GridDragController.HistoryFor(singleContext.Board)?.BeginAction();
        int level = singleContext.Board.GetBracketLevel(target);
        singleContext.Board.SetBracketLevel(target, level >= 3 ? 0 : level + 1);
        GridDragController.HistoryFor(singleContext.Board)?.Commit();
    }

    internal void TryClearBracketUnderCursor()
    {
        if (controller.Boards == null) return;

        if (controller.FindBoardAtScreenPos(Input.mousePosition, out var context) &&
            LassoSelection.SelectedCount(context.Board) > 0)
        {
            GridDragController.HistoryFor(context.Board)?.BeginAction();
            foreach (var cell in LassoSelection.GetSelectedCells(context.Board))
            {
                if (context.Board.GetBracketLevel(cell) == 0) continue;
                context.Board.SetBracketLevel(cell, 0);
            }
            GridDragController.HistoryFor(context.Board)?.Commit();
            return;
        }

        if (!controller.FindBoardAtScreenPos(Input.mousePosition, out var singleContext)) return;

        Vector3 world = controller.ScreenToWorldOnBoard(singleContext, Input.mousePosition);
        Vector2Int target = singleContext.Board.WorldToCell(world);

        if (singleContext.Board.GetBracketLevel(target) == 0) return;

        GridDragController.HistoryFor(singleContext.Board)?.BeginAction();
        singleContext.Board.SetBracketLevel(target, 0);
        GridDragController.HistoryFor(singleContext.Board)?.Commit();
    }
}
