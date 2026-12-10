using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;

// Parses and evaluates equation text, including implicit multiplication and functions.
public static class MathEquationSolver
{
    public const char UnknownSymbol = '\u0001';
    public const char ImplicitMultiplicationSymbol = '\u0002';

    // Letter used to substitute UnknownSymbol during numeric evaluation.
    // Greek alpha: char.IsLetter == true (parsed as a Variable), single
    // character (so the parser accepts it), and cannot collide with any
    // reserved identifier (pi, e, i, sin, cos, …) or any user variable
    // (MatheMonster only allows a-z, A-Z).
    private const char UnknownSubstituteLetter = '\u03B1';

    public static bool TryValidateExpression(string expression)
    {
        if (string.IsNullOrWhiteSpace(expression))
        {
            return true;
        }

        return MathExpressionParser.TryParse(expression, out _, out _);
    }

    public static HashSet<char> GetVariables(string expression)
    {
        HashSet<char> variables = new HashSet<char>();
        for (int index = 0; index < expression.Length;)
        {
            if (!char.IsLetter(expression[index]))
            {
                index++;
                continue;
            }

            int start = index++;
            while (index < expression.Length && char.IsLetter(expression[index]))
            {
                index++;
            }

            string identifier = expression.Substring(start, index - start);
            if (identifier.Length == 1 && !MathExpressionParser.IsReservedIdentifier(identifier))
            {
                variables.Add(identifier[0]);
            }
        }

        return variables;
    }

    public static string ReplaceVariableWithUnknown(string expression, char variable)
    {
        return TransformIdentifiers(expression, identifier =>
            identifier.Length == 1 && identifier[0] == variable
                ? UnknownSymbol.ToString()
                : identifier);
    }

    public static string SubstituteVariables(
        string expression,
        IDictionary<char, double> variables)
    {
        if (variables == null)
        {
            throw new ArgumentNullException(nameof(variables));
        }

        return TransformIdentifiers(expression, identifier =>
        {
            if (identifier.Length != 1 ||
                !variables.TryGetValue(identifier[0], out double value))
            {
                return identifier;
            }

            return "(" + value.ToString("G", CultureInfo.InvariantCulture) + ")";
        });
    }

    private static string TransformIdentifiers(string expression, Func<string, string> transform)
    {
        StringBuilder result = new StringBuilder(expression.Length);
        for (int index = 0; index < expression.Length;)
        {
            if (!char.IsLetter(expression[index]))
            {
                result.Append(expression[index++]);
                continue;
            }

            int start = index++;
            while (index < expression.Length && char.IsLetter(expression[index]))
            {
                index++;
            }

            result.Append(transform(expression.Substring(start, index - start)));
        }

        return result.ToString();
    }

    // ================================================================
    // Equation solving
    // ================================================================
    //
    // Numeric root-finder. Works for any equation with a real root,
    // including cases where the unknown appears multiple times
    // (e.g. "x + x = 4", "x*x = 9", "x^2 + x = 6"). Uses Newton's
    // method over a seed grid, with bisection fallback. Deterministic
    // for a given equation + seed order.
    //
    // Returns one real root. Complex roots are not supported — equations
    // with only complex solutions return false.
    //
    // The old single-occurrence-exact solver has been removed. All
    // callers go through this method now.

    public static bool TrySolve(string equation, out string result)
    {
        return TrySolve(equation, new Dictionary<char, double>(), out result);
    }

    public static bool TrySolve(
        string equation,
        IDictionary<char, double> variables,
        out string result)
    {
        result = string.Empty;
        if (variables == null)
        {
            throw new ArgumentNullException(nameof(variables));
        }

        if (!TrySplitAtEquals(equation, out string lhs, out string rhs))
        {
            return false;
        }

        // One side must contain the unknown, the other must not, or both
        // must (for cases like "x + 1 = x + 2" which have no solution,
        // the numeric search will simply fail to find a root).
        bool lhsHasUnknown = lhs.IndexOf(UnknownSymbol) >= 0;
        bool rhsHasUnknown = rhs.IndexOf(UnknownSymbol) >= 0;
        if (!lhsHasUnknown && !rhsHasUnknown)
        {
            return false;
        }

        if (!TryFindRoot(lhs, rhs, variables, out double root))
        {
            return false;
        }

        result = FormatReal(root);
        return true;
    }

        // ================================================================
    // Classification (root count)
    // ================================================================

