/// <summary>
/// Maps the launch mode carried by PendingGameLaunch into a GameMode instance.
/// </summary>
public static class GameModeRegistry
{
    public static string GetSceneName(PendingGameLaunch.LaunchMode mode) => mode switch
    {
        PendingGameLaunch.LaunchMode.Play  => "PlayMode",
        PendingGameLaunch.LaunchMode.Multiplayer => "PlayMode",
        PendingGameLaunch.LaunchMode.Dev   => "DevMode",
        PendingGameLaunch.LaunchMode.Build => "BuildMode",
        _                                  => "PlayMode",
    };

    public static GameMode Create(PendingGameLaunch.LaunchMode mode) => mode switch
    {
        PendingGameLaunch.LaunchMode.Play  => new PlayMode(),
        PendingGameLaunch.LaunchMode.Multiplayer => new PlayMode(),
        PendingGameLaunch.LaunchMode.Dev   => new DevMode(),
        PendingGameLaunch.LaunchMode.Build => new BuildMode(),
        _                                  => new PlayMode(),
    };
}