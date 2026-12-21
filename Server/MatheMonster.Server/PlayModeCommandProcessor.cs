using MatheMonster.GameCore;
using MatheMonster.Multiplayer;

namespace MatheMonster.Server;

/// <summary>
/// Applies the first set of authoritative Play Mode commands to pure match data.
/// This class has no Unity dependencies and is shared by all server sessions.
/// </summary>
public static class PlayModeCommandProcessor
{
    public const int MaxRackSize = 18;

    public static bool TryApply(
        GameMatchState state,
        string playerId,
        ClientMessage command,
        out bool publicChanged,
        out bool privateChanged,
        out string error)
    {
        publicChanged = false;
        privateChanged = false;
        error = "";
        if (state == null || command == null ||
            !state.TryGetPlayer(playerId, out GamePlayerState player))
        {
            error = "Player or match state was not found.";
            return false;
        }

        bool applied;
        switch (command.type)
        {
            case GameProtocol.DrawFromBag:
                applied = DrawFromBag(state, player, command, out error);
                break;
            case GameProtocol.ReorderRack:
                applied = ReorderRack(player, command, out error);
                break;
            case GameProtocol.PlaceRackBall:
                applied = PlaceRackBall(state, player, command, out error);
                break;
            case GameProtocol.MoveBoardBall:
            case GameProtocol.MoveBall:
                applied = MoveBoardBall(state, player, command, out error);
                break;
            case GameProtocol.MoveBallGroup:
                applied = MoveBallGroup(state, player, command, out error);
                break;
            case GameProtocol.SetBallFacing:
                applied = SetBallFacing(state, player, command, out error);
                break;
            case GameProtocol.ReturnBoardBallToRack:
                applied = ReturnBoardBallToRack(state, player, command, out error);
                break;
            case GameProtocol.ReturnBallToBag:
                applied = ReturnBallToBag(state, player, command, out error);
                break;
            default:
                error = "Unsupported gameplay command.";
                return false;
        }

        if (!applied) return false;

        // Private-only actions are delivered only to their owner. Public
        // changes (including bag counts) are broadcast to both players.
        switch (command.type)
        {
            case GameProtocol.DrawFromBag:
                publicChanged = true;
                privateChanged = true;
                break;

            case GameProtocol.ReorderRack:
                privateChanged = true;
                break;

            case GameProtocol.PlaceRackBall:
                if (command.targetBoardId == "mini")
                    privateChanged = true;
                else
                {
                    publicChanged = true;
                    privateChanged = true;
                }
                break;

            case GameProtocol.MoveBoardBall:
            case GameProtocol.MoveBall:
                if (command.sourceBoardId == "shared" && command.targetBoardId == "shared")
                    publicChanged = true;
                else if (command.sourceBoardId == "shared" && command.targetBoardId == "mini")
                    privateChanged = true;
                else if (command.sourceBoardId == "mini" && command.targetBoardId == "mini")
                    privateChanged = true;
                else
                {
                    publicChanged = true;
                    privateChanged = true;
                }
                break;

            case GameProtocol.MoveBallGroup:
                if (command.sourceBoardId == "shared") publicChanged = true;
                else privateChanged = true;
                break;

            case GameProtocol.SetBallFacing:
                if (command.boardId == "mini") privateChanged = true;
                else publicChanged = true;
                break;

            case GameProtocol.ReturnBoardBallToRack:
                // Returning a mini-board ball also changes the public rack count.
                publicChanged = true;
                privateChanged = true;
                break;

            case GameProtocol.ReturnBallToBag:
                publicChanged = true;
                if (!string.IsNullOrWhiteSpace(command.rackTileId) || command.boardId == "mini")
                    privateChanged = true;
                break;
        }

        return true;
    }