    public enum SolveClassification
    {
        NoSolution,         // 0 real roots, or unparseable
        UniqueSolution,     // exactly 1 real root  -> bright green
        MultipleSolutions,  // >=2 distinct real roots -> light green
        Identity,           // F(x) === 0 for all x   -> dark green
    }

    /// <summary>
    /// Same solving as TrySolve (fills `result` with one root on success),
    /// but also reports how many roots the equation has. Does not change
    /// solve behavior — only adds classification.
    /// </summary>
    public static SolveClassification ClassifyAndSolve(
        string equation,
        IDictionary<char, double> variables,
        out string result)
    {
        result = string.Empty;
        if (variables == null) throw new ArgumentNullException(nameof(variables));

        if (!TrySplitAtEquals(equation, out string lhs, out string rhs))
            return SolveClassification.NoSolution;

        bool lhsHasUnknown = lhs.IndexOf(UnknownSymbol) >= 0;
        bool rhsHasUnknown = rhs.IndexOf(UnknownSymbol) >= 0;
        if (!lhsHasUnknown && !rhsHasUnknown)
            return SolveClassification.NoSolution;

        string lhsSub = ReplaceUnknownWith(lhs, UnknownSubstituteLetter);
        string rhsSub = ReplaceUnknownWith(rhs, UnknownSubstituteLetter);

        var evalVars = new Dictionary<char, double>(variables);

        Func<double, (bool ok, double val)> F = x =>
        {
            evalVars[UnknownSubstituteLetter] = x;
            if (!TryEvaluateNumericExpression(lhsSub, evalVars, out double l)) return (false, 0);
            if (!TryEvaluateNumericExpression(rhsSub, evalVars, out double r)) return (false, 0);
            double d = l - r;
            return (double.IsFinite(d), d);
        };

        if (variables.ContainsKey(UnknownSubstituteLetter))
            return SolveClassification.NoSolution;

        // Identity test first — if F(x) is ~0 everywhere, we have nothing to solve.
        if (EquationRootFinder.IsIdentityZero(F))
        {
            // Still try to produce a root for the fill (any value works),
            // but the caller should prefer the "identity" tint.
            if (EquationRootFinder.TryFindRoot(F, out double anyRoot))
                result = FormatReal(anyRoot);
            return SolveClassification.Identity;
        }

        int brackets = EquationRootFinder.CountSignChangeBrackets(F);

        if (brackets == 0)
        {
            // No sign change — could be a double root that touches zero.
            // Try Newton from seeds; if it lands on a verified root, count it as 1.
            if (EquationRootFinder.TryFindRoot(F, out double candidate))
            {
                result = FormatReal(candidate);
                return SolveClassification.UniqueSolution;
            }
            return SolveClassification.NoSolution;
        }

        if (brackets == 1)
        {
            if (EquationRootFinder.TryFindRoot(F, out double candidate))
            {
                result = FormatReal(candidate);
                return SolveClassification.UniqueSolution;
            }
            return SolveClassification.NoSolution;
        }

        // 2 or more sign-change brackets -> at least 2 distinct real roots.
        if (EquationRootFinder.TryFindRoot(F, out double anyRootOk))
            result = FormatReal(anyRootOk);
        return SolveClassification.MultipleSolutions;
    }

        public sealed class Result
    {
        public Dictionary<BallNumber, double> filled = new();
        public HashSet<BallNumber> ambiguous = new();
        public bool attempted;
        // NEW: worst-case classification across every equation touching a blank.
        public MathEquationSolver.SolveClassification classification =
            MathEquationSolver.SolveClassification.UniqueSolution;
        public bool anyBlankSolved;
    }

    private static bool TrySplitAtEquals(string equation, out string lhs, out string rhs)
    {
        lhs = string.Empty;
        rhs = string.Empty;
        if (string.IsNullOrEmpty(equation)) return false;

        int idx = equation.IndexOf('=');
        if (idx < 0) return false;
        if (equation.IndexOf('=', idx + 1) >= 0) return false;

        lhs = equation.Substring(0, idx).Trim();
        rhs = equation.Substring(idx + 1).Trim();
        return lhs.Length > 0 && rhs.Length > 0;
    }

