using System.Collections.Generic;

internal sealed class BallVariableState
{
    private readonly List<double> candidates = new List<double>();
    private bool hasClassification;

    internal bool HasResolvedVariable { get; private set; }
    internal double ResolvedVariableValue { get; private set; }
    internal BallAppearance.SolveTint Tint { get; private set; } = BallAppearance.SolveTint.None;
    internal MathEquationSolver.SolveClassification Classification { get; private set; }
        = MathEquationSolver.SolveClassification.UniqueSolution;
    internal IReadOnlyList<double> Candidates => candidates;
    internal bool IsBlocked { get; private set; }

    internal void AddCandidate(double value)
    {
        foreach (double existing in candidates)
            if (ValuesClose(existing, value)) return;
        candidates.Add(value);
    }

    internal void ClearCandidates()
    {
        candidates.Clear();
        IsBlocked = false;
    }

    internal void SetBlocked(bool blocked) => IsBlocked = blocked;

    internal void NoteClassification(MathEquationSolver.SolveClassification classification)
    {
        if (classification == MathEquationSolver.SolveClassification.NoSolution) return;

        if (!hasClassification || Rank(classification) > Rank(Classification))
            Classification = classification;

        hasClassification = true;
    }

    internal void ClearClassification()
    {
        Classification = MathEquationSolver.SolveClassification.UniqueSolution;
        hasClassification = false;
    }

    internal bool SetResolved(double value, BallAppearance.SolveTint tint)
    {
        bool changed = !HasResolvedVariable
                    || !ValuesClose(ResolvedVariableValue, value)
                    || Tint != tint;
        HasResolvedVariable = true;
        ResolvedVariableValue = value;
        Tint = tint;
        return changed;
    }

    internal bool ClearResolved()
    {
        bool changed = HasResolvedVariable || Tint != BallAppearance.SolveTint.None;
        HasResolvedVariable = false;
        ResolvedVariableValue = 0;
        Tint = BallAppearance.SolveTint.None;
        return changed;
    }

    private static int Rank(MathEquationSolver.SolveClassification classification) =>
        classification switch
        {
            // A finite solution takes precedence over an identity equation
            // touching the same variable. Identity is only the final class
            // when no equation supplies a finite root.
            // Finite constraints outrank an identity when both touch this ball.
            MathEquationSolver.SolveClassification.MultipleSolutions => 3,
            MathEquationSolver.SolveClassification.UniqueSolution => 2,
            MathEquationSolver.SolveClassification.Identity => 1,
            _ => 0,
        };

    private static bool ValuesClose(double left, double right) =>
        System.Math.Abs(left - right) <= 1e-9 *
        System.Math.Max(1.0, System.Math.Max(System.Math.Abs(left), System.Math.Abs(right)));
}
