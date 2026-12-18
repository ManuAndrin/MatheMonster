using System;
using System.Collections.Generic;
using MatheMonster.GameCore;
using UnityEngine;

public static class GridBoardStateAdapter
{
    public static GameBoardState Capture(GridBoardManager boardManager)
    {
        var state = new GameBoardState();
        if (boardManager == null || boardManager.Board == null) return state;

        var balls = new List<GameBallState>();
        var seenIds = new HashSet<string>();
        foreach (var entry in boardManager.Board.AllCells)
        {
            BallNumber ball = entry.Value;
            if (ball == null) continue;

            GridBall gridBall = ball.GetComponent<GridBall>();
            if (gridBall == null)
                throw new InvalidOperationException("A ball on GridBoard is missing its GridBall component.");

            string id = gridBall.BallId;
            if (!seenIds.Add(id))
                throw new InvalidOperationException("Duplicate BallId on board: " + id);

            var monster = ball.GetComponent<MonsterBall>();
            var multiPart = ball.GetComponent<MultiBallMonsterPart>();
            var directional = ball.GetComponent<DirectionalOperator>();
            var snapshot = new GameBallState(id, ball.GetContentForAvailability(), entry.Key.x, entry.Key.y)
            {
                inputMode = (int)ball.InputMode,
                numberValue = ball.NumberValue,
                variable = ball.Variable,
                variableText = ball.Variable == '\0' ? string.Empty : ball.Variable.ToString(),
                variablePower = ball.VariablePower,
                displayedKey = ball.GetRawDisplayedKey(),
                isSolverOutput = ball.IsSolverOutput,
                isLockedByPlayer = ball.IsLockedByPlayer,
                isMonster = monster != null,
                monsterKey = monster != null ? monster.MonsterKey : string.Empty,
                isBagBall = ball.GetComponent<BagBallMarker>() != null,
                facing = directional != null ? (int)directional.FacingDirection : 0
            };

            if (multiPart != null)
            {
                snapshot.isMultiBallMonsterPart = true;
                snapshot.monsterGroupId = multiPart.GroupId;
                snapshot.multiBallMonsterKey = multiPart.MonsterKey;
                snapshot.relativeX = multiPart.RelativeOffset.x;
                snapshot.relativeY = multiPart.RelativeOffset.y;
            }
            balls.Add(snapshot);
        }
        state.balls = balls.ToArray();

        var brackets = new List<BracketCellState>();
        foreach (var entry in boardManager.Board.AllBracketCells)
            brackets.Add(new BracketCellState(entry.Key.x, entry.Key.y, entry.Value));
        state.bracketCells = brackets.ToArray();
        return state;
    }

    /// <summary>
    /// Reconciles a live Unity board with a snapshot. Existing balls are retained
    /// by ID, absent balls are removed, and missing balls are instantiated.
    /// </summary>
    public static void Restore(
        GridBoardManager boardManager,
        GameBoardState state,
        Transform ballParent = null,
        int? layerIndex = null)
    {
        if (boardManager == null) throw new ArgumentNullException(nameof(boardManager));
        if (state == null) throw new ArgumentNullException(nameof(state));
        if (boardManager.Board == null) throw new InvalidOperationException("GridBoardManager has no board.");
        ValidateSnapshot(state);

        var existingById = new Dictionary<string, BallNumber>();
        var existingCells = new Dictionary<string, Vector2Int>();
        foreach (var entry in boardManager.Board.AllCells)
        {
            BallNumber ball = entry.Value;
            if (ball == null) continue;
            GridBall marker = ball.GetComponent<GridBall>();
            if (marker == null)
                throw new InvalidOperationException("A local board ball is missing its GridBall component.");
            string id = marker.BallId;
            if (existingById.ContainsKey(id))
                throw new InvalidOperationException("Duplicate local BallId: " + id);
            existingById.Add(id, ball);
            existingCells.Add(id, entry.Key);
        }

        // Fail before mutating the live board if we need to create balls but
        // the configured prefab cannot produce valid grid balls.
        foreach (GameBallState target in state.balls ?? Array.Empty<GameBallState>())
        {
            if (!existingById.ContainsKey(target.id) && !GridBallFactory.CanSpawnBall())
                throw new InvalidOperationException(
                    "Cannot restore missing balls: the unified ball prefab is unavailable or incomplete.");
        }

        // First free cells occupied by balls that are moving or disappearing.
        var movingOrRemoved = new List<string>();
        foreach (var pair in existingById)
        {
            if (!state.TryGetBall(pair.Key, out GameBallState target) ||
                existingCells[pair.Key].x != target.x ||
                existingCells[pair.Key].y != target.y)
                movingOrRemoved.Add(pair.Key);
        }

        foreach (string id in movingOrRemoved)
        {
            BallNumber ball = existingById[id];
            boardManager.Remove(existingCells[id]);
            GridBall marker = ball.GetComponent<GridBall>();
            if (marker != null) marker.ClearPlacement();
            if (!state.TryGetBall(id, out _))
                UnityEngine.Object.Destroy(ball.gameObject);
        }

        if (ballParent == null) ballParent = boardManager.transform;
        int resolvedLayer = layerIndex ?? ballParent.gameObject.layer;
        if (!layerIndex.HasValue)
        {
            foreach (BallNumber existing in existingById.Values)
            {
                if (existing == null) continue;
                resolvedLayer = existing.gameObject.layer;
                break;
            }
        }

        foreach (GameBallState target in state.balls ?? Array.Empty<GameBallState>())
        {
            BallNumber ball;
            if (existingById.TryGetValue(target.id, out BallNumber existing))
            {
                ball = existing;
                Vector2Int destination = new Vector2Int(target.x, target.y);
                if (existingCells[target.id] != destination)
                {
                    boardManager.Place(destination, ball);
                    ball.GetComponent<GridBall>().SetPlacement(boardManager, destination);
                }
            }
            else
            {
                GameObject created = GridBallFactory.SpawnBall(
                    boardManager, new Vector2Int(target.x, target.y),
                    target.content ?? string.Empty, false, ballParent,
                    resolvedLayer, false, target.isMonster);
                if (created == null)
                    throw new InvalidOperationException("Could not create ball for snapshot ID: " + target.id);

                ball = created.GetComponent<BallNumber>();
                ball.GetComponent<GridBall>().SetBallId(target.id);
            }

            ApplyBallMetadata(ball, target);
        }

        var oldBracketCells = new List<Vector2Int>();
        foreach (var entry in boardManager.Board.AllBracketCells)
            oldBracketCells.Add(entry.Key);
        foreach (Vector2Int cell in oldBracketCells)
            boardManager.ClearBracket(cell);

        foreach (BracketCellState bracket in state.bracketCells ?? Array.Empty<BracketCellState>())
            if (bracket != null && bracket.level > 0)
                boardManager.SetBracketLevel(new Vector2Int(bracket.x, bracket.y), bracket.level);
    }

