using UnityEngine;

/// <summary>
/// Unity's OnMouseOver / OnMouseExit messages only fire from the MAIN camera.
/// Mini-board balls render into a RenderTexture via the mini camera (layer 22),
/// which the main camera doesn't render, so their OnMouseOver never fires.
///
/// This router reproduces the hover dispatch for whichever mini-board ball the
/// cursor is over. It calls HandleHover EVERY frame while hovered (not just on
/// transition), because HandleHover is what polls Input.inputString for text
/// and kicks off editing when the player starts typing — that poll has to run
/// every frame, not once when the mouse enters the ball.
///
/// Main-board balls are skipped: their native OnMouseOver still fires from
/// the main camera, so dispatching here would just double-call.
/// </summary>
public class BallHoverRouter : MonoBehaviour
{
    private BallInputController _hoveredMini;

    private void Update()
    {
        if (BaseMenuUI.ShouldBlockSpawnerInput || PauseMenuDialog.IsOpen || LassoSelection.IsLassoActive)
        {
            ClearMiniHover();
            BallHoverDisplay.ClearHovered(null);
            return;
        }

        var dc = GridDragController.InstanceOrNull;
        if (dc == null || dc.IsDraggingBall || dc.IsDraggingRack)
        {
            ClearMiniHover();
            if (dc != null)
                BallHoverDisplay.ClearHovered(null);
            return;
        }

        var ball = dc.FindBallUnderCursor(out var ctx);
        bool isMini = ctx != null && ctx.UiRect != null;

        var controller = (ball != null && isMini)
            ? ball.GetComponent<BallInputController>()
            : null;

        // Transition: unhook the previous ball.
        if (controller != _hoveredMini)
        {
            if (_hoveredMini != null) _hoveredMini.HandleUnhover();
            _hoveredMini = controller;
        }

        // Every frame while hovered: let HandleHover poll for text input
        // and kick off editing. HandleHover is idempotent — if already
        // editing, it returns early without side effects.
        if (_hoveredMini != null)
            _hoveredMini.HandleHover();
    }

    private void ClearMiniHover()
    {
        if (_hoveredMini != null) _hoveredMini.HandleUnhover();
        _hoveredMini = null;
    }

    private void OnDisable()
    {
        ClearMiniHover();
    }
}