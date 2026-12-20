using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

// Solves for the shared unknown alpha that represents every blank ball in
// a single cluster. Blanks in one cluster all become the same alpha. The
// solver only runs when the cluster is well-formed:
//
//   - Every blank is inside a region that touches at least one '='.
//   - No region contains a real variable ball (VarNode) — variable
//     solving is a separate, game-wide concern.
//   - Every '=' ball that touches a region containing a blank produces
//     the same value for alpha.
//
// Blanks that fail any of these stay blank. Blanks whose '=' regions
// disagree go red.
public static class BlankEquationSolver
{
    public sealed class Result
    {
        public Dictionary<BallNumber, double> filled = new();
        public HashSet<BallNumber> ambiguous = new();
        public bool attempted;
        public MathEquationSolver.SolveClassification classification =
            MathEquationSolver.SolveClassification.UniqueSolution;
        public bool anyBlankSolved;
    }

    // Use the solver's own unknown sentinel so MathEquationSolver.TrySolve
    // treats our rendered blank as "the thing to solve for." Any other
    // character (including Greek alpha) parses as an ordinary variable and
    // TrySolve bails because neither side contains UnknownSymbol.
    private const char AlphaSymbol = MathEquationSolver.UnknownSymbol;
    private static readonly Dictionary<char, double> EmptyVars = new();

    public static Result Solve(List<MathEquationBuilder.ConnectedEquation> equations)
    {
        var result = new Result();
        if (equations == null || equations.Count == 0) return result;

        // ---- 1. Find every blank ball across all equations in the cluster ----
        // A blank may be the entire slot (UnknownNode) OR embedded inside an
        // expression (e.g. blank+2 folds to OpNode with an UnknownNode child).
        // Walk the expression tree, not just the slot root.
        var blankBalls = new HashSet<BallNumber>();
        foreach (var eq in equations)
        {
            if (eq?.slotBalls == null) continue;
            for (int si = 0; si < eq.slots.Count; si++)
            {
                var slot = eq.slots[si];
                var balls = eq.slotBalls[si];
                if (!SlotContainsBlank(slot)) continue;
                if (balls == null) continue;
                foreach (var b in balls)
                {
                    if (b == null) continue;
                    if (!string.IsNullOrEmpty(b.GetMathContent().Trim())) continue;
                    blankBalls.Add(b);
                }
            }
        }
        if (blankBalls.Count == 0) return result;
        result.attempted = true;

        // ---- 2. Reject if any blank's equation contains a real variable ----
        foreach (var eq in equations)
        {
            if (!EquationTouchesAnyBlank(eq, blankBalls)) continue;
            if (EquationContainsVariable(eq))
                return result;   // leave blank, don't go red
        }

        // ---- 3. Render each blank-touching equation with alpha and solve ----
        var alphaSolutions = new List<double>();
        bool anyConflict = false;
        bool hasClassification = false;
        MathEquationSolver.SolveClassification worst =
            MathEquationSolver.SolveClassification.NoSolution;

        foreach (var eq in equations)
        {
            if (!EquationTouchesAnyBlank(eq, blankBalls)) continue;

            if (!TryRenderWithAlpha(eq, blankBalls, out string rendered))
                continue;

            var parts = rendered.Split('=');
            if (parts.Length < 2) continue;

            for (int i = 0; i + 1 < parts.Length; i++)
            {
                string a = parts[i].Trim();
                string b = parts[i + 1].Trim();
                if (a.Length == 0 || b.Length == 0) { anyConflict = true; break; }

                bool pairHasAlpha =
                    a.IndexOf(AlphaSymbol) >= 0 || b.IndexOf(AlphaSymbol) >= 0;
                if (!pairHasAlpha) continue;

                string eqStr = a + "=" + b;
                var cls = MathEquationSolver.ClassifyAndSolve(eqStr, EmptyVars, out string solStr);
#if UNITY_EDITOR
                if (cls == MathEquationSolver.SolveClassification.Identity)
                    Debug.Log($"[BlankIdentity] equation={eqStr}; selected default=0 unless another equation supplies a finite value.");
#endif

                if (cls == MathEquationSolver.SolveClassification.NoSolution)
                {
                    anyConflict = true;
                    break;
                }

                worst = hasClassification ? MergeWorst(worst, cls) : cls;
                hasClassification = true;

                if (double.TryParse(solStr, NumberStyles.Float,
                        CultureInfo.InvariantCulture,
                        out double alpha))
                {
                    alphaSolutions.Add(alpha);
                }
            }
            if (anyConflict) break;
        }

        if (anyConflict)
        {
            if (alphaSolutions.Count > 0) result.ambiguous.UnionWith(blankBalls);
            return result;
        }

        // ---- 4. Agreement check (only for unique-solution cases) ----
        if (worst == MathEquationSolver.SolveClassification.UniqueSolution &&
            alphaSolutions.Count > 1)
        {
            double first = alphaSolutions[0];
            foreach (double a in alphaSolutions)
            {
                if (!ValuesAgree(first, a))
                {
                    result.ambiguous.UnionWith(blankBalls);
                    return result;
                }
            }
        }

        if (alphaSolutions.Count > 0 ||
            worst == MathEquationSolver.SolveClassification.Identity)
        {
            // An identity has no isolated root for the root finder to return.
            // Zero is the default representative of its unrestricted solution set.
            double fillValue = alphaSolutions.Count > 0 ? alphaSolutions[0] : 0d;
            foreach (var b in blankBalls)
                result.filled[b] = fillValue;
            result.anyBlankSolved = true;
        }

        result.classification = worst;
#if UNITY_EDITOR
        if (worst == MathEquationSolver.SolveClassification.Identity)
        {
            double selectedValue = double.NaN;
            foreach (double value in result.filled.Values)
            {
                selectedValue = value;
                break;
            }
            Debug.Log($"[BlankIdentityResult] blanks={blankBalls.Count}, filled={result.filled.Count}, " +
                $"value={selectedValue}, finiteRoots={alphaSolutions.Count}");
        }
#endif
        return result;
    }