    private static void ApplyBallMetadata(BallNumber ball, GameBallState state)
    {
        var monster = ball.GetComponent<MonsterBall>();
        if (state.isMonster)
        {
            if (monster == null) monster = ball.gameObject.AddComponent<MonsterBall>();
            monster.SetMonsterKey(state.monsterKey);
        }
        else if (monster != null) UnityEngine.Object.Destroy(monster);

        var bag = ball.GetComponent<BagBallMarker>();
        if (state.isBagBall && bag == null) ball.gameObject.AddComponent<BagBallMarker>();
        else if (!state.isBagBall && bag != null) UnityEngine.Object.Destroy(bag);

        var multiPart = ball.GetComponent<MultiBallMonsterPart>();
        if (state.isMultiBallMonsterPart)
        {
            if (multiPart == null) multiPart = ball.gameObject.AddComponent<MultiBallMonsterPart>();
            multiPart.Initialize(state.monsterGroupId, state.multiBallMonsterKey,
                new Vector2Int(state.relativeX, state.relativeY));
        }
        else if (multiPart != null) UnityEngine.Object.Destroy(multiPart);

        char variable = !string.IsNullOrEmpty(state.variableText)
            ? state.variableText[0]
            : state.variable;
        ball.ApplySnapshotState(state.inputMode, state.numberValue, variable,
            state.variablePower,
            string.IsNullOrEmpty(state.displayedKey) ? state.content : state.displayedKey,
            state.isSolverOutput, state.isLockedByPlayer);

        var directional = ball.GetComponent<DirectionalOperator>();
        if (directional != null)
            directional.SetFacingRaw((DirectionalOperator.Facing)Mathf.Clamp(state.facing, 0, 3));

        var rotation = ball.GetComponent<GridTriangleRotation>();
        if (rotation != null) rotation.CancelPending();
    }

    private static void ValidateSnapshot(GameBoardState state)
    {
        var ids = new HashSet<string>();
        var positions = new HashSet<Vector2Int>();
        foreach (GameBallState ball in state.balls ?? Array.Empty<GameBallState>())
        {
            if (ball == null || string.IsNullOrWhiteSpace(ball.id))
                throw new InvalidOperationException("Snapshot contains a ball without an ID.");
            if (!ids.Add(ball.id))
                throw new InvalidOperationException("Snapshot contains duplicate ball ID: " + ball.id);
            if (!positions.Add(new Vector2Int(ball.x, ball.y)))
                throw new InvalidOperationException("Snapshot contains overlapping balls.");
            if (ball.inputMode < 0 || ball.inputMode > 2)
                throw new InvalidOperationException("Snapshot contains an invalid input mode: " + ball.id);
            if (ball.facing < 0 || ball.facing > 3)
                throw new InvalidOperationException("Snapshot contains an invalid facing: " + ball.id);
        }

        var bracketPositions = new HashSet<Vector2Int>();
        foreach (BracketCellState bracket in state.bracketCells ?? Array.Empty<BracketCellState>())
        {
            if (bracket == null) continue;
            if (bracket.level < 1 || bracket.level > 3)
                throw new InvalidOperationException("Snapshot contains an invalid bracket level.");
            if (!bracketPositions.Add(new Vector2Int(bracket.x, bracket.y)))
                throw new InvalidOperationException("Snapshot contains duplicate bracket cells.");
        }
    }
}
