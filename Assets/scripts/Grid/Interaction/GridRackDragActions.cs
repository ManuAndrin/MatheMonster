using System.Collections.Generic;
using UnityEngine;

internal sealed class GridRackDragActions
{
    private readonly GridDragController controller;
    private bool isDragging;
    private GameObject draggingTile;
    private int originalIndex = -1;
    private GridBoardManager sourceBoard;
    private bool isMultiBallDrag;
    private string multiBallKey;
    private bool multiBallIsBagBall;
    private readonly List<(GridBall gb, BallNumber bn, Vector2Int offset)> multiBallParts = new();

    internal bool IsDragging => isDragging;
    internal bool IsMultiBallDrag => isDragging && isMultiBallDrag;

    internal GridRackDragActions(GridDragController controller)
    {
        this.controller = controller;
    }

    internal void BeginRackDrag(
        string content, bool isBagBall, bool isMonster, bool isMultiBall,
        string ballId, GameObject tile, int tileIndex)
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

        if (isMultiBall)
        {
            var definition = MultiBallMonsterFactory.FindDefinition(content);
            if (!MultiBallMonsterFactory.TryFindFreeAnchor(host.Board, cell, definition, out cell))
            {
                Object.FindFirstObjectByType<TileRackUI>()?.ShowTileAfterDrag();
                CancelSourceHistory();
                ResetRackState();
                return;
            }

            var spawnedParts = MultiBallMonsterFactory.Spawn(
                host.Board, cell, content, controller.transform, host.LayerIndex, isBagBall);
            if (spawnedParts == null || spawnedParts.Count == 0)
            {
                Object.FindFirstObjectByType<TileRackUI>()?.ShowTileAfterDrag();
                CancelSourceHistory();
                ResetRackState();
                return;
            }

            isMultiBallDrag = true;
            multiBallKey = content;
            multiBallIsBagBall = isBagBall;
            multiBallParts.Clear();

            foreach (var partGo in spawnedParts)
            {
                var gb = partGo.GetComponent<GridBall>();
                var bn = partGo.GetComponent<BallNumber>();
                var part = partGo.GetComponent<MultiBallMonsterPart>();
                if (gb == null || bn == null || part == null) continue;

                Vector2Int offset = part.RelativeOffset;
                host.Board.Remove(gb.Cell);
                gb.ClearPlacement();
                gb.SetGhost(true);
                multiBallParts.Add((gb, bn, offset));
            }

            if (multiBallParts.Count == 0)
            {
                foreach (var partGo in spawnedParts) if (partGo != null) Object.Destroy(partGo);
                Object.FindFirstObjectByType<TileRackUI>()?.ShowTileAfterDrag();
                CancelSourceHistory();
                ResetRackState();
                return;
            }

            controller.DragBall = multiBallParts[0].gb;
            controller.DragBallNumber = multiBallParts[0].bn;
            controller.DragOriginBoard = null;
            controller.DragOriginCamera = host.Camera;
            controller.DragOriginalLayer = host.LayerIndex;
            controller.DragGrabOffsetScreen = Vector3.zero;
            return;
        }

        isMultiBallDrag = false;
        var go = GridBallFactory.SpawnBall(
            host.Board, cell, content, false,
            controller.transform, host.LayerIndex, isCopy: false,
            isMonster: isMonster, ballId: ballId);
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

        // Keep the world-space sprite visible during the drag. The rack ghost
        // is rendered by the spawned ball itself, alongside its TMP label,
        // so both stay aligned and scale with the board camera.

        if (isBagBall && go.GetComponent<BagBallMarker>() == null)
            go.AddComponent<BagBallMarker>();