    // -----------------------------------------------------------------

    /// <summary>True if the slot expression tree contains any UnknownNode.</summary>
    private static bool SlotContainsBlank(MathEquationBuilder.ExprNode node)
    {
        if (node == null) return false;
        if (node is MathEquationBuilder.UnknownNode) return true;

        if (node is MathEquationBuilder.OpNode op)
            return SlotContainsBlank(op.left)
                || SlotContainsBlank(op.right)
                || SlotContainsBlank(op.fixedExponent);

        if (node is MathEquationBuilder.FuncNode fn)
            return SlotContainsBlank(fn.arg);

        if (node is MathEquationBuilder.UnaryNode un)
            return SlotContainsBlank(un.operand);

        return false;
    }

    private static bool EquationTouchesAnyBlank(
        MathEquationBuilder.ConnectedEquation eq, HashSet<BallNumber> blanks)
    {
        if (eq?.slotBalls == null) return false;
        foreach (var slot in eq.slotBalls)
        {
            if (slot == null) continue;
            foreach (var b in slot)
                if (b != null && blanks.Contains(b)) return true;
        }
        return false;
    }

        private static bool EquationContainsVariable(MathEquationBuilder.ConnectedEquation eq)
    {
        if (eq?.slots == null) return false;
        foreach (var slot in eq.slots)
            if (slot != null && ContainsUnresolvedVar(slot)) return true;
        return false;
    }

    private static bool ContainsUnresolvedVar(MathEquationBuilder.ExprNode node)
    {
        if (node == null) return false;

        if (node is MathEquationBuilder.VarNode v)
        {
            // A variable is only "unresolved" if none of its source balls
            // carries a resolved value.
            if (v.sourceBalls == null || v.sourceBalls.Count == 0) return true;
            foreach (var b in v.sourceBalls)
                if (b != null && b.HasResolvedVariable) return false;
            return true;
        }

        var op = node as MathEquationBuilder.OpNode;
        if (op != null)
            return ContainsUnresolvedVar(op.left)
                || ContainsUnresolvedVar(op.right)
                || ContainsUnresolvedVar(op.fixedExponent);

        var fn = node as MathEquationBuilder.FuncNode;
        if (fn != null) return ContainsUnresolvedVar(fn.arg);

        var un = node as MathEquationBuilder.UnaryNode;
        if (un != null) return ContainsUnresolvedVar(un.operand);

        return false;
    }

    private static bool TryRenderWithAlpha(
        MathEquationBuilder.ConnectedEquation eq,
        HashSet<BallNumber> blanks,
        out string rendered)
    {
        rendered = string.Empty;
        if (eq.slots == null || eq.slots.Count < 2) return false;

        var sb = new StringBuilder();
        for (int i = 0; i < eq.slots.Count; i++)
        {
            if (i > 0) sb.Append('=');
            string s = RenderForAlpha(eq.slots[i], blanks);
            if (string.IsNullOrEmpty(s)) return false;
            sb.Append(s);
        }
        rendered = sb.ToString();
        return true;
    }

