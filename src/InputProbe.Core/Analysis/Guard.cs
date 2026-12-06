namespace InputProbe.Core.Analysis;

/// <summary>
/// Input checks shared by the public analyzers. A wrong parameter (a clock frequency of zero, a negative threshold)
/// is a caller error and throws; data that is merely out of order is put in time order, so no result is built
/// from negative intervals and no NaN or infinity reaches a reported number.
/// </summary>
internal static class Guard
{
    public static void Frequency(long tickFrequency)
    {
        if (tickFrequency <= 0)
            throw new ArgumentOutOfRangeException(nameof(tickFrequency), tickFrequency, "The tick frequency must be positive.");
    }

    public static void NonNegative(double value, string name)
    {
        if (!double.IsFinite(value) || value < 0)
            throw new ArgumentOutOfRangeException(name, value, "The value must be a finite number of zero or more.");
    }

    /// <summary>The same list when it is already in time order (the usual case), otherwise a sorted copy. Stable.</summary>
    public static IReadOnlyList<T> InTimeOrder<T>(IReadOnlyList<T> items, Func<T, long> ticks)
    {
        ArgumentNullException.ThrowIfNull(items);
        for (int i = 1; i < items.Count; i++)
            if (ticks(items[i]) < ticks(items[i - 1]))
                return items.OrderBy(ticks).ToList();
        return items;
    }
}
