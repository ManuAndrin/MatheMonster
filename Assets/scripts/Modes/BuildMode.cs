public sealed class BuildMode : GameMode
{
    public override string DisplayName => "Build";

    // Build mode deliberately uses only the main board and its own context menu.
    public override bool WantsRack => false;
    public override bool WantsMiniBoard => false;
    public override bool WantsBagButtons => false;
    public override bool WantsActionStrip => false;
    public override bool WantsTestMenu => false;
    public override bool WantsBuildMenu => true;
    public override bool MiniBoardAsBottomStrip => false;

    public override void Apply(GameModeContext ctx)
    {
        ModeLayerBuilder.BuildBuildLayer(ctx);
        ModeLayerBuilder.BuildCommonUILayer(ctx);
    }
}
