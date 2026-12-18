using System;
using System.Collections.Generic;
using MatheMonster.GameCore;

/// <summary>
/// Converts the existing Unity board into a Unity-independent snapshot.
/// This is deliberately one-way for now: it does not alter the live board,
/// create GameObjects, or replace the solver's BallNumber references.
/// </summary>
public static class GridBoardStateAdapter
{
    /// <summary>
    /// Captures ball content, stable runtime IDs, grid positions, and bracket
    /// levels from a live GridBoardManager.
    /// </summary>
    public static GameBoardState Capture(GridBoardManager boardManager)
    {
        var state = new GameBoardState();
        if (boardManager == null || boardManager.Board == null)
            return state;

        var balls = new List<GameBallState>();
        var seenIds = new HashSet<string>();

        foreach (var entry in boardManager.Board.AllCells)
        {
            BallNumber ball = entry.Value;
            if (ball == null)
                continue;

            GridBall gridBall = ball.GetComponent<GridBall>();
            if (gridBall == null)
            {
                throw new InvalidOperationException(
                    "A ball on GridBoard is missing its GridBall component.");
            }

            string ballId = gridBall.BallId;
            if (!seenIds.Add(ballId))
            {
                throw new InvalidOperationException(
                    "Two balls on the same board have the same BallId: " + ballId);
            }

            balls.Add(new GameBallState(
                ballId,
                ball.GetContentForAvailability(),
                entry.Key.x,
                entry.Key.y));
        }

        state.balls = balls.ToArray();

        var bracketCells = new List<BracketCellState>();
        foreach (var entry in boardManager.Board.AllBracketCells)
        {
            bracketCells.Add(new BracketCellState(
                entry.Key.x,
                entry.Key.y,
                entry.Value));
        }

        state.bracketCells = bracketCells.ToArray();
        return state;
    }
}
