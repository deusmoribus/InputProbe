namespace InputProbe.Core.Analysis;

public static class Stats
{
    /// <summary>Linear-interpolated percentile of an already sorted array (p in 0..100).</summary>
    public static double Percentile(IReadOnlyList<double> sorted, double p)
    {
        if (sorted.Count == 0) return double.NaN;
        if (sorted.Count == 1) return sorted[0];
        double pos = Math.Clamp(p, 0, 100) / 100.0 * (sorted.Count - 1);
        int lo = (int)Math.Floor(pos);
        int hi = Math.Min(lo + 1, sorted.Count - 1);
        return sorted[lo] + (sorted[hi] - sorted[lo]) * (pos - lo);
    }

    public static double Median(IEnumerable<double> values)
    {
        var s = values.OrderBy(v => v).ToList();
        return Percentile(s, 50);
    }

    public static double Mean(IReadOnlyList<double> v) => v.Count == 0 ? double.NaN : v.Average();

    public static double StdDev(IReadOnlyList<double> v)
    {
        if (v.Count < 2) return 0;
        double m = v.Average();
        return Math.Sqrt(v.Sum(x => (x - m) * (x - m)) / (v.Count - 1));
    }

    /// <summary>Least-squares slope and intercept of y over x.</summary>
    public static (double Slope, double Intercept) LinearFit(IReadOnlyList<double> x, IReadOnlyList<double> y)
    {
        int n = Math.Min(x.Count, y.Count);
        if (n < 2) return (0, n == 1 ? y[0] : 0);
        double mx = 0, my = 0;
        for (int i = 0; i < n; i++) { mx += x[i]; my += y[i]; }
        mx /= n; my /= n;
        double sxy = 0, sxx = 0;
        for (int i = 0; i < n; i++) { sxy += (x[i] - mx) * (y[i] - my); sxx += (x[i] - mx) * (x[i] - mx); }
        double slope = sxx == 0 ? 0 : sxy / sxx;
        return (slope, my - slope * mx);
    }

    public static readonly int[] StandardRates = { 125, 250, 500, 1000, 2000, 4000, 8000 };

    /// <summary>Nearest standard report rate to a measured period, or null if none is within <paramref name="tolerance"/>.</summary>
    /// <remarks>Device clocks are accurate to well under 1 %, so 5 % separates e.g. a 133 Hz Bluetooth link from 125 Hz.</remarks>
    public static int? SnapRate(double periodUs, double tolerance = 0.05)
    {
        if (!(periodUs > 0)) return null;
        double hz = 1e6 / periodUs;
        int best = StandardRates.OrderBy(r => Math.Abs(Math.Log(hz / r))).First();
        return Math.Abs(Math.Log(hz / best)) < Math.Log(1 + tolerance) ? best : null;
    }
}

public enum NoteLevel { Info, Good, Warning, Problem }

/// <summary>A finding with a localization key, its arguments, and the score points it cost (0 if none).</summary>
public sealed record Note(NoteLevel Level, string Key, object[] Args, double Points = 0)
{
    public static Note Of(NoteLevel level, string key, params object[] args) => new(level, key, args);
    public static Note Cost(double points, string key, params object[] args) => new(NoteLevel.Problem, key, args, points);
}
