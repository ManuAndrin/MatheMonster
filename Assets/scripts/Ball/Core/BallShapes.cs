using UnityEngine;

public enum BallShape
{
    Number,
    DirectionalOperatorStraight,
    DirectionalOperatorTurn,
    Function,
    NonDirectionalOperator,
    FunctionalOperator,
    Monster,
    Text
}

/// <summary>
/// Content → shape classification. THE single source of truth for
/// "what does this content look like / does it point".
///
/// Deliberately separate from DirectionalOperator.IsDirectionalOperatorText,
/// which is the SOLVER's predicate and must stay at exactly -, /, ^ so
/// BallSyntaxChecker behaves byte-identically to before. This class is the
/// VISUAL/PHYSICAL predicate and is allowed to grow.
/// </summary>
public static class BallShapes
{
    // Directional tokens (both math and pipe). All currently render as the
    // Straight triangle. Move a token into TurnTokens to give it the turn
    // sprite; nothing else needs to change.
    private static readonly string[] StraightDirectionalTokens =
    {
        "-", "/", "^",
        "out", "output", "<", ">", "direction", "in", "input",
        "copy", "copyer",
    };

    private static readonly string[] TurnDirectionalTokens =
    {
        // Empty for now. Add tokens here to give them the Turn sprite.
    };

    private static readonly string[] FunctionTokens =
    {
        // Suffix-prefix forms (handled separately by MathSyntax):
        // "/N", "/x", "^N", "^x", "1/x", "%", "!" are checked below.
        "root", "log", "factorial",
        "sin", "cos", "tan",
        "asin", "acos", "atan",
    };

    private static readonly string[] NonDirectionalOperatorTokens =
    {
        "+", "*", "=", "\u00d7", "\u00f7",
    };

    private static readonly string[] FunctionalOperatorTokens =
    {
        "save", "push", "create", "delete", "deleter", "on", "off",
        "immovable", "stop", "pause",
        "pull", "puller",
        "lock", "locker",
        "rocket", "rocketpush",
        "rocketpull", "rocketpuller",
        "walk", "walker",
    };

        public static string DisplayGlyph(string content)
    {
        string t = Normalize(content);

        // ^ (and ^n, ^x) renders as a diamond with a gap.
        if (t == "^" || t.StartsWith("^"))
            return "\u22C4"; // ⋄

        // sqrt prefix → √
            if (t.StartsWith("sqrt "))
                return "\u221A" + content.Substring(content.IndexOf(' ') + 1).Trim();
            if (t == "sqrt")
                return "\u221A";

                
        switch (t)
        {
            case "/": return "\u00F7";           // ÷ (keeps the directional triangle shape)
            case "*": return "\u00D7";           // × (optically centred multiplication glyph)
            case "pi": return "\u03C0";          // π

            case "out":
            case "output":
            case "in":
            case "input":
            case "direction":
            case "<":
            case ">":
                return "\u25B2";   // ▲

            case "on":  return "\u25B6";         // ▶
            case "off": return "\u25AE\u25AE";   // ▮▮

            case "save":   return "\u25A3";      // ▣
            case "push":   return "\u21EA";      // ⇪
            case "create": return "\u2727";      // ✧
            case "delete":
            case "deleter": return "\u2716";     // ✖

            case "immovable":
            case "stop":
            case "pause":
                return "\u25A0";                 // ■

            case "copy":
            case "copyer":
                return "\u2398";                 // ⎘

            case "pull":
            case "puller":
                return "\u21E9";   // ⇩
            case "lock":
            case "locker":
                return "\u22C8";   // ⋈
            case "rocket":
            case "rocketpush":
                return "\u21A5";   // ↥
            case "rocketpull":
            case "rocketpuller":
                return "\u21A7";   // ↧
            case "walk":
            case "walker":
                return "\u00BB";   // »
            
        }
        return content;
    }

    public static string Normalize(string content)
        => (content ?? string.Empty).Trim().ToLowerInvariant().Replace(" ", "");

    // ---- Token predicates ----

    public static bool IsStraightDirectionalContent(string content)
    {
        string t = Normalize(content);
        foreach (var token in StraightDirectionalTokens)
            if (t == token) return true;
        return false;
    }

    public static bool IsTurnDirectionalContent(string content)
    {
        string t = Normalize(content);
        foreach (var token in TurnDirectionalTokens)
            if (t == token) return true;
        return false;
    }

        public static bool IsFunctionContent(string content)
    {
        string t = Normalize(content);
        
        // "/n" and "/x" are fractions (numbers), not functions.
        // "^n" is a power function, so it stays in the function block below.
        if (t.StartsWith("/")) return false;

        if (MathSyntax.IsUnaryFunctionName(t)) return true;
        if (t == "%" || t == "!" || t == "1/x") return true;
        if (MathSyntax.IsUnaryPrefixName(t)) return true;
        return false;
    }

    public static bool IsNonDirectionalOperatorContent(string content)
    {
        string t = Normalize(content);
        foreach (var token in NonDirectionalOperatorTokens)
            if (t == token) return true;
        return false;
    }

    public static bool IsFunctionalOperatorContent(string content)
    {
        string t = Normalize(content);
        foreach (var token in FunctionalOperatorTokens)
            if (t == token) return true;
        return false;
    }

    // ---- Legacy predicates kept for callers (BallSyntaxChecker,
    //      BallAppearance, SquareOperator, DirectionalTransferRules) ----

    /// <summary>Any directional ball (Straight or Turn).</summary>
    public static bool IsTriangleContent(string content)
        => IsStraightDirectionalContent(content) || IsTurnDirectionalContent(content);

    /// <summary>Any functional operator ball (old "square").</summary>
    public static bool IsSquareContent(string content)
        => IsFunctionalOperatorContent(content);

    public static bool IsDirectionalContent(string content)
        => IsTriangleContent(content);

    // ---- THE classifier ----

    
public static BallShape ShapeOf(string content)
{
    string token = (content ?? string.Empty).Trim();

    // Empty balls keep their existing empty-sprite handling.
    if (token.Length == 0)
        return BallShape.Number;

    // Preserve all existing special visual shapes.
    if (IsTurnDirectionalContent(token))
        return BallShape.DirectionalOperatorTurn;

    if (IsStraightDirectionalContent(token))
        return BallShape.DirectionalOperatorStraight;

    if (IsFunctionalOperatorContent(token))
        return BallShape.FunctionalOperator;

    if (IsFunctionContent(token))
        return BallShape.Function;

    if (IsNonDirectionalOperatorContent(token))
        return BallShape.NonDirectionalOperator;

    // Use the mathematical classifier for tokens that aren't covered
    // by the visual token lists above.
    BallClassification classification = BallClassifier.ClassifyMath(token);

    switch (classification.Category)
    {
        case BallCategory.Numbers:
        case BallCategory.AlgebraicLetters:
            return BallShape.Number;

        case BallCategory.MathFunctions:
            return BallShape.Function;

        case BallCategory.MathOperators:
            return BallShape.NonDirectionalOperator;

        case BallCategory.Unknown:
        default:
            return BallShape.Text;
    }
}


    /// <summary>
    /// "Functional shape" = a ball that is visually non-circular for reasons
    /// other than being a math directional operator. Used by BallSyntaxChecker
    /// to exclude these balls from math adjacency.
    ///
    /// Invariant: -, /, ^ are directional triangles *and* math. They must
    /// NOT be functional shapes.
    /// </summary>
    public static bool IsFunctionalShape(string content)
    {
        if (DirectionalOperator.IsDirectionalOperatorText(content)) return false;
        return IsTriangleContent(content) || IsSquareContent(content);
    }
}