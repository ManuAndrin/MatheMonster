public sealed class DevMode : GameMode
{
    public override string DisplayName => "Dev";

    public override bool WantsRack => true;
    public override bool WantsMiniBoard => true;
    public override bool WantsBagButtons => true;
    public override bool WantsActionStrip => true;
    public override bool WantsTestMenu => true;
    public override bool WantsBuildMenu => false;
    public override bool MiniBoardAsBottomStrip => false;

    public override void Apply(GameModeContext ctx)
    {
        ModeLayerBuilder.BuildPlayLayer(ctx);
        ModeLayerBuilder.BuildDevLayer(ctx);
        ModeLayerBuilder.BuildCommonUILayer(ctx);
    }
}
