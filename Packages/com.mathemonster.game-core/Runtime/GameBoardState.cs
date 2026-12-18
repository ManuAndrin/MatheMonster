#nullable enable

using System;

namespace MatheMonster.GameCore
{
    /// <summary>
    /// Integer grid coordinate. Deliberately independent of Unity's Vector2Int.
    /// </summary>
    [Serializable]
    public struct GridPosition : IEquatable<GridPosition>
    {
        public int x;
        public int y;

        public GridPosition(int x, int y)
        {
            this.x = x;
            this.y = y;
        }

        public bool Equals(GridPosition other) => x == other.x && y == other.y;

        public override bool Equals(object? obj)
            => obj is GridPosition other && Equals(other);

        public override int GetHashCode()
        {
            unchecked { return (x * 397) ^ y; }
        }
    }

    /// <summary>
    /// The gameplay-relevant state of one ball. Visuals, GameObjects, transforms,
    /// input components and solver presentation are intentionally excluded.
    /// </summary>
    [Serializable]
    public sealed class GameBallState
    {
        public string id = "";
        public string content = "";
        // Stored as an integer so GameCore does not depend on Unity enums.
        public int inputMode = 2;
        public int numberValue;
        public char variable;
        // JsonUtility does not reliably serialize char fields. This string is
        // the wire-safe mirror used by Unity clients and the headless server.
        public string variableText = "";
        public int variablePower;
        public string displayedKey = "";
        public bool isSolverOutput;
        public bool isLockedByPlayer;
        public bool isMonster;
        public string monsterKey = "";
        public bool isBagBall;
        public bool isMultiBallMonsterPart;
        public string monsterGroupId = "";
        public string multiBallMonsterKey = "";
        public int relativeX;
        public int relativeY;
        public int facing;
        public int x;
        public int y;

        public GameBallState()
        {
        }

        public GameBallState(string id, string content, int x, int y)
        {
            this.id = id ?? "";
            this.content = content ?? "";
            this.displayedKey = this.content;
            this.x = x;
            this.y = y;
        }

        public GridPosition Position => new GridPosition(x, y);

        public void SyncVariableFromText()
        {
            if (!string.IsNullOrEmpty(variableText))
                variable = variableText[0];
            else if (variable != '\0')
                variableText = variable.ToString();
        }

        public GameBallState Clone()
        {
            return new GameBallState(id, content, x, y)
            {
                inputMode = inputMode,
                numberValue = numberValue,
                variable = variable,
                variableText = variableText,
                variablePower = variablePower,
                displayedKey = displayedKey,
                isSolverOutput = isSolverOutput,
                isLockedByPlayer = isLockedByPlayer,
                isMonster = isMonster,
                monsterKey = monsterKey,
                isBagBall = isBagBall,
                isMultiBallMonsterPart = isMultiBallMonsterPart,
                monsterGroupId = monsterGroupId,
                multiBallMonsterKey = multiBallMonsterKey,
                relativeX = relativeX,
                relativeY = relativeY,
                facing = facing
            };
        }
    }

    /// <summary>
    /// Bracket depth is stored per cell in the current Unity board model,
    /// independently of the ball occupying that cell.
    /// </summary>
    [Serializable]
    public sealed class BracketCellState
    {
        public int x;
        public int y;
        public int level;

        public BracketCellState()
        {
        }

        public BracketCellState(int x, int y, int level)
        {
            this.x = x;
            this.y = y;
            this.level = level;
        }

        public GridPosition Position => new GridPosition(x, y);
    }

    /// <summary>
    /// Unity-independent board state and basic board invariants.
    /// This is the first shared data layer; it does not yet contain the
    /// mathematical equation solver or Unity presentation behaviour.
    /// Public fields keep the snapshot compatible with Unity JsonUtility.
    /// </summary>
    [Serializable]
    public sealed class GameBoardState
    {
        public GameBallState[] balls = new GameBallState[0];
        public BracketCellState[] bracketCells = new BracketCellState[0];

