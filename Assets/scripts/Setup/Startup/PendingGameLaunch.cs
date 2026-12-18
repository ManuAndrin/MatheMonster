/// <summary>
/// Carries the "which play mode did the player pick?" flag across the
/// MainMenu -> GameCore scene boundary. Static state survives scene loads
/// because it's on the class, not on any scene object.
///
/// Consumed by GameSceneSetup when it selects the additive mode scene and GameMode.
/// </summary>
public static class PendingGameLaunch
{
    public enum LaunchMode { Play, Multiplayer, Dev, Build }

    public static LaunchMode Mode = LaunchMode.Play;

    public static void Clear() => Mode = LaunchMode.Play;
}