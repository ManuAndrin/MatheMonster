using UnityEngine;

/// <summary>
/// Centralizes hover and keyboard editing for every board. Sprite colliders
/// take priority; GridPointerQueries falls back to the occupied cell when no
/// sprite collider is under the pointer.
/// </summary>
public class BallHoverRouter : MonoBehaviour
{
    private BallInputController _hoveredBall;

    private void Update()
    {
        if (BaseMenuUI.ShouldBlockSpawnerInput || PauseMenuDialog.IsOpen || LassoSelection.IsLassoActive)
        {
            ClearHoveredBall();
            BallHoverDisplay.ClearHovered(null);
            return;
        }

        if (TileRackUI.IsPointerOverRack(Input.mousePosition))
        {
            ClearHoveredBall();
            BallHoverDisplay.ClearHovered(null);
            return;
        }

        var dc = GridDragController.InstanceOrNull;
        if (dc == null || dc.IsDraggingBall || dc.IsDraggingRack)
        {
            ClearHoveredBall();
            if (dc != null)
                BallHoverDisplay.ClearHovered(null);
            return;
        }

        GridBall gridBall = dc.FindEditableBallUnderCursor(out _);
        BallInputController controller = gridBall != null
            ? gridBall.GetComponent<BallInputController>()
            : null;

        if (controller != _hoveredBall)
        {
            if (_hoveredBall != null) _hoveredBall.HandleUnhover();
            _hoveredBall = controller;
        }

        if (_hoveredBall != null)
            _hoveredBall.HandleHover();
    }

    private void ClearHoveredBall()
    {
        if (_hoveredBall != null) _hoveredBall.HandleUnhover();
        _hoveredBall = null;
    }

    private void OnDisable()
    {
        ClearHoveredBall();
    }
}