        controller.DragBall = gridBall;
        controller.DragBallNumber = go.GetComponent<BallNumber>();
        controller.DragOriginBoard = null;
        controller.DragOriginCamera = host.Camera;
        controller.DragOriginalLayer = host.LayerIndex;
        controller.DragGrabOffsetScreen = Vector3.zero;
    }

    internal void UpdateMultiBallDrag()
    {
        if (!isMultiBallDrag || multiBallParts.Count == 0) return;

        GridDragController.BoardContext context = null;
        controller.FindBoardAtScreenPos(Input.mousePosition, out context);
        if (context == null)
        {
            foreach (var candidate in controller.Boards)
                if (candidate.Board == sourceBoard) { context = candidate; break; }
        }
        if (context == null || context.Board == null) return;

        Vector3 world = controller.ScreenToWorldOnBoard(context, Input.mousePosition);
        Vector2Int anchor = context.Board.WorldToCell(world);
        foreach (var part in multiBallParts)
        {
            part.gb.transform.position = context.Board.CellToWorld(anchor + part.offset);
            GridDragController.ApplyLayerRecursive(part.gb.gameObject, context.LayerIndex);
        }
    }

    private void EndMultiBallRackDrag()
    {
        var rack = Object.FindFirstObjectByType<TileRackUI>();
        bool overRegular = controller.RegularBagButtonRef != null &&
                           controller.RegularBagButtonRef.IsMouseOver();
        bool overMonster = controller.MonsterBagButtonRef != null &&
                           controller.MonsterBagButtonRef.IsMouseOver();

        if (overRegular || overMonster)
        {
            bool allBagBalls = multiBallParts.TrueForAll(p => p.gb.GetComponent<BagBallMarker>() != null);
            if (overMonster && allBagBalls && multiBallIsBagBall && BagManager.Instance != null)
            {
                BagManager.Instance.RequestReturnToBag(BagKind.Monster, multiBallKey);
                rack?.RemoveTileByReference(draggingTile);
            }
            DestroyMultiBallGhosts();
            rack?.ShowTileAfterDrag();
            CancelSourceHistory();
            FinishRackDrag();
            return;
        }

        if (rack != null && rack.IsMouseOver(Input.mousePosition))
        {
            rack.DropTileAtScreenPos(draggingTile, originalIndex, Input.mousePosition);
            DestroyMultiBallGhosts();
            CancelSourceHistory();
            FinishRackDrag();
            return;
        }

        if (!controller.FindBoardAtScreenPos(Input.mousePosition, out var context))
        {
            RejectMultiBallRackDrop(rack);
            return;
        }

        var dropKind = DropResult.Kind.Allow;
        GridBoardManager copyTarget = null;
        foreach (var part in multiBallParts)
        {
            var result = controller.AskModeValidate(part.bn, context.Board);
            if (result.Result == DropResult.Kind.Reject)
            {
                RejectMultiBallRackDrop(rack);
                return;
            }
            if (result.Result == DropResult.Kind.CopyTo)
            {
                if (copyTarget != null && copyTarget != result.CopyTargetBoard)
                {
                    RejectMultiBallRackDrop(rack);
                    return;
                }
                copyTarget = result.CopyTargetBoard;
                dropKind = DropResult.Kind.CopyTo;
            }
            else if (dropKind == DropResult.Kind.CopyTo)
            {
                RejectMultiBallRackDrop(rack);
                return;
            }
        }

        Vector3 targetWorld = controller.ScreenToWorldOnBoard(context, Input.mousePosition);
        Vector2Int targetAnchor = context.Board.WorldToCell(targetWorld);
        GridBoardManager destination = dropKind == DropResult.Kind.CopyTo ? copyTarget : context.Board;
        if (destination == null)
        {
            RejectMultiBallRackDrop(rack);
            return;
        }

        foreach (var part in multiBallParts)
        {
            if (destination.IsOccupied(targetAnchor + part.offset))
            {
                RejectMultiBallRackDrop(rack);
                return;
            }
        }

        if (dropKind == DropResult.Kind.CopyTo)
        {
            GridDragController.HistoryFor(destination)?.BeginAction();
            var copies = MultiBallMonsterFactory.Spawn(
                destination, targetAnchor, multiBallKey, controller.transform, context.LayerIndex,
                isBagBall: false);
            if (copies == null)
            {
                RejectMultiBallRackDrop(rack);
                GridDragController.HistoryFor(destination)?.Cancel();
                return;
            }
            GridDragController.HistoryFor(destination)?.Commit();
            DestroyMultiBallGhosts();
        }
        else
        {
            GridDragController.HistoryFor(destination)?.BeginAction();
            foreach (var part in multiBallParts)
            {
                Vector2Int cell = targetAnchor + part.offset;
                destination.Place(cell, part.bn);
                part.gb.SetPlacement(destination, cell);
                part.gb.SetGhost(false);
                GridDragController.ApplyLayerRecursive(part.gb.gameObject, context.LayerIndex);
            }
        }

        if (dropKind != DropResult.Kind.CopyTo)
            rack?.RemoveTileByReference(draggingTile);
        GridDragController.HistoryFor(destination)?.Commit();
        CancelSourceHistoryIfDifferent(destination);
        multiBallParts.Clear();
        FinishRackDrag();
    }

    private void RejectMultiBallRackDrop(TileRackUI rack)
    {
        rack?.ShowTileAfterDrag();
        DestroyMultiBallGhosts();
        CancelSourceHistory();
        FinishRackDrag();
    }

    private void DestroyMultiBallGhosts()
    {
        foreach (var part in multiBallParts)
            if (part.gb != null) Object.Destroy(part.gb.gameObject);
        multiBallParts.Clear();
    }

    private void EndNetworkRackDrag(PlayModeMultiplayerClient multiplayer)
    {
        var rack = Object.FindFirstObjectByType<TileRackUI>();
        if (isMultiBallDrag || controller.DragBall == null ||
            controller.DragBallNumber == null || rack == null)
        {
            rack?.ShowTileAfterDrag();
            if (controller.DragBall != null) Object.Destroy(controller.DragBall.gameObject);
            CancelSourceHistory();
            FinishRackDrag();
            return;
        }

        bool overRegular = controller.RegularBagButtonRef != null &&
                           controller.RegularBagButtonRef.IsMouseOver();
        bool overMonster = controller.MonsterBagButtonRef != null &&
                           controller.MonsterBagButtonRef.IsMouseOver();
        if (overRegular || overMonster)
        {
            bool isBagBall = controller.DragBall.GetComponent<BagBallMarker>() != null;
            bool isMonster = controller.DragBall.GetComponent<MonsterBall>() != null;
            bool correctBag = (overRegular && isBagBall && !isMonster) ||
                              (overMonster && isBagBall && isMonster);
            if (correctBag)
                multiplayer.ReturnBallToBag(
                    "", "", controller.DragBall.BallId,
                    isMonster ? BagKind.Monster : BagKind.Regular);

            rack.ShowTileAfterDrag();
            Object.Destroy(controller.DragBall.gameObject);
            CancelSourceHistory();
            FinishRackDrag();
            return;
        }

        if (rack.IsMouseOver(Input.mousePosition))
        {
            int destinationIndex = rack.GetDropIndexAtScreenPos(
                draggingTile, Input.mousePosition);
            if (destinationIndex >= 0)
                multiplayer.ReorderRack(controller.DragBall.BallId, destinationIndex);

            rack.ShowTileAfterDrag();
            Object.Destroy(controller.DragBall.gameObject);
            CancelSourceHistory();
            FinishRackDrag();
            return;
        }

        if (!controller.FindBoardAtScreenPos(Input.mousePosition, out var context))
        {
            rack.ShowTileAfterDrag();
            Object.Destroy(controller.DragBall.gameObject);
            CancelSourceHistory();
            FinishRackDrag();
            return;
        }

        DropResult drop = controller.AskModeValidate(
            controller.DragBallNumber, context.Board);
        if (drop.Result == DropResult.Kind.Reject)
        {
            rack.ShowTileAfterDrag();
            Object.Destroy(controller.DragBall.gameObject);
            CancelSourceHistory();
            FinishRackDrag();
            return;
        }

        GridBoardManager destination = drop.Result == DropResult.Kind.CopyTo
            ? drop.CopyTargetBoard
            : context.Board;
        string destinationId = multiplayer.GetBoardId(destination);
        if (!string.IsNullOrEmpty(destinationId))
        {
            Vector3 world = controller.ScreenToWorldOnBoard(context, Input.mousePosition);
            Vector2Int cell = destination.WorldToCell(world);
            multiplayer.PlaceRackBall(
                controller.DragBall.BallId, destinationId, cell.x, cell.y);
        }

        // The rack tile remains in place locally until the server sends its
        // accepted rack/board snapshot.
        rack.ShowTileAfterDrag();
        Object.Destroy(controller.DragBall.gameObject);
        CancelSourceHistory();
        FinishRackDrag();
    }

    internal void EndRackDrag()
    {
        var multiplayer = PlayModeMultiplayerClient.Instance;
        if (multiplayer != null && multiplayer.IsConnected)
        {
            EndNetworkRackDrag(multiplayer);
            return;
        }

        if (isMultiBallDrag)
        {
            EndMultiBallRackDrag();
            return;
        }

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
        string occupantBallId = null;
        if (occupant != null)
        {
            occupantContent = occupant.GetRawDisplayedKey();
            occupantIsBagBall =
                occupant.GetComponent<BagBallMarker>() != null;
            occupantIsMonster = occupant.GetComponent<MonsterBall>() != null;
            var occupantGridBall = occupant.GetComponent<GridBall>();
            occupantBallId = occupantGridBall != null ? occupantGridBall.BallId : null;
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
                rack.AddTile(
                    occupantContent, occupantIsBagBall, occupantIsMonster, occupantBallId);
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
        isMultiBallDrag = false;
        multiBallKey = null;
        multiBallIsBagBall = false;
        multiBallParts.Clear();
    }
}
