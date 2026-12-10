using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pure decision functions for the directional pipe mechanic. No tick,
/// no state — DirectionalPipeOperator owns those. This class is to the pipe
/// what GridConnectionRules / BallSyntaxChecker are to the solver: small,
/// testable, single-purpose.
///
/// A "pipe" is any directional triangle that is NOT a math operator:
///   in / input / out / output / < / > / direction
/// The source of truth is BallShapes.TriangleTokens; we just exclude
/// DirectionalOperator.IsDirectionalOperatorText so - / ^ never qualify.
///
/// A square on the pipe's BASE side modifies the pipe's verb:
///   push -> Push, save -> Save, create -> Create, off -> Off, on -> Transfer.
/// </summary>
public static class DirectionalTransferRules
{
    public enum PipeMode
    {
        Transfer,   // no modifier square -> plain text transfer
        Push,       // 'push' square behind -> shove balls along tip direction
        Save,       // 'save' square behind -> lock the ball at tip
        Create,     // 'create' square behind -> spawn a ball at tip
        Off,        // 'off' square behind (or wall) -> pipe does nothing
    }

    public static bool IsPipeContent(string raw)
    {
        BallClassification interpretation = Interpret(raw);
        if (interpretation.Category != BallCategory.FunctionalBalls) return false;
        return interpretation.Subcategory == BallSubcategory.InputOutput ||
               interpretation.Subcategory == BallSubcategory.Direction ||
               interpretation.Subcategory == BallSubcategory.OtherTriangleFunctions;
    }

    public static bool IsPipeContent(BallNumber ball)
        => ball != null && ball.IsModeContentValid && IsPipeContent(ball.GetMathContent());

    public static bool IsCopyContent(string raw)
    {
        BallClassification interpretation = Interpret(raw);
        return interpretation.Category == BallCategory.FunctionalBalls &&
               interpretation.Subcategory == BallSubcategory.Copy;
    }

    public static bool IsCopyContent(BallNumber ball)
        => ball != null && ball.IsModeContentValid && IsCopyContent(ball.GetMathContent());

    public static bool IsWall(string content)
    {
        BallClassification interpretation = Interpret(content);
        if (interpretation.Category != BallCategory.FunctionalBalls ||
            interpretation.Subcategory != BallSubcategory.StateControl)
            return false;
        string t = BallShapes.Normalize(content);
        return t == "stop" || t == "immovable" || t == "pause";
    }

    public static bool IsWall(BallNumber ball)
        => ball != null && ball.IsModeContentValid && IsWall(ball.GetMathContent());

    private static BallClassification Interpret(string content)
    {
        var mode = GameModeHost.CurrentMode;
        return mode != null
            ? mode.InterpretContent(content)
            : BallInterpreter.Interpret(content, null);
    }

    private static bool IsSquareBall(BallNumber b)
    {
        if (b == null || !b.IsModeContentValid) return false;
        BallClassification interpretation = b.Interpretation;
        return interpretation.Category == BallCategory.FunctionalBalls &&
               (interpretation.Subcategory == BallSubcategory.CreateDelete ||
                interpretation.Subcategory == BallSubcategory.Movement ||
                interpretation.Subcategory == BallSubcategory.StateControl ||
                interpretation.Subcategory == BallSubcategory.OtherSquareFunctions);
    }

    // ------------------------------------------------------------------
    // Mode (read the square on the pipe's base side)
    // ------------------------------------------------------------------

    /// <summary>
    /// Read the square on the pipe's base side and decide what the pipe
    /// does this tick. Returns Transfer when no modifier square is present.
    /// Walls should never reach here (IsPipeAxisClear rejects them) but we
    /// defensively return Off.
    /// </summary>
    public static PipeMode ReadMode(GridBoard board, Vector2Int baseCell)
    {
        if (board == null) return PipeMode.Transfer;
        var b = board.GetOrNull(baseCell);
        if (b == null || !IsSquareBall(b)) return PipeMode.Transfer;

        string t = BallShapes.Normalize(b.GetRawDisplayedKey());
        switch (t)
        {
            case "push":   return PipeMode.Push;
            case "save":   return PipeMode.Save;
            case "create": return PipeMode.Create;
            case "off":    return PipeMode.Off;
            case "on":     return PipeMode.Transfer;   // on = normal operation
            case "stop":
            case "immovable":
            case "pause":  return PipeMode.Off;        // wall (defensive)
            default:       return PipeMode.Transfer;   // not a square
        }
    }

    // ------------------------------------------------------------------
    // Payload / target checks
    // ------------------------------------------------------------------

    public static bool IsEmptyBall(BallNumber b)
{
    if (b == null || !b.IsModeContentValid) return false;
    if (b.GetRawDisplayedKey().Length != 0) return false;
    if (b.IsSolverOutput) return false;
    if (b.IsLocked) return false;
    if (b.IsBeingEdited) return false;
    if (IsSquareBall(b)) return false;
    // Defensive: math triangles are operators, never pipe targets.
    if (DirectionalOperator.IsDirectionalOperatorText(b.GetRawDisplayedKey())) return false;
    return true;
}

    public static string ExtractPayload(BallNumber source)
{
    if (source == null || !source.IsModeContentValid) return null;
    if (IsSquareBall(source)) return null;
    string raw = source.GetRawDisplayedKey();
    // Math triangles (-, /, ^) are not pipe payloads. They only act
    // as operators inside the equation solver.
    if (DirectionalOperator.IsDirectionalOperatorText(raw)) return null;
    if (!string.IsNullOrEmpty(raw)) return raw;
    if (source.InputMode == BallInputMode.Algebra && source.NumberValue != 0)
        return source.NumberValue.ToString(System.Globalization.CultureInfo.InvariantCulture);
    return null;
}

    public static string ExtractEqualsPayload(MathEquationBuilder.ConnectedEquation eq)
    {
        if (eq == null || eq.slots == null) return null;

        if (eq.slots.Count == 1)
        {
            if (eq.slots[0] is MathEquationBuilder.NumberNode n)
                return n.display;
            return null;
        }

        if (eq.slots.Count == 2)
        {
            if (eq.equationState != 1) return null;
            if (eq.slots[0] is MathEquationBuilder.NumberNode lhs)
                return lhs.display;
            return null;
        }

        return null;
    }

    /// <summary>
    /// 4-adjacency + wall check for the pipe axis. Deliberately NOT
    /// GridConnectionRules.AreConnected: that uses DirectionalOperator
    /// .AcceptsNeighbor, which is the solver's rule and would reject
    /// number -> equals pipes we want to allow.
    /// </summary>
    public static bool IsPipeAxisClear(GridBoard board, Vector2Int from, Vector2Int to)
    {
        if (board == null) return false;
        if (Mathf.Abs(from.x - to.x) + Mathf.Abs(from.y - to.y) != 1) return false;
        var blocker = board.GetOrNull(to);
        if (blocker == null) return true;
        return !IsWall(blocker);
    }
}