    private static bool TryFindRoot(
        string lhs, string rhs, IDictionary<char, double> variables, out double root)
    {
        string lhsSub = ReplaceUnknownWith(lhs, UnknownSubstituteLetter);
        string rhsSub = ReplaceUnknownWith(rhs, UnknownSubstituteLetter);

        // Build the evaluation variable dictionary once. We mutate the
        // substitute letter's value on every evaluation.
        var evalVars = new Dictionary<char, double>(variables);

        Func<double, (bool ok, double val)> F = x =>
        {
            evalVars[UnknownSubstituteLetter] = x;

            if (!TryEvaluateNumericExpression(lhsSub, evalVars, out double l))
                return (false, 0);
            if (!TryEvaluateNumericExpression(rhsSub, evalVars, out double r))
                return (false, 0);

            double d = l - r;
            return (double.IsFinite(d), d);
        };

        // Guard against a caller passing 'α' as a variable — extremely
        // unlikely, but if they do, we cannot distinguish their variable
        // from our substitute letter. Refuse rather than silently corrupt.
        if (variables.ContainsKey(UnknownSubstituteLetter))
        {
            root = 0;
            return false;
        }

        return EquationRootFinder.TryFindRoot(F, out root);
    }

    public static List<double> FindAllRealRoots(
        Func<double, (bool ok, double val)> function,
        int maxRoots = 16) =>
        EquationRootFinder.FindAllRealRoots(function, maxRoots);
    private static string ReplaceUnknownWith(string expression, char replacement)
    {
        if (expression.IndexOf(UnknownSymbol) < 0) return expression;

        var sb = new StringBuilder(expression.Length);
        foreach (char c in expression)
        {
            sb.Append(c == UnknownSymbol ? replacement : c);
        }
        return sb.ToString();
    }

    private static string FormatReal(double value)
    {
        // Snap to nearest integer when we're within float noise, so
        // "x + 5 = 12" renders as "7" and not "6.9999999999999".
        double rounded = System.Math.Round(value, 12);
        if (System.Math.Abs(rounded - System.Math.Round(rounded)) < 1e-9)
        {
            return System.Math.Round(rounded).ToString("G", CultureInfo.InvariantCulture);
        }
        return value.ToString("G", CultureInfo.InvariantCulture);
    }

    // ================================================================
    // Numeric expression evaluation
    // ================================================================

    public static bool TryEvaluateNumericExpression(
        string expression, IDictionary<char, double> variables, out double value) =>
        MathExpressionEvaluator.TryEvaluateNumericExpression(expression, variables, out value);

    public static bool TryEvaluateNumericExpressionComplex(
        string expression, IDictionary<char, double> variables, out Complex value) =>
        MathExpressionEvaluator.TryEvaluateNumericExpressionComplex(expression, variables, out value);
#if UNITY_EDITOR
    // Sanity checks for the numeric solver. Runs once, lazily, on first use
    // in the editor. Failures show as Debug.LogError so they don't crash
    // the game loop.
    private static bool _selfTestsRun;

    internal static void RunSelfTestsIfNeeded()
    {
        if (_selfTestsRun) return;
        _selfTestsRun = true;

        Check("x + 5 = 12",        7d);
        Check("2*x + 3 = 7",       2d);
        Check("x + x = 4",         2d);
        Check("x*x = 9",           3d);       // one of {3, -3}
        Check("x*2 = 6",           3d);
        Check("x - 3 = -5",        -2d);
        Check("3 = x + 1",         2d);
        Check("x^2 = 4",           2d);       // one of {2, -2}

        CheckFalse("x + 1 = x + 2");
        CheckFalse("x*x = -1");               // no real root
        CheckFalse("5 = 5");                  // no unknown
    }

    private static void Check(string equation, double expected)
    {
        string eq = equation.Replace("x", UnknownSymbol.ToString());
        if (!TrySolve(eq, out string result))
        {
            UnityEngine.Debug.LogError($"[MathEquationSolver self-test] TrySolve(\"{equation}\") returned false, expected {expected}.");
            return;
        }
        if (!double.TryParse(result, NumberStyles.Float, CultureInfo.InvariantCulture, out double actual))
        {
            UnityEngine.Debug.LogError($"[MathEquationSolver self-test] TrySolve(\"{equation}\") returned unparsable \"{result}\".");
            return;
        }
        if (Math.Abs(actual - expected) > 1e-6)
        {
            UnityEngine.Debug.LogError($"[MathEquationSolver self-test] TrySolve(\"{equation}\") returned {actual}, expected {expected}.");
        }
    }

    private static void CheckFalse(string equation)
    {
        string eq = equation.Replace("x", UnknownSymbol.ToString());
        if (TrySolve(eq, out string result))
        {
            UnityEngine.Debug.LogError($"[MathEquationSolver self-test] TrySolve(\"{equation}\") returned \"{result}\", expected failure.");
        }
    }
#endif
}