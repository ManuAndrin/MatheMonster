using System.Collections.Generic;
using UnityEngine;

internal sealed class GridRackDragActions
{
    private readonly GridDragController controller;
    private bool isDragging;
    private GameObject draggingTile;
    private int originalIndex = -1;
    private GridBoardManager sourceBoard;

    internal bool IsDragging => isDragging;

    internal GridRackDragActions(GridDragController controller)
    {
        this.controller = controller;
    }

    internal void BeginRackDrag(
        string content, bool isBagBall, bool isMonster, GameObject tile, int tileIndex)
    {
        if (isDragging || controller.Boards == null ||
            controller.Boards.Length == 0)
            return;

        GridDragController.BoardContext host = null;
        foreach (var context in controller.Boards)
        {
            if (context.UiRect == null && context.Camera != null)
            {
                host = context;
                break;
            }
        }
        if (host == null) return;

        sourceBoard = host.Board;
        GridDragController.HistoryFor(sourceBoard)?.BeginAction();
        isDragging = true;
        draggingTile = tile;
        originalIndex = tileIndex;

        Object.FindFirstObjectByType<TileRackUI>()?.HideTileForDrag(tile, tileIndex);

        Vector3 world = host.Camera.ScreenToWorldPoint(Input.mousePosition);
        world.z = 0f;
        Vector2Int cell = host.Board.WorldToCell(world);

        var go = GridBallFactory.SpawnBall(
            host.Board, cell, content, false,
            controller.transform, host.LayerIndex, isCopy: false, isMonster: isMonster);
        if (go == null)
        {
            Object.FindFirstObjectByType<TileRackUI>()?.ShowTileAfterDrag();
            CancelSourceHistory();
            ResetRackState();
            return;
        }

        host.Board.Remove(cell);

        var gridBall = go.GetComponent<GridBall>();
        gridBall.ClearPlacement();
        gridBall.SetGhost(true);

        var spriteRenderer = go.GetComponentInChildren<SpriteRenderer>();
        if (spriteRenderer != null) spriteRenderer.enabled = false;

        if (isBagBall && go.GetComponent<BagBallMarker>() == null)
            go.AddComponent<BagBallMarker>();

        controller.DragBall = gridBall;
        controller.DragBallNumber = go.GetComponent<BallNumber>();
        controller.DragOriginBoard = null;
        controller.DragOriginCamera = host.Camera;
        controller.DragOriginalLayer = host.LayerIndex;
        controller.DragGrabOffsetScreen = Vector3.zero;
    }