    private static bool DrawFromBag(
        GameMatchState state, GamePlayerState player, ClientMessage command, out string error)
    {
        error = "";
        if (player.rack == null) player.rack = Array.Empty<RackTileState>();
        if (player.rack.Length >= MaxRackSize)
        {
            error = "Your rack is full.";
            return false;
        }

        if (command.bagKind != (int)GameBagKind.Regular &&
            command.bagKind != (int)GameBagKind.Monster)
        {
            error = "Invalid bag type.";
            return false;
        }

        GameBagKind kind = (GameBagKind)command.bagKind;
        int total = state.bag?.GetRemainingCount(kind) ?? 0;
        if (total <= 0)
        {
            error = "That bag is empty.";
            return false;
        }

        int roll = Random.Shared.Next(total);
        if (!state.bag!.TryDraw(kind, roll, out string content) ||
            string.IsNullOrEmpty(content))
        {
            error = "The bag could not produce a valid tile.";
            return false;
        }

        // Multi-ball definitions are intentionally not part of multiplayer.
        // The Unity bag adapter filters those entries before match creation.
        var tile = new RackTileState(
            Guid.NewGuid().ToString("N"),
            content,
            true,
            kind == GameBagKind.Monster,
            false);

        player.rack = Append(player.rack, tile);
        return true;
    }

    private static bool ReorderRack(GamePlayerState player, ClientMessage command, out string error)
    {
        error = "";
        RackTileState[] rack = player.rack ?? Array.Empty<RackTileState>();
        int from = Array.FindIndex(rack, tile => tile != null && tile.id == command.rackTileId);
        if (from < 0)
        {
            error = "Rack tile not found.";
            return false;
        }

        if (command.rackIndex < 0 || command.rackIndex >= rack.Length)
        {
            error = "Rack destination index is out of range.";
            return false;
        }

        if (from == command.rackIndex) return true;

        var next = (RackTileState[])rack.Clone();
        RackTileState moving = next[from];
        if (from < command.rackIndex)
            Array.Copy(next, from + 1, next, from, command.rackIndex - from);
        else
            Array.Copy(next, command.rackIndex, next, command.rackIndex + 1, from - command.rackIndex);

        next[command.rackIndex] = moving;
        player.rack = next;
        return true;
    }

    private static bool PlaceRackBall(
        GameMatchState state, GamePlayerState player, ClientMessage command, out string error)
    {
        error = "";
        RackTileState[] rack = player.rack ?? Array.Empty<RackTileState>();
        int index = Array.FindIndex(rack, tile => tile != null && tile.id == command.rackTileId);
        if (index < 0)
        {
            error = "Rack tile not found.";
            return false;
        }

        RackTileState tile = rack[index];
        if (tile.isMultiBall)
        {
            error = "Multi-ball monsters are not supported in multiplayer yet.";
            return false;
        }
        if (!tile.isBagBall)
        {
            error = "Play Mode rack tiles must come from a bag.";
            return false;
        }

        if (!TryGetBoard(state, player, command.targetBoardId, out GameBoardState board, out error))
            return false;

        if (command.targetBoardId == "shared" && !tile.isBagBall)
        {
            error = "Only bag balls can be placed on the shared Play Mode board.";
            return false;
        }

        if (board.TryGetBall(tile.id, out _))
        {
            error = "This rack tile ID already exists on the destination board.";
            return false;
        }

        bool copyToMiniBoard = command.targetBoardId == "mini";
        if (copyToMiniBoard)
        {
            if (board.IsOccupied(command.x, command.y))
            {
                error = "The mini-board destination is occupied.";
                return false;
            }
            // Play Mode treats a bag tile dropped from the rack onto the mini
            // board as a copy: the rack tile remains and the mini copy gets a new ID.
        }
        else if (board.IsOccupied(command.x, command.y))
        {
            GameBallState? occupant = FindAt(board, command.x, command.y);
            if (occupant == null || !occupant.isBagBall || occupant.isMultiBallMonsterPart)
            {
                error = "The occupied shared-board cell cannot be returned to your rack.";
                return false;
            }

            // Replacing a shared-board bag ball returns that exact tile to rack.
            var displaced = new RackTileState(
                occupant.id,
                string.IsNullOrEmpty(occupant.displayedKey) ? occupant.content : occupant.displayedKey,
                true, occupant.isMonster, false);
            rack = (RackTileState[])rack.Clone();
            rack[index] = displaced;
            player.rack = rack;
            board.RemoveBall(occupant.id);
            board.SetBracketLevel(command.x, command.y, 0);
        }
        else
        {
            player.rack = RemoveAt(rack, index);
        }

        var placed = new GameBallState(
            copyToMiniBoard ? Guid.NewGuid().ToString("N") : tile.id,
            tile.content, command.x, command.y)
        {
            displayedKey = tile.content,
            // A mini-board placement is a normal, independent copy. The rack
            // tile remains a bag tile; the copy must not inherit bag coloring
            // or monster/bag return behavior.
            isBagBall = !copyToMiniBoard && tile.isBagBall,
            isMonster = !copyToMiniBoard && tile.isMonster
        };

        if (!board.TryPlaceBall(placed))
        {
            error = "The rack tile could not be placed.";
            return false;
        }

        return true;
    }

