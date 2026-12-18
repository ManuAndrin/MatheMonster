namespace MatheMonster.Multiplayer
{
    /// <summary>
    /// Wire-format contracts shared by Unity and the standalone server.
    /// Keep these types free of UnityEngine and server-framework dependencies.
    /// Public fields are intentional: Unity JsonUtility and System.Text.Json
    /// (configured with IncludeFields) can both serialize them.
    /// </summary>
    [System.Serializable]
    public sealed class ClientMessage
    {
        public int protocolVersion = GameProtocol.CurrentVersion;
        public string type = "";
        public string matchId = "";
        public string playerName = "";
        public long expectedRevision = -1;
        public string ballId = "";
        public int x;
        public int y;
    }

    [System.Serializable]
    public sealed class ServerMessage
    {
        public int protocolVersion = GameProtocol.CurrentVersion;
        public string type = "";
        public string matchId = "";
        public string playerId = "";
        public long revision;
        public string activePlayerId = "";
        public string message = "";
        public string[] players = new string[0];
        public BallState[] balls = new BallState[0];
        public MatheMonster.GameCore.GameBoardState sharedBoard = new MatheMonster.GameCore.GameBoardState();
        public MatheMonster.GameCore.GamePlayerState privatePlayerState = new MatheMonster.GameCore.GamePlayerState();
    }

    [System.Serializable]
    public sealed class BallState
    {
        public string id = "";
        public string content = "";
        public int x;
        public int y;
    }

    public static class GameProtocol
    {
        public const int CurrentVersion = 2;

        public const string CreateMatch = "create-match";
        public const string JoinMatch = "join-match";
        public const string MoveBall = "move-ball";
        public const string EndTurn = "end-turn";

        public const string State = "state";
        public const string Error = "error";
    }
}