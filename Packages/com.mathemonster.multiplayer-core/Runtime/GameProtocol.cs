namespace MatheMonster.Multiplayer
{
    /// <summary>
    /// Wire-format command envelope shared by Unity and the standalone server.
    /// Commands express player intent; the server validates and applies them.
    /// Unused fields are left at their defaults for each command type.
    /// </summary>
    [System.Serializable]
    public sealed class ClientMessage
    {
        public int protocolVersion = GameProtocol.CurrentVersion;
        public string type = "";
        public string matchId = "";
        public string playerName = "";
        // Requested player capacity for a newly created match (2-4).
        public int maxPlayers = 2;
        public string resumeToken = "";
        public string queueKind = "";
        public string bagSetId = "";
        public string bagSetName = "";
        public bool ready;
        public string commandId = "";
        public long expectedRevision = -1;
        public long expectedPrivateRevision = -1;

        // Rack and bag actions.
        public string rackTileId = "";
        public int rackIndex = -1;
        public int bagKind;

        // Board actions use "shared" for the public main board or "mini"
        // for the sender's private mini board. Move commands specify both
        // ends because Play Mode can move or copy a ball between the boards.
        // For group moves, ballIds[0] is the anchor and x/y is its destination.
        public string boardId = "shared";
        public string sourceBoardId = "shared";
        public string targetBoardId = "shared";
        public string ballId = "";
        public string[] ballIds = new string[0];
        public int x;
        public int y;
        public string content = "";
        public int facing;
        public int bracketLevel;
        public string source = "";

        // Sent only with CreateMatch to seed the authoritative match from
        // the host's actual Play Mode session. Later actions are commands.
        public MatheMonster.GameCore.GameBoardState initialSharedBoard =
            new MatheMonster.GameCore.GameBoardState();
        public MatheMonster.GameCore.GamePlayerState initialPrivatePlayerState =
            new MatheMonster.GameCore.GamePlayerState();
        public MatheMonster.GameCore.GameBagState initialBag =
            new MatheMonster.GameCore.GameBagState();
    }

    [System.Serializable]
    public sealed class ServerMessage
    {
        public int protocolVersion = GameProtocol.CurrentVersion;
        public string type = "";
        public string matchId = "";
        public string playerId = "";
        public long revision;
        public long privateRevision;
        public long miniBoardRevision;
        public string activePlayerId = "";
        public string message = "";
        public string hostPlayerId = "";
        public string resumeToken = "";
        public string lobbyStatus = "";
        public string queueKind = "";
        public string bagSetId = "";
        public string bagSetName = "";
        public int maxPlayers;
        public bool isHost;
        public bool isReady;
        public LobbySummary[] customLobbies = new LobbySummary[0];
        public string[] playerIds = new string[0];
        public bool[] playerReady = new bool[0];
        public bool[] playerConnected = new bool[0];
        public int regularBagRemaining;
        public int monsterBagRemaining;
        public string[] players = new string[0];
        // Public rack metadata only: never include opponents' tile contents or IDs.
        public PlayerRackSummary[] playerRacks = new PlayerRackSummary[0];
        public BallState[] balls = new BallState[0];
        public MatheMonster.GameCore.GameBoardState sharedBoard = new MatheMonster.GameCore.GameBoardState();
        public MatheMonster.GameCore.GamePlayerState privatePlayerState = new MatheMonster.GameCore.GamePlayerState();
    }

    [System.Serializable]
    public sealed class LobbySummary
    {
        public string matchId = "";
        public string hostName = "";
        public string[] players = new string[0];
        public int currentPlayers;
        public int maxPlayers;
        public string bagSetId = "";
        public string bagSetName = "";
    }

    [System.Serializable]
    public sealed class PlayerRackSummary
    {
        public string playerId = "";
        public string playerName = "";
        public int monsterBallCount;
        public int bagBallCount;
        public int regularBallCount;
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
        /// <summary>
        /// Bag draws and private rack/mini-board actions are allowed outside the
        /// active player's turn. Returning a ball from the shared main board to
        /// a bag is a main-board action and therefore requires the active turn.
        /// </summary>
        public static bool IsPrivateTurnAction(ClientMessage command)
        {
            if (command == null) return false;

            switch (command.type)
            {
                case DrawFromBag:
                case ReorderRack:
                    return true;

                case ReturnBallToBag:
                    return !string.IsNullOrWhiteSpace(command.rackTileId) ||
                           command.boardId == "mini";

                case PlaceRackBall:
                    return command.targetBoardId == "mini";

                case MoveBoardBall:
                case MoveBall:
                    return command.sourceBoardId == "mini" &&
                           command.targetBoardId == "mini";

                case MoveBallGroup:
                    return command.sourceBoardId == "mini" &&
                           command.targetBoardId == "mini";

                case ReturnBoardBallToRack:
                case SetBallFacing:
                    return command.boardId == "mini";

                default:
                    return false;
            }
        }

        /// <summary>
        /// Identifies commands that require rebuilding the caller's local mini
        /// board from a server snapshot. Private-board moves, rotations and
        /// removals are handled locally; server-side inventory bookkeeping for
        /// a mini-to-shared transfer does not advance this revision.
        /// </summary>
        public static bool IsMiniBoardAction(ClientMessage command)
        {
            if (command == null) return false;
            switch (command.type)
            {
                case PlaceRackBall:
                    return command.targetBoardId == "mini";
                case MoveBoardBall:
                case MoveBall:
                    // Moving a private tile onto the shared board changes the
                    // shared board, but does not authorize a mini-board rebuild.
                    return command.targetBoardId == "mini" ||
                           (command.sourceBoardId == "mini" && command.targetBoardId == "mini");
                case MoveBallGroup:
                    return command.sourceBoardId == "mini";
                case SetBallFacing:
                    return command.boardId == "mini";
                default:
                    return false;
            }
        }

        public static bool IsDefaultQuickPlayBagSet(string id)
        {
            return id == "default-level-one" || id == "default-level-two" ||
                   id == "default-scrabble" || id == "default-all-symbols";
        }

        public const int CurrentVersion = 4;

        public const string CreateMatch = "create-match";
        public const string JoinMatch = "join-match";
        public const string SetReady = "set-ready";
        public const string StartMatch = "start-match";
        public const string LeaveMatch = "leave-match";
        public const string JoinQueue = "join-queue";
        public const string LeaveQueue = "leave-queue";
        public const string ResumeMatch = "resume-match";
        public const string ListLobbies = "list-lobbies";
        public const string LobbyList = "lobby-list";
        public const string SetLobbyCapacity = "set-lobby-capacity";
        public const string SetLobbyBagSet = "set-lobby-bag-set";
        public const string LobbyState = "lobby-state";
        public const string QueueState = "queue-state";
        public const string MatchStarted = "match-started";
        public const string QuickPlayTwo = "2";
        public const string QuickPlayThree = "3";
        public const string QuickPlayFour = "4";

        public const string DrawFromBag = "draw-from-bag";
        public const string ReorderRack = "reorder-rack";
        public const string PlaceRackBall = "place-rack-ball";
        public const string SpawnBall = "spawn-ball";
        public const string MoveBoardBall = "move-board-ball";
        // Legacy prototype command retained until all older clients are migrated.
        public const string MoveBall = "move-ball";
        public const string MoveBallGroup = "move-ball-group";
        public const string ReturnBoardBallToRack = "return-board-ball-to-rack";
        public const string ReturnBallToBag = "return-ball-to-bag";
        public const string CopyBall = "copy-ball";
        public const string EditBallContent = "edit-ball-content";
        public const string DeleteBall = "delete-ball";
        public const string SetBracketLevel = "set-bracket-level";
        public const string SetBallFacing = "set-ball-facing";
        public const string EndTurn = "end-turn";

        public const string State = "state";
        public const string Error = "error";
    }
}