    private static bool MoveBoardBall(
        GameMatchState state, GamePlayerState player, ClientMessage command, out string error)
    {
        error = "";
        if (!TryGetBoard(state, player, command.sourceBoardId, out GameBoardState source, out error))
            return false;
        if (!TryGetBoard(state, player, command.targetBoardId, out GameBoardState target, out error))
            return false;

        if (!source.TryGetBall(command.ballId, out GameBallState ball))
        {
            error = "Ball not found on the source board.";
            return false;
        }
        if (ball.isMultiBallMonsterPart)
        {
            error = "Multi-ball monsters are not supported in multiplayer yet.";
            return false;
        }

        bool sameBoard = ReferenceEquals(source, target);
        bool isSharedToMini = !sameBoard &&
            command.sourceBoardId == "shared" && command.targetBoardId == "mini";
        bool isSharedToMiniCopy = isSharedToMini && ball.isBagBall;

        if (!sameBoard && !isSharedToMiniCopy &&
            command.sourceBoardId == "mini" && command.targetBoardId == "shared" &&
            !ball.isBagBall)
        {
            error = "Only bag balls can be moved from the mini board to the shared board.";
            return false;
        }

        if (!sameBoard && !isSharedToMini &&
            !(command.sourceBoardId == "mini" && command.targetBoardId == "shared"))
        {
            error = "This board transfer is not allowed in Play Mode.";
            return false;
        }

        if (isSharedToMiniCopy)
        {
            if (target.IsOccupied(command.x, command.y))
            {
                error = "The mini-board destination is occupied.";
                return false;
            }

            var copy = ball.Clone();
            copy.id = Guid.NewGuid().ToString("N");
            copy.x = command.x;
            copy.y = command.y;
            // Match the local Play Mode copy behavior: the mini-board copy
            // keeps the ball's content, but is no longer a bag/monster ball.
            copy.isBagBall = false;
            copy.isMonster = false;
            copy.monsterKey = "";
            return target.TryPlaceBall(copy) || SetError(out error, "Could not copy the ball to the mini board.");
        }

        if (sameBoard)
            return MoveOrSwapWithinBoard(source, ball, command.x, command.y, out error);

        // Mini -> shared is a move. If the destination is occupied, the
        // occupant moves into the source cell, matching the Unity drag rules.
        if (target.TryGetBall(ball.id, out _))
        {
            error = "Ball ID already exists on the destination board.";
            return false;
        }

        GameBallState? occupant = FindAt(target, command.x, command.y);
        if (occupant != null)
        {
            if (command.targetBoardId == "shared" &&
                (!occupant.isBagBall || occupant.isMultiBallMonsterPart))
            {
                error = "The shared-board occupant cannot be displaced.";
                return false;
            }

            target.RemoveBall(occupant.id);
        }

        int sourceX = ball.x;
        int sourceY = ball.y;
        source.RemoveBall(ball.id);

        if (occupant != null)
        {
            occupant.x = sourceX;
            occupant.y = sourceY;
            if (!source.TryPlaceBall(occupant))
            {
                error = "Could not displace the destination ball.";
                return false;
            }
        }

        var moved = ball.Clone();
        moved.x = command.x;
        moved.y = command.y;
        // A mini board is client-owned, so use the facing supplied with the
        // transfer rather than the server's potentially stale private snapshot.
        if (command.sourceBoardId == "mini" && command.targetBoardId == "shared" &&
            command.facing >= 0 && command.facing <= 3)
            moved.facing = command.facing;
        if (!target.TryPlaceBall(moved))
        {
            error = "Could not move the ball to the shared board.";
            return false;
        }

        source.SetBracketLevel(ball.x, ball.y, 0);
        return true;
    }

