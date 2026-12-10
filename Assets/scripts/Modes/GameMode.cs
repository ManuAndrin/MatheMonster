using UnityEngine;

public abstract class GameMode
{
    public abstract string DisplayName { get; }

    // Scene composition.
    public virtual bool WantsRack => false;
    public virtual bool WantsMiniBoard => false;
    public virtual bool WantsBagButtons => false;
    public virtual bool WantsActionStrip => false;
    public virtual bool WantsTestMenu => false;
    public virtual bool WantsBuildMenu => false;
    public virtual bool WantsPauseMenu => true;
    public virtual bool WantsBagPanel => true;
    public virtual bool MiniBoardAsBottomStrip => false;

    // Mode-wide content rules. The profile is consulted by every creation,
    // editing, and placement path; it is not specific to the bag.
    public BallAvailabilityProfile ContentAvailability { get; } =
        BallAvailabilityProfile.CreateAllowAll();

    // Backwards-compatible alias for older bag-specific call sites.
    [System.Obsolete("Use ContentAvailability; restrictions apply mode-wide.")]
    public BallAvailabilityProfile BagAvailability => ContentAvailability;

    public BallClassification InterpretContent(string content)
        => BallInterpreter.Interpret(content, ContentAvailability);

    public bool IsContentAllowed(string content)
        => ContentAvailability == null || ContentAvailability.IsAllowed(InterpretContent(content));

    // Compatibility alias for older callers. New code should use the
    // mode-wide name above rather than implying the rule is board-specific.
    [System.Obsolete("Use IsContentAllowed; availability applies mode-wide.")]
    public bool IsContentAllowedOnBoard(string content)
        => IsContentAllowed(content);
    public virtual bool IsManualSpawnAllowed(GridBoardManager board) => true;
    public virtual bool IsRackAcceptingDrops => WantsRack;

    // Lifecycle and drop validation.
    public abstract void Apply(GameModeContext ctx);

    public virtual DropResult ValidateDrop(
        GameModeContext ctx, BallNumber ball, GridBoardManager targetBoard)
        => DropResult.Allow();
}
