using UnityEngine;

/// <summary>
/// Bridges the UI (Tile Rack) with the world (Boards).
/// Handles spawning balls from the rack onto the main board.
/// </summary>
public class HandManager : MonoBehaviour
{
    public GridBoardManager MainBoard;
    public MiniBoardWindow MiniBoard;
    public int MainBoardLayerIndex = 23;
    public int MiniBoardLayerIndex = 22;

    public void SpawnFromRack(string content)
    {
        if (MainBoard == null) return;

        Vector2Int spawnCell = FindFreeCell(MainBoard, new Vector2Int(0, -2));
        bool isTriangle = DirectionalOperator.IsDirectionalOperatorText(content);
        GridBallFactory.SpawnBall(
            MainBoard, spawnCell, content, isTriangle,
            transform, MainBoardLayerIndex);
    }

    private Vector2Int FindFreeCell(GridBoardManager board, Vector2Int start)
    {
        for (int x = start.x; x < 20; x++)
        {
            for (int y = start.y; y > -20; y--)
            {
                if (!board.IsOccupied(new Vector2Int(x, y)))
                    return new Vector2Int(x, y);
            }
        }
        return start;
    }
}