    private static string RenderForAlpha(
        MathEquationBuilder.ExprNode node, HashSet<BallNumber> blanks)
    {
        // Bail if any UnknownNode in the tree doesn't correspond to a real
        // blank ball — otherwise we'd silently solve equations that contain
        // unparsable garbage.
        if (!AllUnknownsAreBlanks(node, blanks)) return string.Empty;
        return RenderNode(node);
    }

    private static bool AllUnknownsAreBlanks(
        MathEquationBuilder.ExprNode node, HashSet<BallNumber> blanks)
    {
        if (node == null) return true;

        if (node is MathEquationBuilder.UnknownNode)
        {
            if (node.sourceBalls.Count == 0) return false;
            foreach (var b in node.sourceBalls)
                if (b != null && !blanks.Contains(b)) return false;
            return true;
        }

        if (node is MathEquationBuilder.OpNode op)
            return AllUnknownsAreBlanks(op.left, blanks)
                && AllUnknownsAreBlanks(op.right, blanks)
                && AllUnknownsAreBlanks(op.fixedExponent, blanks);

        if (node is MathEquationBuilder.FuncNode fn)
            return AllUnknownsAreBlanks(fn.arg, blanks);

        if (node is MathEquationBuilder.UnaryNode un)
            return AllUnknownsAreBlanks(un.operand, blanks);

        return true;
    }

    private static string RenderNode(MathEquationBuilder.ExprNode node)
    {
        switch (node)
        {
            case MathEquationBuilder.NumberNode n:
                return n.display.Contains("/") ? "(" + n.display + ")" : n.display;
            case MathEquationBuilder.VarNode v:
                // If the variable's ball has been resolved by VariableSolver,
                // emit its numeric value so the blank solver can solve
                // equations that mix resolved variables and blanks.
                if (v.sourceBalls != null)
                {
                    foreach (var b in v.sourceBalls)
                    {
                        if (b == null || !b.HasResolvedVariable) continue;
                        return "(" + b.ResolvedVariableValue.ToString(
                            "G", CultureInfo.InvariantCulture) + ")";
                    }
                }
                return v.name.ToString();
            case MathEquationBuilder.UnknownNode _:
                return AlphaSymbol.ToString();
            case MathEquationBuilder.OpNode o:
                return RenderOp(o);
            case MathEquationBuilder.FuncNode f:
                return RenderFunc(f);
            case MathEquationBuilder.UnaryNode u:
                return "(" + u.op + RenderNode(u.operand) + ")";
            default:
                return string.Empty;
        }
    }

    private static string RenderOp(MathEquationBuilder.OpNode o)
{
    if (o.hasFixedExponent)
        return "(" + RenderNode(o.left) + "^" + RenderNode(o.fixedExponent) + ")";
    string left = RenderNode(o.left);
    string right = RenderNode(o.right);
    // Always emit an explicit operator. Implicit multiplication
    // (adjacency) does not survive the round-trip through
    // MathEquationSolver's parser when both operands render as
    // multi-character tokens: two α sentinels become "αα", which
    // the parser reads as a single 2-letter identifier and rejects.
    string sep = o.op.ToString();
    return "(" + left + sep + right + ")";
}

    private static string RenderFunc(MathEquationBuilder.FuncNode f)
    {
        string arg = f.arg != null ? RenderNode(f.arg) : "";
        switch (f.name)
        {
            case "%": return "(" + arg + "%)";
            case "!": return "(" + arg + "!)";
            case "1/x": return "(1/(" + arg + "))";
            default: return f.name + "(" + arg + ")";
        }
    }

    private static bool ValuesAgree(double a, double b)
    {
        double t = 1e-9 * System.Math.Max(1.0, System.Math.Max(System.Math.Abs(a), System.Math.Abs(b)));
        return System.Math.Abs(a - b) <= t;
    }

        private static MathEquationSolver.SolveClassification MergeWorst(
        MathEquationSolver.SolveClassification a,
        MathEquationSolver.SolveClassification b)
    {
        int Rank(MathEquationSolver.SolveClassification c) => c switch
        {
            MathEquationSolver.SolveClassification.MultipleSolutions => 3,
            MathEquationSolver.SolveClassification.UniqueSolution    => 2,
            MathEquationSolver.SolveClassification.Identity          => 1,
            _                                                          => 0,
        };
        return Rank(a) >= Rank(b) ? a : b;
    }


}