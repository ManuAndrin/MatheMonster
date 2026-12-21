using System;

namespace MatheMonster.GameCore
{
    /// <summary>
    /// One logical tile owned by a player in their rack.
    /// The ID survives reordering and lets the server address a tile without
    /// relying on its current visual/UI position.
    /// </summary>
    [Serializable]
    public sealed class RackTileState
    {
        public string id = "";
        public string content = "";
        public bool isBagBall;
        public bool isMonster;
        public bool isMultiBall;

        public RackTileState()
        {
        }

        public RackTileState(string id, string content, bool isBagBall, bool isMonster, bool isMultiBall)
        {
            this.id = id ?? "";
            this.content = content ?? "";
            this.isBagBall = isBagBall;
            this.isMonster = isMonster;
            this.isMultiBall = isMultiBall;
        }

        public RackTileState Clone()
        {
            return new RackTileState(id, content, isBagBall, isMonster, isMultiBall);
        }
    }

    /// <summary>
    /// State owned by one player. The server stores it, but only sends it to
    /// the owning player. The mini board reuses the shared board data model.
    /// </summary>
    [Serializable]
    public sealed class GamePlayerState
    {
        public string playerId = "";
        public RackTileState[] rack = new RackTileState[0];
        public GameBoardState miniBoard = new GameBoardState();
        public long privateRevision;
        // Advances only when this player's mini board changes. Rack/bag updates
        // must not cause the client to rebuild an otherwise unchanged mini board.
        public long miniBoardRevision;

        public GamePlayerState()
        {
        }

        public GamePlayerState(string playerId)
        {
            this.playerId = playerId ?? "";
        }

        public GamePlayerState Clone()
        {
            var copy = new GamePlayerState(playerId)
            {
                privateRevision = privateRevision,
                miniBoardRevision = miniBoardRevision
            };
            RackTileState[] sourceRack = rack ?? Array.Empty<RackTileState>();
            copy.rack = new RackTileState[sourceRack.Length];
            for (int i = 0; i < sourceRack.Length; i++)
                copy.rack[i] = sourceRack[i] == null ? null! : sourceRack[i].Clone();

            copy.miniBoard = miniBoard == null ? new GameBoardState() : miniBoard.Clone();
            return copy;
        }
    }

    /// <summary>
    /// Complete authoritative match data. SharedBoard is visible to every
    /// player; each entry in Players contains private state visible only to
    /// that player. Transport code must filter player state before sending.
    /// </summary>
    [Serializable]
    public sealed class GameMatchState
    {
        public GameBoardState sharedBoard = new GameBoardState();
        public GameBagState bag = new GameBagState();
        public GamePlayerState[] players = new GamePlayerState[0];
        public string activePlayerId = "";
        public long revision;

        public bool TryGetPlayer(string playerId, out GamePlayerState player)
        {
            if (!string.IsNullOrEmpty(playerId) && players != null)
            {
                for (int i = 0; i < players.Length; i++)
                {
                    if (players[i] != null && players[i].playerId == playerId)
                    {
                        player = players[i];
                        return true;
                    }
                }
            }

            player = null!;
            return false;
        }

        public GameMatchState Clone()
        {
            var copy = new GameMatchState
            {
                sharedBoard = sharedBoard == null ? new GameBoardState() : sharedBoard.Clone(),
                bag = bag == null ? new GameBagState() : bag.Clone(),
                activePlayerId = activePlayerId,
                revision = revision
            };

            GamePlayerState[] sourcePlayers = players ?? Array.Empty<GamePlayerState>();
            copy.players = new GamePlayerState[sourcePlayers.Length];
            for (int i = 0; i < sourcePlayers.Length; i++)
                copy.players[i] = sourcePlayers[i] == null ? null! : sourcePlayers[i].Clone();

            return copy;
        }
    }
}
