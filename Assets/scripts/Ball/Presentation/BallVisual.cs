using UnityEngine;

/// <summary>
/// Owns the SpriteRenderer and resolves the sprite for a ball's current
/// displayed state. Behaviour components must not assign ball sprites.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public sealed class BallVisual : MonoBehaviour
{
    private SpriteRenderer spriteRenderer;
    private BallNumber ball;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        ball = GetComponent<BallNumber>();
    }

    /// <summary>
    /// Re-resolves the sprite from the ball's current displayed content.
    /// Solver output is classified from its displayed result without changing
    /// the ball's internal math content.
    /// </summary>
    public void RefreshDisplay(
        BallNumber owner,
        string displayedContent,
        bool isTextBall,
        bool isSolverOutput)
    {
        if (owner != null)
            ball = owner;
        if (ball == null)
            ball = GetComponent<BallNumber>();
        if (spriteRenderer == null)
            spriteRenderer = GetComponent<SpriteRenderer>();

        if (ball == null || spriteRenderer == null)
            return;

        BallSpriteFactory factory = BallSpriteFactory.Instance;
        if (factory == null)
            return;

        string content = (displayedContent ?? string.Empty).Trim();
        bool isBlank = string.IsNullOrWhiteSpace(content);
        BallShape shape = isSolverOutput
            ? BallShapes.ShapeOf(content)
            : (isBlank || isTextBall
                ? BallShape.Text
                : BallShapes.ShapeOf(content));

        Sprite resolved = factory.ResolveSprite(ball, content, shape, isBlank);
        if (resolved != null && spriteRenderer.sprite != resolved)
            spriteRenderer.sprite = resolved;
    }
}
