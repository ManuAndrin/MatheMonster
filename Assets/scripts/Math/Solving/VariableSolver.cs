using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Per-board variable reconciler. Runs after per-cluster proposals have
/// populated VariableCandidates on every variable ball. Groups variables by
/// letter, intersects the candidate sets, and either resolves every member
/// of the group (green by classification) or marks them red.
/// Variables with no touching equations stay idle.
/// </summary>
public static class VariableSolver
{
    public static HashSet<BallNumber> Solve(
        GridBoard board,
        IReadOnlyCollection<BallNumber> allBalls)
    {
        var changed = new HashSet<BallNumber>();
        if (board == null || allBalls == null) return changed;

        var groups = new Dictionary<char, List<BallNumber>>();
        foreach (var b in allBalls)
        {
            if (b == null) continue;
            if (!b.IsPureVariableBall(out char letter)) continue;
            if (b.IsLocked) continue;
            if (!groups.TryGetValue(letter, out var list))
                groups[letter] = list = new List<BallNumber>();
            list.Add(b);
        }

        foreach (var kv in groups)
        {
            var balls = kv.Value;
            if (balls.Count == 0) continue;

            bool anyBlocked = false;
            bool anyCandidates = false;
            bool anyIdentity = false;
            List<double> intersection = null;

            foreach (var b in balls)
            {
                if (b.IsVariableBlocked) anyBlocked = true;
                if (b.VariableClass == MathEquationSolver.SolveClassification.Identity)
                    anyIdentity = true;

                var cands = b.VariableCandidates;
                if (cands == null || cands.Count == 0) continue;
                anyCandidates = true;

                if (intersection == null)
                {
                    intersection = new List<double>(cands);
                }
                else
                {
                    intersection.RemoveAll(v =>
                    {
                        foreach (double c in cands)
                            if (ValuesClose(v, c)) return false;
                        return true;
                    });
                }
            }

            if (!anyCandidates && !anyBlocked && !anyIdentity)
            {
                // Step 1: a variable no equation proposes a value for has
                // no business holding one. Clear resolution + ambiguity so
                // it falls back to its natural orange.
                foreach (var b in balls)
                {
                    b.ClearVariableCandidates();
                    b.ClearVariableClassification();
                    if (b.HasResolvedVariable) b.ClearResolvedVariable();
                    b.SetAmbiguousOperand(false);
                    changed.Add(b);
                }
                continue;
            }

            // An identity equation contributes no finite candidate because every
            // real value satisfies it. Treat identity-only groups as resolved,
            // using a neutral stored value; the dark-green tint tells the UI that
            // the value is unrestricted. If another equation supplies a candidate,
            // that candidate still wins.
            bool hasFiniteIntersection = intersection != null && intersection.Count > 0;
            bool identityOnly = !anyCandidates && anyIdentity;
#if UNITY_EDITOR
            if (anyIdentity)
                Debug.Log($"[VariableIdentityResolve] letter={kv.Key}, candidates={anyCandidates}, " +
                    $"blocked={anyBlocked}, finiteIntersection={hasFiniteIntersection}, identityOnly={identityOnly}");
#endif
            bool resolved = !anyBlocked && (hasFiniteIntersection || identityOnly);

            if (resolved)
            {
                if (hasFiniteIntersection && intersection.Count > 1)
                {
                    Debug.LogWarning(
                        $"[VariableSolver] letter='{kv.Key}' has {intersection.Count} " +
                        $"agreeing-but-distinct candidates: " +
                        string.Join(", ", intersection));
                }
                double chosen = hasFiniteIntersection ? intersection[0] : 0d;

                // Local tint: each x's tint reflects its OWN equation's
                // classification, not the group's worst case. Two x's that
                // share the same resolved value can render as bright green
                // and light green simultaneously — same storage, different
                // "how determined is it here?" story.
                foreach (var b in balls)
                {
                    var tint = b.VariableClass switch
                    {
                        MathEquationSolver.SolveClassification.MultipleSolutions => BallAppearance.SolveTint.LightGreen,
                        MathEquationSolver.SolveClassification.Identity          => BallAppearance.SolveTint.DarkGreen,
                        _                                                        => BallAppearance.SolveTint.BrightGreen,
                    };
                    b.SetResolvedVariable(chosen, tint);
                    b.SetAmbiguousOperand(false);
                    changed.Add(b);
                }
            }
            else
            {
                foreach (var b in balls)
                {
                    b.ClearResolvedVariable();
                    b.SetAmbiguousOperand(true);
                    changed.Add(b);
                }
            }

            foreach (var b in balls)
            {
                b.ClearVariableCandidates();
                b.ClearVariableClassification();
            }
        }

        return changed;
    }

    private static bool ValuesClose(double a, double b)
        => System.Math.Abs(a - b) <= 1e-9 *
           System.Math.Max(1.0, System.Math.Max(System.Math.Abs(a), System.Math.Abs(b)));
}