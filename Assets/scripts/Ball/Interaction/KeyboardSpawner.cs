using UnityEngine;

/// <summary>
/// Watches for printable key presses while the cursor is over an empty grid
/// cell. On the first key, spawns a blank ball in that cell and immediately
/// applies the pressed text. Subsequent keys type into it via the ball's
/// normal BallInputController whenever the cursor is over the ball.
///
/// Spawn gating routes through GridDragController.IsSpawnAllowedOn so Play
/// mode disables spawning on the main board.
/// </summary>
public class KeyboardSpawner : MonoBehaviour
{
    private GridDragController _dragController;

    private void Awake()
    {
        _dragController = FindFirstObjectByType<GridDragController>();
    }

       private void Update()
{
    if (BaseMenuUI.ShouldBlockSpawnerInput) return;
    if (PauseMenuDialog.IsOpen) return;
    // This is a separate keyboard listener from BallInputController and the
    // board drag controller. Stop it before reading Space or printable text.
    if (MiniBoardWindow.IsCalculatorBlockingBoardInput) return;

    if (_dragController == null)
    {
        _dragController = FindFirstObjectByType<GridDragController>();
        if (_dragController == null) return;
    }

    if (_dragController.IsDraggingBall || _dragController.IsDraggingRack)
        return;

    if (Input.GetKeyDown(KeyCode.Space))
    {
        if (_dragController.TryGetEmptyCellUnderCursor(
                out var spaceBoard, out var spaceCell, out int spaceLayer))
        {
            var h = spaceBoard.GetComponent<BoardUndoHistory>();
            h?.BeginAction();
            GridBallFactory.SpawnBall(spaceBoard, spaceCell, "", false,
                _dragController.transform, spaceLayer);
            h?.Commit();
            return;
        }
    }

    string typed = Input.inputString;
    if (string.IsNullOrEmpty(typed)) return;

    bool hasPrintable = false;
    foreach (char c in typed)
    {
        if (!char.IsControl(c) && !char.IsWhiteSpace(c)) { hasPrintable = true; break; }
    }
    if (!hasPrintable) return;

    if (!_dragController.TryGetEmptyCellUnderCursor(
            out var board, out var cell, out int layerIndex))
        return;

    var go = GridBallFactory.SpawnBall(
        board, cell, "", false,
        _dragController.transform,
        layerIndex);
    if (go == null) return;

    var bn = go.GetComponent<BallNumber>();
    if (bn == null) return;

    bn.ApplyTextInput(typed, false);
}
}