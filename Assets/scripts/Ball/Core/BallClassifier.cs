using System.Globalization;

/// <summary>
/// Mode-independent recognition of mathematical tokens. Functional-token
/// lookup is deliberately not performed here; BallInterpreter decides
/// whether that registry may be consulted in the active mode.
/// </summary>
public static class BallClassifier
{
    /// <summary>
    /// Recognizes only mathematical content. Returns Unknown when the token
    /// is not mathematical, leaving functional/text interpretation to the
    /// mode-aware BallInterpreter.
    /// </summary>
    public static BallClassification ClassifyMath(string content)
    {
        string token = (content ?? string.Empty).Trim();
        if (token.Length == 0)
            return Result(BallCategory.Unknown, BallSubcategory.None);

        string normalized = BallShapes.Normalize(token);

        // Named constants must be handled before the single-letter rule.
        if (normalized == "pi" || normalized == "π" || normalized == "e" ||
            normalized == "φ" || normalized == "phi")
            return Result(BallCategory.Numbers, BallSubcategory.IrrationalNumbers);
        if (normalized == "i")
            return Result(BallCategory.Numbers, BallSubcategory.ImaginaryNumbers);

        if (MathSyntax.IsFractionLiteral(token, out _) || MathSyntax.IsFractionBall(token))
            return Result(BallCategory.Numbers, BallSubcategory.Fractions);

        if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
        {
            if (token.IndexOf('.') >= 0)
                return Result(BallCategory.Numbers, BallSubcategory.Decimals);

            return token.StartsWith("-")
                ? Result(BallCategory.Numbers, BallSubcategory.NegativeIntegers)
                : Result(BallCategory.Numbers, BallSubcategory.WholeNumbers);
        }

        if (token.Length == 1 && MathSyntax.IsVariableLetter(token[0]))
            return Result(BallCategory.AlgebraicLetters, BallSubcategory.SingleLetters);

        if (MathSyntax.IsUnaryFunctionName(normalized) || normalized == "1/x")
            return ClassifyMathFunction(normalized);

        if (MathSyntax.IsPowerBall(token))
            return Result(BallCategory.MathOperators, BallSubcategory.PowerOperators);

        if (IsArithmeticOperator(normalized))
            return Result(BallCategory.MathOperators, BallSubcategory.ArithmeticOperators);

        if (IsComparisonOperator(normalized))
            return Result(BallCategory.MathOperators, BallSubcategory.ComparisonOperators);

        if (IsOtherOperator(normalized))
            return Result(BallCategory.MathOperators, BallSubcategory.OtherOperators);

        if (ContainsOnlyMathematicalTokens(token))
        {
            string functionName = FindFunctionName(token);
            if (!string.IsNullOrEmpty(functionName))
                return ClassifyMathFunction(functionName);

            if (token.IndexOf('√') >= 0)
                return Result(BallCategory.MathFunctions, BallSubcategory.RootFunctions);

            return Result(BallCategory.MathOperators, BallSubcategory.OtherOperators);
        }

        return Result(BallCategory.Unknown, BallSubcategory.None);
    }

    /// <summary>Classifies non-mathematical content as ordinary text.</summary>
    public static BallClassification ClassifyText(string content)
    {
        string token = (content ?? string.Empty).Trim();
        if (token.Length == 0)
            return Result(BallCategory.Unknown, BallSubcategory.None);

        bool isWord = true;
        foreach (char c in token)
        {
            if (!char.IsLetter(c))
            {
                isWord = false;
                break;
            }
        }

        return isWord
            ? Result(BallCategory.Text, BallSubcategory.Words)
            : Result(BallCategory.Text, BallSubcategory.OtherText);
    }

    /// <summary>
    /// Mode-independent classification. Non-mathematical tokens are returned
    /// as text here; BallInterpreter performs the separately gated functional
    /// lookup when the active mode permits it.
    /// </summary>
    public static BallClassification Classify(string content)
    {
        BallClassification math = ClassifyMath(content);
        return math.Category != BallCategory.Unknown ? math : ClassifyText(content);
    }

    private static BallClassification ClassifyMathFunction(string token)
    {
        switch (token)
        {
            case "sin":
            case "cos":
            case "tan":
                return Result(BallCategory.MathFunctions, BallSubcategory.TrigonometricFunctions);
            case "asin":
            case "acos":
            case "atan":
                return Result(BallCategory.MathFunctions, BallSubcategory.InverseTrigonometricFunctions);
            case "log":
            case "ln":
                return Result(BallCategory.MathFunctions, BallSubcategory.LogarithmicFunctions);
            case "root":
            case "sqrt":
                return Result(BallCategory.MathFunctions, BallSubcategory.RootFunctions);
            default:
                return Result(BallCategory.MathFunctions, BallSubcategory.OtherFunctions);
        }
    }

    private static bool ContainsOnlyMathematicalTokens(string token)
    {
        bool hasMathSyntax = false;
        for (int i = 0; i < token.Length; i++)
        {
            char c = token[i];
            if (char.IsWhiteSpace(c) || char.IsDigit(c) || c == '.') continue;

            if (char.IsLetter(c))
            {
                int start = i;
                while (i + 1 < token.Length && char.IsLetter(token[i + 1])) i++;
                string identifier = token.Substring(start, i - start + 1).ToLowerInvariant();
                if (identifier.Length == 1 && MathSyntax.IsVariableLetter(identifier[0])) continue;
                if (MathSyntax.IsFunctionName(identifier) || MathSyntax.IsConstantName(identifier))
                {
                    hasMathSyntax = true;
                    continue;
                }
                return false;
            }

            if (c == '+' || c == '-' || c == '*' || c == '/' || c == '^' ||
                c == '=' || c == '<' || c == '>' || c == '%' || c == '!' ||
                c == '×' || c == '÷' || c == ',' || c == '√')
            {
                hasMathSyntax = true;
                continue;
            }
            return false;
        }
        return hasMathSyntax;
    }

    private static string FindFunctionName(string token)
    {
        for (int i = 0; i < token.Length; i++)
        {
            if (!char.IsLetter(token[i])) continue;
            int start = i;
            while (i + 1 < token.Length && char.IsLetter(token[i + 1])) i++;
            string identifier = token.Substring(start, i - start + 1).ToLowerInvariant();
            if (MathSyntax.IsFunctionName(identifier)) return identifier;
        }
        return string.Empty;
    }

    private static bool IsArithmeticOperator(string token)
        => token == "+" || token == "-" || token == "*" || token == "×" || token == "÷";

    private static bool IsComparisonOperator(string token)
        => token == "=" || token == "<" || token == ">";

    private static bool IsOtherOperator(string token)
        => token == "/" || token == "^" || token == "%" || token == "!";

    private static BallClassification Result(BallCategory category, BallSubcategory subcategory)
        => new BallClassification(category, subcategory);
}
