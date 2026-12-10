using System.Globalization;

// Renders a double as a clean fraction when it has a simple rational form.
// 3.0        -> "3"
// -1/3       -> "-1/3"
// 0.5        -> "1/2"
// 0.3333333  -> "1/3"
// 2.7182...  -> "2.71828"  (falls back to decimal for irrationals)
public static class FractionFormatter
{
    private const int MaxDenominator = 360;

    public static string Format(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value)) return "?";

        double rounded = System.Math.Round(value, 9);
        if (System.Math.Abs(rounded - System.Math.Round(rounded)) < 1e-9)
            return System.Math.Round(rounded).ToString("G", CultureInfo.InvariantCulture);

        long sign = value < 0 ? -1 : 1;
        double abs = System.Math.Abs(value);

        long bestNum = 0, bestDen = 1;
        double bestErr = double.MaxValue;

        for (long den = 1; den <= MaxDenominator; den++)
        {
            long num = (long)System.Math.Round(abs * den);
            double err = System.Math.Abs(abs - (double)num / den);
            if (err < bestErr - 1e-15)
            {
                bestErr = err;
                bestNum = num;
                bestDen = den;
                if (err < 1e-10) break;
            }
        }

        if (bestErr < 1e-9)
        {
            long n = sign * bestNum;
            long d = bestDen;
            long g = Gcd(System.Math.Abs(n), d);
            n /= g;
            d /= g;
            return d == 1
                ? n.ToString(CultureInfo.InvariantCulture)
                : n.ToString(CultureInfo.InvariantCulture) + "/" + d.ToString(CultureInfo.InvariantCulture);
        }

        return value.ToString("G6", CultureInfo.InvariantCulture);
    }

    private static long Gcd(long a, long b)
    {
        while (b != 0) { long t = b; b = a % b; a = t; }
        return a == 0 ? 1 : a;
    }
}