    private static bool MoveOrSwapWithinBoard(
        GameBoardState board, GameBallState ball, int x, int y, out string error)
    {
        error = "";
        if (ball.x == x && ball.y == y) return true;

        GameBallState? occupant = FindAt(board, x, y);
        if (occupant != null)
        {
            int oldX = ball.x;
            int oldY = ball.y;
            occupant.x = oldX;
            occupant.y = oldY;
            ball.x = x;
            ball.y = y;
            return true;
        }

        return board.TryMoveBall(ball.id, x, y) || SetError(out error, "Move could not be applied.");
    }

    private static bool MoveBallGroup(
        GameMatchState state, GamePlayerState player, ClientMessage command, out string error)
    {
        error = "";
        if (!TryGetBoard(state, player, command.sourceBoardId, out GameBoardState board, out error))
            return false;
        if (command.sourceBoardId != command.targetBoardId)
        {
            error = "Group moves must stay on one board.";
            return false;
        }

        string[] ids = command.ballIds ?? Array.Empty<string>();
        if (ids.Length == 0 || ids.Distinct().Count() != ids.Length)
        {
            error = "Group move contains no balls or duplicate IDs.";
            return false;
        }

        var selected = new List<GameBallState>(ids.Length);
        foreach (string id in ids)
        {
            if (!board.TryGetBall(id, out GameBallState ball) || ball.isMultiBallMonsterPart)
            {
                error = "A selected group ball was not found or is unsupported.";
                return false;
            }
            selected.Add(ball);
        }

        GameBallState anchor = selected[0];
        int dx = command.x - anchor.x;
        int dy = command.y - anchor.y;
        var selectedIds = new HashSet<string>(ids);
        var destinations = new HashSet<(int x, int y)>();

        foreach (GameBallState ball in selected)
        {
            int x = ball.x + dx;
            int y = ball.y + dy;
            if (!destinations.Add((x, y)) ||
                (board.IsOccupied(x, y) && !selectedIds.Contains(FindAt(board, x, y)?.id ?? "")))
            {
                error = "The group destination is occupied.";
                return false;
            }
        }

        // Validate all destinations before changing any coordinates.
        foreach (GameBallState ball in selected)
        {
            ball.x += dx;
            ball.y += dy;
        }
        return true;
    }

    private static bool SetBallFacing(
        GameMatchState state, GamePlayerState player, ClientMessage command, out string error)
    {
        error = "";
        if (command.facing < 0 || command.facing > 3)
        {
            error = "Invalid directional facing.";
            return false;
        }

        if (!TryGetBoard(state, player, command.boardId, out GameBoardState board, out error))
            return false;
        if (!board.TryGetBall(command.ballId, out GameBallState ball))
        {
            error = "Ball not found on the selected board.";
            return false;
        }

        ball.facing = command.facing;
        return true;
    }

