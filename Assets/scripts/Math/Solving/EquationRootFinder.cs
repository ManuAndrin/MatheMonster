using System;
using System.Collections.Generic;

internal static class EquationRootFinder
{
    /// <summary>Runs the existing Newton+Bisection search on a pre-built F.</summary>
internal static bool TryFindRoot(
        Func<double, (bool ok, double val)> F, out double root)
    {
        double[] seeds =
        {
            0, 1, -1, 2, -2, 3, -3, 4, -4, 5, -5,
            0.5, -0.5, 10, -10, 100, -100
        };

        foreach (double seed in seeds)
        {
            if (TryNewton(F, seed, out double candidate) && VerifyRoot(F, candidate))
            {
                root = candidate;
                return true;
            }
        }

        foreach (double seed in seeds)
        {
            if (TryBisect(F, seed - 10, seed + 10, out double candidate) && VerifyRoot(F, candidate))
            {
                root = candidate;
                return true;
            }
        }

        root = 0;
        return false;
    }

    /// <summary>
    /// Counts disjoint intervals where F changes sign. Each such interval
    /// brackets at least one real root. Returns 0 if F is non-zero and
    /// never changes sign over the sampled range.
    /// </summary>
internal static int CountSignChangeBrackets(Func<double, (bool ok, double val)> F)
    {
        const double lo = -200;
        const double hi = 200;
        const int samples = 2001;   // 0.2 step resolution
        const double zeroTolerance = 1e-9;

        int brackets = 0;
        bool havePrev = false;
        double prev = 0;
        bool prevWasZero = false;

        for (int i = 0; i < samples; i++)
        {
            double x = lo + (hi - lo) * i / (samples - 1);
            var at = F(x);
            if (!at.ok) { havePrev = false; prevWasZero = false; continue; }

            double y = at.val;

            if (System.Math.Abs(y) < zeroTolerance)
            {
                // Point exactly on the curve — count as "touching zero".
                if (!prevWasZero) brackets++;
                prevWasZero = true;
                havePrev = false;   // require a fresh non-zero neighbor after
                continue;
            }

            if (havePrev && (prev > 0) != (y > 0))
                brackets++;

            prev = y;
            havePrev = true;
            prevWasZero = false;
        }

        return brackets;
    }
internal static bool IsIdentityZero(Func<double, (bool ok, double val)> F)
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
    /// <summary>
/// Finds all distinct real roots of F over [-50, 50] at 0.1 step, using
/// sign-change detection + bisection and exact-zero probes for double roots.
/// Deterministic for a given F.
/// </summary>
internal static List<double> FindAllRealRoots(
    Func<double, (bool ok, double val)> F,
    int maxRoots = 16)
{
    var roots = new List<double>();
    const double lo = -50.0;
    const double hi = 50.0;
    const double step = 0.1;
    const double zeroTol = 1e-9;
    const double dedupeTol = 1e-6;

    double prevX = lo;
    var prev = F(prevX);
    bool prevOk = prev.ok;
    double prevVal = prev.val;

    if (prevOk && System.Math.Abs(prevVal) < zeroTol)
        AddRoot(roots, prevX, dedupeTol, maxRoots);

    for (double x = lo + step; x <= hi + 1e-12; x += step)
    {
        var at = F(x);
        bool ok = at.ok;
        double val = at.val;

        if (ok && System.Math.Abs(val) < zeroTol)
        {
            AddRoot(roots, x, dedupeTol, maxRoots);
        }
        else if (prevOk && ok && (prevVal > 0) != (val > 0))
        {
            if (TryBisect(F, prevX, x, out double root) && VerifyRoot(F, root))
                AddRoot(roots, root, dedupeTol, maxRoots);
        }

        prevX = x; prevOk = ok; prevVal = val;
        if (roots.Count >= maxRoots) break;
    }

    // Prefer positive roots first, then by ascending magnitude, so
    // "x * x = 4" defaults to 2 (not -2). Deterministic order matters
    // because VariableSolver picks intersection[0].
    roots.Sort((a, b) =>
    {
        bool ap = a > 0, bp = b > 0;
        if (ap != bp) return ap ? -1 : 1;
        return System.Math.Abs(a).CompareTo(System.Math.Abs(b));
    });
    return roots;
}

private static void AddRoot(List<double> roots, double candidate, double tol, int maxRoots)
{
    // Snap near-integer roots so variable displays and downstream comparisons
    // see clean values (1 instead of 0.999999999998).
    double rounded = System.Math.Round(candidate, 12);
    if (System.Math.Abs(rounded - System.Math.Round(rounded)) < 1e-9)
        candidate = System.Math.Round(rounded);

    foreach (double r in roots)
        if (System.Math.Abs(r - candidate) <= tol) return;
    if (roots.Count < maxRoots) roots.Add(candidate);
}

    private static bool TryNewton(
        Func<double, (bool ok, double val)> f, double x0, out double root)
    {
        double x = x0;
        for (int i = 0; i < 60; i++)
        {
            var at = f(x);
            if (!at.ok) { root = 0; return false; }

            if (System.Math.Abs(at.val) < 1e-12)
            {
                root = x;
                return true;
            }

            double h = System.Math.Max(1e-8, System.Math.Abs(x) * 1e-8);
            var atPlus = f(x + h);
            var atMinus = f(x - h);
            if (!atPlus.ok || !atMinus.ok) { root = 0; return false; }

            double derivative = (atPlus.val - atMinus.val) / (2d * h);
            if (System.Math.Abs(derivative) < 1e-14) { root = 0; return false; }

            double next = x - at.val / derivative;
            if (!double.IsFinite(next)) { root = 0; return false; }

            if (System.Math.Abs(next - x) < 1e-11)
            {
                root = next;
                return true;
            }

            x = next;
            if (System.Math.Abs(x) > 1e12) { root = 0; return false; }
        }

        root = 0;
        return false;
    }

    private static bool TryBisect(
        Func<double, (bool ok, double val)> f, double lo, double hi, out double root)
    {
        var flo = f(lo);
        var fhi = f(hi);
        if (!flo.ok || !fhi.ok) { root = 0; return false; }
        if (flo.val * fhi.val > 0) { root = 0; return false; }

        for (int i = 0; i < 100; i++)
        {
            double mid = (lo + hi) * 0.5;
            if (mid == lo || mid == hi)
            {
                root = mid;
                return true;
            }

            var fm = f(mid);
            if (!fm.ok) { root = 0; return false; }

            if (System.Math.Abs(fm.val) < 1e-12)
            {
                root = mid;
                return true;
            }

            if (flo.val * fm.val <= 0)
            {
                hi = mid;
                fhi = fm;
            }
            else
            {
                lo = mid;
                flo = fm;
            }
        }

        root = (lo + hi) * 0.5;
        return true;
    }

    private static bool VerifyRoot(Func<double, (bool ok, double val)> f, double x)
    {
        var at = f(x);
        if (!at.ok) return false;
        double tolerance = 1e-7 * System.Math.Max(1.0, System.Math.Abs(x));
        return System.Math.Abs(at.val) <= tolerance;
    }
}