    internal void EndRackDrag()
    {
        if (controller.DragBall == null)
        {
            Object.FindFirstObjectByType<TileRackUI>()?.ShowTileAfterDrag();
            CancelSourceHistory();
            FinishRackDrag();
            return;
        }

        var rack = Object.FindFirstObjectByType<TileRackUI>();
        bool overRegular = controller.RegularBagButtonRef != null &&
                           controller.RegularBagButtonRef.IsMouseOver();
        bool overMonster = controller.MonsterBagButtonRef != null &&
                           controller.MonsterBagButtonRef.IsMouseOver();

        if (overRegular || overMonster)
        {
            bool isBagBall =
                controller.DragBall.GetComponent<BagBallMarker>() != null;
            bool isMonster =
                controller.DragBall.GetComponent<MonsterBall>() != null;

            if ((overRegular && isBagBall && !isMonster) ||
                (overMonster && isMonster))
            {
                string content = controller.DragBallNumber.GetRawDisplayedKey();
                BagManager.Instance.RequestReturnToBag(isMonster ? BagKind.Monster : BagKind.Regular, content);

                if (rack != null && draggingTile != null)
                    rack.RemoveTileByReference(draggingTile);

                Object.Destroy(controller.DragBall.gameObject);
                CancelSourceHistory();
                FinishRackDrag();
                return;
            }

            rack?.ShowTileAfterDrag();
            Object.Destroy(controller.DragBall.gameObject);
            CancelSourceHistory();
            FinishRackDrag();
            return;
        }

        if (rack != null && rack.IsMouseOver(Input.mousePosition))
        {
            rack.DropTileAtScreenPos(
                draggingTile, originalIndex, Input.mousePosition);
            Object.Destroy(controller.DragBall.gameObject);
            CancelSourceHistory();
            FinishRackDrag();
            return;
        }

        if (!controller.FindBoardAtScreenPos(
                Input.mousePosition, out var context))
        {
            rack?.ShowTileAfterDrag();
            Object.Destroy(controller.DragBall.gameObject);
            CancelSourceHistory();
            FinishRackDrag();
            return;
        }

        var drop = controller.AskModeValidate(
            controller.DragBallNumber, context.Board);
        if (drop.Result == DropResult.Kind.Reject)
        {
            rack?.ShowTileAfterDrag();
            Object.Destroy(controller.DragBall.gameObject);
            CancelSourceHistory();
            FinishRackDrag();
            return;
        }

        if (drop.Result == DropResult.Kind.CopyTo)
        {
            Vector3 mouseWorld = controller.ScreenToWorldOnBoard(
                context, Input.mousePosition);
            Vector2Int cell = context.Board.WorldToCell(mouseWorld);
            var copies = new List<(BallNumber source, Vector2Int targetCell)>
            {
                (controller.DragBallNumber, cell)
            };

            GridDragController.HistoryFor(drop.CopyTargetBoard)?.BeginAction();
            controller.SpawnCopyOnBoard(
                copies, drop.CopyTargetBoard, context.LayerIndex);

            rack?.ShowTileAfterDrag();
            Object.Destroy(controller.DragBall.gameObject);
            GridDragController.HistoryFor(drop.CopyTargetBoard)?.Commit();
            CancelSourceHistoryIfDifferent(drop.CopyTargetBoard);
            FinishRackDrag();
            return;
        }

        Vector3 worldPosition = controller.ScreenToWorldOnBoard(
            context, Input.mousePosition);
        Vector2Int targetCell = context.Board.WorldToCell(worldPosition);
        var occupant = context.Board.GetOrNull(targetCell);
        string occupantContent = null;
        bool occupantIsBagBall = false;
        bool occupantIsMonster = false;
        if (occupant != null)
        {
            occupantContent = occupant.GetRawDisplayedKey();
            occupantIsBagBall =
                occupant.GetComponent<BagBallMarker>() != null;
            occupantIsMonster = occupant.GetComponent<MonsterBall>() != null;
            if (rack != null && !rack.CanAcceptTile(occupantIsBagBall))
            {
                rack.ShowTileAfterDrag();
                Object.Destroy(controller.DragBall.gameObject);
                CancelSourceHistory();
                FinishRackDrag();
                return;
            }
        }

        GridDragController.HistoryFor(context.Board)?.BeginAction();
        if (occupant != null)
        {
            context.Board.Remove(targetCell);
            Object.Destroy(occupant.gameObject);
            if (rack != null)
                rack.AddTile(occupantContent, occupantIsBagBall, occupantIsMonster);
        }

        controller.DragBall.SetGhost(false);
        context.Board.Place(targetCell, controller.DragBallNumber);
        controller.DragBall.SetPlacement(context.Board, targetCell);
        GridDragController.ApplyLayerRecursive(
            controller.DragBall.gameObject, context.LayerIndex);

        var rotation = controller.DragBall.GetComponent<GridTriangleRotation>();
        if (rotation != null)
        {
            MiniBoardWindow miniWindow = context.UiRect != null
                ? context.Board.GetComponentInParent<MiniBoardWindow>()
                : null;
            rotation.BeginPending(
                context.Board, targetCell, context.Camera, miniWindow);
        }

        if (rack != null && draggingTile != null)
            rack.RemoveTileByReference(draggingTile);

        GridDragController.HistoryFor(context.Board)?.Commit();
        CancelSourceHistoryIfDifferent(context.Board);
        FinishRackDrag();
    }

    private void CancelSourceHistoryIfDifferent(GridBoardManager destination)
    {
        if (sourceBoard != destination)
            CancelSourceHistory();
    }

    private void CancelSourceHistory()
    {
        GridDragController.HistoryFor(sourceBoard)?.Cancel();
    }

    private void FinishRackDrag()
    {
        if (GhostUIRenderer.Instance != null)
            GhostUIRenderer.Instance.Hide();

        if (controller.DragBall != null)
        {
            var spriteRenderer =
                controller.DragBall.GetComponentInChildren<SpriteRenderer>();
            if (spriteRenderer != null) spriteRenderer.enabled = true;
        }

        controller.DragBall = null;
        controller.DragBallNumber = null;
        controller.DragOriginBoard = null;
        controller.DragOriginCamera = null;
        if (controller.Highlighter != null)
            controller.Highlighter.Hide();

        ResetRackState();
    }

    private void ResetRackState()
    {
        isDragging = false;
        draggingTile = null;
        originalIndex = -1;
        sourceBoard = null;
    }
}