    private static bool ReturnBoardBallToRack(
        GameMatchState state, GamePlayerState player, ClientMessage command, out string error)
    {
        error = "";
        if (!TryGetBoard(state, player, command.boardId, out GameBoardState board, out error))
            return false;
        if (!board.TryGetBall(command.ballId, out GameBallState ball) ||
            !ball.isBagBall || ball.isMultiBallMonsterPart)
        {
            error = "Only supported bag balls can be returned to the rack.";
            return false;
        }

        RackTileState[] rack = player.rack ?? Array.Empty<RackTileState>();
        if (rack.Length >= MaxRackSize)
        {
            error = "Your rack is full.";
            return false;
        }

        string content = string.IsNullOrEmpty(ball.displayedKey) ? ball.content : ball.displayedKey;
        player.rack = Append(rack, new RackTileState(
            ball.id, content, true, ball.isMonster, false));
        board.RemoveBall(ball.id);
        board.SetBracketLevel(ball.x, ball.y, 0);
        return true;
    }

    private static bool ReturnBallToBag(
        GameMatchState state, GamePlayerState player, ClientMessage command, out string error)
    {
        error = "";
        string content;
        GameBagKind kind;

        if (!string.IsNullOrWhiteSpace(command.rackTileId))
        {
            RackTileState[] rack = player.rack ?? Array.Empty<RackTileState>();
            int index = Array.FindIndex(rack, tile => tile != null && tile.id == command.rackTileId);
            if (index < 0 || !rack[index].isBagBall || rack[index].isMultiBall)
            {
                error = "Only supported bag tiles can be returned to the bag.";
                return false;
            }

            RackTileState tile = rack[index];
            content = tile.content;
            kind = tile.isMonster ? GameBagKind.Monster : GameBagKind.Regular;
            if (string.IsNullOrEmpty(content))
            {
                error = "The tile has no valid content.";
                return false;
            }
            player.rack = RemoveAt(rack, index);
        }
        else
        {
            if (!TryGetBoard(state, player, command.boardId, out GameBoardState board, out error))
                return false;
            if (!board.TryGetBall(command.ballId, out GameBallState ball) ||
                !ball.isBagBall || ball.isMultiBallMonsterPart)
            {
                error = "Only supported bag balls can be returned to the bag.";
                return false;
            }

            content = string.IsNullOrEmpty(ball.displayedKey) ? ball.content : ball.displayedKey;
            kind = ball.isMonster ? GameBagKind.Monster : GameBagKind.Regular;
            if (string.IsNullOrEmpty(content))
            {
                error = "The ball has no valid content.";
                return false;
            }
            board.RemoveBall(ball.id);
            board.SetBracketLevel(ball.x, ball.y, 0);
        }

        if (string.IsNullOrEmpty(content))
        {
            error = "The tile has no valid content.";
            return false;
        }

        state.bag ??= new GameBagState();
        state.bag.Return(kind, content);
        return true;
    }

    private static bool TryGetBoard(
        GameMatchState state, GamePlayerState player, string boardId,
        out GameBoardState board, out string error)
    {
        error = "";
        if (boardId == "shared" && state != null)
        {
            board = state.sharedBoard ??= new GameBoardState();
            return true;
        }
        if (boardId == "mini")
        {
            board = player.miniBoard ??= new GameBoardState();
            return true;
        }

        board = null!;
        error = "Unknown board.";
        return false;
    }

    private static GameBallState? FindAt(GameBoardState board, int x, int y)
        => board.balls?.FirstOrDefault(ball => ball != null && ball.x == x && ball.y == y);

    private static RackTileState[] Append(RackTileState[] source, RackTileState value)
    {
        var result = new RackTileState[source.Length + 1];
        Array.Copy(source, result, source.Length);
        result[result.Length - 1] = value;
        return result;
    }

    private static RackTileState[] RemoveAt(RackTileState[] source, int index)
    {
        var result = new RackTileState[source.Length - 1];
        if (index > 0) Array.Copy(source, 0, result, 0, index);
        if (index < source.Length - 1)
            Array.Copy(source, index + 1, result, index, source.Length - index - 1);
        return result;
    }

    private static bool SetError(out string error, string message)
    {
        error = message;
        return false;
    }
}