        public bool TryGetBall(string ballId, out GameBallState ball)
        {
            if (!string.IsNullOrEmpty(ballId) && balls != null)
            {
                for (int i = 0; i < balls.Length; i++)
                {
                    if (balls[i] != null && balls[i].id == ballId)
                    {
                        ball = balls[i];
                        return true;
                    }
                }
            }

            ball = null!;
            return false;
        }

        public bool IsOccupied(int x, int y, string? exceptBallId = null)
        {
            if (balls == null) return false;

            for (int i = 0; i < balls.Length; i++)
            {
                GameBallState ball = balls[i];
                if (ball == null || ball.id == exceptBallId) continue;
                if (ball.x == x && ball.y == y) return true;
            }

            return false;
        }

        public bool TryPlaceBall(GameBallState ball)
        {
            if (ball == null || string.IsNullOrWhiteSpace(ball.id)) return false;
            if (TryGetBall(ball.id, out _)) return false;
            if (IsOccupied(ball.x, ball.y)) return false;

            GameBallState[] currentBalls = balls ?? Array.Empty<GameBallState>();
            int count = currentBalls.Length;
            var next = new GameBallState[count + 1];

            for (int i = 0; i < count; i++)
                next[i] = currentBalls[i];

            next[count] = ball.Clone();
            balls = next;
            return true;
        }

        public bool TryMoveBall(string ballId, int x, int y)
        {
            if (!TryGetBall(ballId, out GameBallState ball)) return false;
            if (IsOccupied(x, y, ballId)) return false;

            ball.x = x;
            ball.y = y;
            return true;
        }

        public bool RemoveBall(string ballId)
        {
            if (!TryGetBall(ballId, out _)) return false;

            int count = balls.Length;
            var next = new GameBallState[count - 1];
            int target = 0;

            for (int i = 0; i < count; i++)
            {
                if (balls[i] == null || balls[i].id != ballId)
                    next[target++] = balls[i];
            }

            balls = next;
            return true;
        }

        public int GetBracketLevel(int x, int y)
        {
            if (bracketCells == null) return 0;

            for (int i = 0; i < bracketCells.Length; i++)
            {
                BracketCellState cell = bracketCells[i];
                if (cell != null && cell.x == x && cell.y == y)
                    return cell.level;
            }

            return 0;
        }

        public void SetBracketLevel(int x, int y, int level)
        {
            if (bracketCells == null)
                bracketCells = new BracketCellState[0];

            if (level < 0) level = 0;
            if (level > 3) level = 3;

            int existingIndex = -1;
            for (int i = 0; i < bracketCells.Length; i++)
            {
                BracketCellState cell = bracketCells[i];
                if (cell != null && cell.x == x && cell.y == y)
                {
                    existingIndex = i;
                    break;
                }
            }

            if (level == 0)
            {
                if (existingIndex < 0) return;

                var next = new BracketCellState[bracketCells.Length - 1];
                int target = 0;
                for (int i = 0; i < bracketCells.Length; i++)
                    if (i != existingIndex) next[target++] = bracketCells[i];

                bracketCells = next;
                return;
            }

            if (existingIndex >= 0)
            {
                bracketCells[existingIndex].level = level;
                return;
            }

            var expanded = new BracketCellState[bracketCells.Length + 1];
            Array.Copy(bracketCells, expanded, bracketCells.Length);
            expanded[expanded.Length - 1] = new BracketCellState(x, y, level);
            bracketCells = expanded;
        }

        public GameBoardState Clone()
        {
            var copy = new GameBoardState();
            GameBallState[] sourceBalls = balls ?? Array.Empty<GameBallState>();
            BracketCellState[] sourceBracketCells = bracketCells ?? Array.Empty<BracketCellState>();
            copy.balls = new GameBallState[sourceBalls.Length];
            for (int i = 0; i < sourceBalls.Length; i++)
                copy.balls[i] = sourceBalls[i] == null ? null! : sourceBalls[i].Clone();

            copy.bracketCells = new BracketCellState[sourceBracketCells.Length];
            for (int i = 0; i < sourceBracketCells.Length; i++)
            {
                BracketCellState cell = sourceBracketCells[i];
                copy.bracketCells[i] = cell == null
                    ? null!
                    : new BracketCellState(cell.x, cell.y, cell.level);
            }

            return copy;
        }
    }
}
