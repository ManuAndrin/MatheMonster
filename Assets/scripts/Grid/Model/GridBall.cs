    using UnityEngine;

/// <summary>
/// Per-ball marker that knows which grid board and cell the ball is in.
/// </summary>
public class GridBall : MonoBehaviour
{
    public GridBoardManager Board { get; private set; }
    public Vector2Int Cell { get; private set; }
    public bool IsPlaced => Board != null;

    private BallAppearance _appearance;

    private void Awake()
    {
        _appearance = GetComponent<BallAppearance>();
    }

    /// <summary>Called by GridBoardManager when this ball is placed.</summary>
    public void SetPlacement(GridBoardManager board, Vector2Int cell)
    {
        Board = board;
        Cell = cell;
        transform.position = board.CellToWorld(cell);
    }

    /// <summary>Called when the ball is removed from any board.</summary>
    public void ClearPlacement()
    {
        Board = null;
    }

    /// <summary>Ghost mode: translucent while being dragged.</summary>
    public void SetGhost(bool ghost)
    {
        // Route the alpha through BallAppearance so there is exactly one
        // writer of the SpriteRenderer color. Otherwise BallAppearance's
        // ApplyBallColor can overwrite the ghost alpha and flicker.
        if (_appearance != null)
        {
            _appearance.SetGhostAlpha(ghost ? 0.55f : 1f);
            return;
        }

        // Fallback if there is no BallAppearance (shouldn't happen with
        // the grid prefabs, but be defensive).
        var sr = GetComponentInChildren<SpriteRenderer>();
        if (sr == null) return;
        var c = sr.color;
        c.a = ghost ? 0.55f : 1f;
        sr.color = c;
    }
}