using UnityEngine;

public sealed class PlayMode : GameMode
{
    public override string DisplayName => "Play";

    public override bool WantsRack => true;
    public override bool WantsMiniBoard => true;
    public override bool WantsBagButtons => true;
    public override bool WantsActionStrip => false;
    public override bool WantsTestMenu => false;
    public override bool WantsBuildMenu => false;
    public override bool MiniBoardAsBottomStrip => false;

    public PlayMode()
    {
        // Play keeps all mathematical categories and ordinary text available.
        // Functional tokens are interpreted as text before their registry is queried.
        ContentAvailability.SetCategoryEnabled(BallCategory.Text, true);
        ContentAvailability.SetCategoryEnabled(BallCategory.FunctionalBalls, false);
    }

    // Manual creation is disabled on the main board, but remains available
    // on the mini board. Compare against the active mode context so this
    // permission follows the actual board rather than its visual layer.
    public override bool IsManualSpawnAllowed(GridBoardManager board)
        => board != null && GameModeHost.CurrentContext?.MiniBoard == board;

    public override void Apply(GameModeContext ctx)
    {
        ModeLayerBuilder.BuildPlayLayer(ctx);
        ModeLayerBuilder.BuildCommonUILayer(ctx);
    }

    public override DropResult ValidateDrop(
        GameModeContext ctx, BallNumber ball, GridBoardManager targetBoard)
    {
        if (ctx == null || ball == null || targetBoard == null)
            return DropResult.Allow();

        bool isBag = ball.GetComponent<BagBallMarker>() != null;

        if (targetBoard == ctx.MainBoard)
            return isBag ? DropResult.Allow() : DropResult.Reject();

        if (targetBoard == ctx.MiniBoard)
            return isBag ? DropResult.CopyTo(ctx.MiniBoard) : DropResult.Allow();

        return DropResult.Allow();
    }
}
