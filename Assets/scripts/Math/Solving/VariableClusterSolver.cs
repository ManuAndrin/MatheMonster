using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

/// <summary>
/// Per-cluster variable proposal pass. For every pure-variable ball in the
/// cluster, find every equation that touches it and solve that equation for
/// that variable. Candidate roots are stashed on the ball; the board-wide
/// reconciler (VariableSolver) picks the winner.
/// </summary>
public static class VariableClusterSolver
{
        public static void ProposeForCluster(
        GridBoard board,
        List<BallNumber> cluster,
        List<MathEquationBuilder.ConnectedEquation> equations)
    {
        if (cluster == null || cluster.Count == 0) return;
        if (equations == null || equations.Count == 0) return;

        var variableBalls = new List<(BallNumber ball, char letter)>();
        foreach (var b in cluster)
        {
            if (b == null) continue;
            if (b.IsLocked) continue;
            if (b.IsBeingEdited) continue;
            if (!b.IsPureVariableBall(out char letter)) continue;
            variableBalls.Add((b, letter));
        }
        if (variableBalls.Count == 0) return;

        // Snapshot every variable on this cluster that is already resolved,
        // so a 2-letter equation can solve for one letter using the other's
        // committed value. This is the substitution step.
        var resolvedVars = new Dictionary<char, double>();
        foreach (var b in cluster)
        {
            if (b == null) continue;
            if (!b.IsPureVariableBall(out char vLetter)) continue;
            if (!b.HasResolvedVariable) continue;
            resolvedVars[vLetter] = b.ResolvedVariableValue;
        }

        foreach (var (ball, letter) in variableBalls)
        {
            foreach (var eq in equations)
            {
                if (eq == null || eq.balls == null) continue;
                if (!eq.balls.Contains(ball)) continue;
                if (eq.slots == null || eq.slots.Count < 2) continue;

                bool blanksPresent = false;
                foreach (var slot in eq.slots)
                    if (SlotContainsUnknownNode(slot)) { blanksPresent = true; break; }
                if (blanksPresent) continue;

                for (int i = 0; i + 1 < eq.slots.Count; i++)
                {
                    var lhsNode = eq.slots[i];
                    var rhsNode = eq.slots[i + 1];

                    // Don't substitute the target letter — that's what
                    // we're solving for. Everything else in resolvedVars
                    // gets baked in.
                    var otherVars = new Dictionary<char, double>();
                    foreach (var kv in resolvedVars)
                        if (kv.Key != letter) otherVars[kv.Key] = kv.Value;

                    var F = MathEquationBuilder.CompileForRootFinding(
                        lhsNode, rhsNode, letter, otherVars);

                    if (IsIdentity(F))
                    {
#if UNITY_EDITOR
                        Debug.Log($"[VariableIdentity] letter={letter}, equation=" +
                            $"{MathEquationBuilder.Render(lhsNode)}={MathEquationBuilder.Render(rhsNode)}; " +
                            "sampled x values all evaluate to zero.");
#endif
                        ball.NoteVariableClassification(
                            MathEquationSolver.SolveClassification.Identity);
                        continue;
                    }

                    // Distinguish "genuinely unsolvable" from "deferred
                    // because another variable in this equation is still
                    // unknown." If F never returns a value on any probe,
                    // the equation needs more info — don't block.
                    bool anyProbe = false;
                    foreach (double p in new double[] { 0, 1, -1, 2.5, -2.5 })
                    {
                        if (F(p).ok) { anyProbe = true; break; }
                    }
                    if (!anyProbe) continue;

                    var roots = MathEquationSolver.FindAllRealRoots(F);
                    if (roots.Count == 0)
                    {
                        ball.SetVariableBlocked(true);
                        continue;
                    }

                    for (int r = 0; r < roots.Count; r++)
                        ball.AddVariableCandidate(roots[r]);

                    ball.NoteVariableClassification(roots.Count == 1
                        ? MathEquationSolver.SolveClassification.UniqueSolution
                        : MathEquationSolver.SolveClassification.MultipleSolutions);
                }
            }
        }
    }



    private static bool SlotContainsUnknownNode(MathEquationBuilder.ExprNode node)
    {
        if (node == null) return false;
        if (node is MathEquationBuilder.UnknownNode) return true;
        if (node is MathEquationBuilder.OpNode op)
            return SlotContainsUnknownNode(op.left)
                || SlotContainsUnknownNode(op.right)
                || SlotContainsUnknownNode(op.fixedExponent);
        if (node is MathEquationBuilder.FuncNode fn)
            return SlotContainsUnknownNode(fn.arg);
        if (node is MathEquationBuilder.UnaryNode un)
            return SlotContainsUnknownNode(un.operand);
        return false;
    }

 

    private static bool IsIdentity(Func<double, (bool ok, double val)> F)
    {
        double[] probes = { 0, 1, -1, 2.5, -2.5, 7, -7, 13, -13 };
        foreach (double x in probes)
        {
            var at = F(x);
            if (!at.ok) return false;
            if (System.Math.Abs(at.val) > 1e-9) return false;
        }
        return true;
    }
}