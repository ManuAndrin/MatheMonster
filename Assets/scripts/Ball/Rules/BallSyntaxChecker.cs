using System.Collections.Generic;
using UnityEngine;

// Per-ball local syntax validation. Runs before the rewrite engine and
// marks balls red if they have no valid role in their immediate neighborhood.
// Under the new semantics:
//   - numbers, algebra, '/N', '/x'       -> operands  (merge by adjacency)
//   - sin/cos/..., %, !, 1/x              -> functions (consume one operand)
//   - -, /, ^, ^N, ^x, *, +               -> operators
//   - (, )                                -> brackets
//   - =                                   -> region splitter
public static class BallSyntaxChecker
{
    

    public static void MarkLocalSyntaxErrors(
    List<BallNumber> cluster,
    Dictionary<BallNumber, List<BallNumber>> neighborsByBall,
    HashSet<BallNumber> ambiguous)
{
    foreach (BallNumber ball in cluster)
    {
        if (ball == null) continue;

        string content = ball.GetMathContent().Trim();
        if (content.Length == 0) continue;

        if (BallShapes.IsFunctionalShape(content))
            continue;

        if (!neighborsByBall.TryGetValue(ball, out var neighbors))
            continue;

        int operandNeighbors = 0;
        int operatorNeighbors = 0;
        int functionNeighbors = 0;

        foreach (BallNumber nb in neighbors)
        {
            string nbText = nb.GetMathContent().Trim();
            if (BallShapes.IsFunctionalShape(nbText)) continue;
            if (IsFunction(nbText)) functionNeighbors++;
            if (IsOperand(nbText) || nbText.Length == 0) { operandNeighbors++; }
            if (IsOperator(nbText)) { operatorNeighbors++; continue; }
        }

        int argumentSlots = operandNeighbors + functionNeighbors;
        bool red = false;

        if (IsOperator(content))
        {
            foreach (BallNumber nb in neighbors)
            {
                if (IsOperator(nb.GetMathContent().Trim())) { red = true; break; }
            }
        }

        if (IsFunction(content))
        {
            // Under BallSides, only the Out-side neighbor can connect, so
            // the neighbors list already contains at most one operand.
            // Count only operand-classified neighbors to be safe.
            int operandCount = 0;
            foreach (BallNumber nb in neighbors)
            {
                string nbText = nb.GetMathContent().Trim();
                if (BallShapes.IsFunctionalShape(nbText)) continue;
                if (IsOperand(nbText) || nbText.Length == 0) operandCount++;
            }
            if (operandCount != 1) red = true;
        }
        else if (IsDirectionalOperator(content))
        {
            if (argumentSlots != 2) red = true;
        }
        else if (MathSyntax.IsPowerBall(content))
        {
            if (argumentSlots != 1) red = true;
        }
        else if (IsOperator(content))
        {
            if (argumentSlots < 2) red = true;
        }
        else if (IsOperand(content))
        {
            if (functionNeighbors >= 2) red = true;
        }

        if (red) ambiguous.Add(ball);
    }
}

/// <summary>
/// Walk every 4-adjacency pair on the board and flag both balls red if
/// they present Out to each other. Out/Out is a structural violation, not
/// a connection, so it's checked here rather than in GridConnectionRules.
/// </summary>
public static void MarkOutOutViolations(
    GridBoard board,
    IList<BallNumber> balls,
    HashSet<BallNumber> ambiguous)
{
    if (board == null || balls == null) return;

    for (int i = 0; i < balls.Count; i++)
    {
        var a = balls[i];
        if (a == null) continue;
        var ca = board.CellOf(a);
        if (ca == null) continue;

        foreach (var d in GridBoard.FourNeighbors)
        {
            var cb = ca.Value + d;
            if (!board.TryGet(cb, out var b)) continue;
            if (b == null || b == a) continue;
            if (balls.IndexOf(b) < 0) continue;
            if (GridConnectionRules.IsOutOutViolation(board, a, b))
            {
                ambiguous.Add(a);
                ambiguous.Add(b);
            }
        }
    }
}

    // --- helpers ---

    private static bool IsOperand(string content)
    {
        if (content.Length == 0) return false;
        if (double.TryParse(content,
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out _))
            return true;
        if (content.Length == 1 && MathSyntax.IsVariableLetter(content[0])) return true;
        if (MathSyntax.IsConstantName(content)) return true;
        // '/', '/N', '/x' are NUMBERS under the new rules.
        if (MathSyntax.IsFractionBall(content)) return true;
        // 'N/D' numeric fraction literals ('1/2', '-2/3') are also NUMBERS.
        if (MathSyntax.IsFractionLiteral(content, out _)) return true;
        return false;
    }

    private static bool IsFunction(string content)
    {
        string lower = content.ToLowerInvariant();
        if (MathSyntax.IsUnaryFunctionName(lower)) return true;
        if (lower == "%" || lower == "!" || lower == "1/x") return true;
        return false;
    }

    private static bool IsOperator(string content)
    {
        return DirectionalOperator.IsDirectionalOperatorText(content) ||
               MathSyntax.IsPowerBall(content) ||
               content == "*" || content == "\u00d7" || content == "+";
    }

    private static bool IsDirectionalOperator(string content)
    {
        return DirectionalOperator.IsDirectionalOperatorText(content);
    }


}