using Epsilon.Core;

namespace Epsilon.Solving;

/// <summary>
/// The solutions of an inequality in one unknown as intervals and points with numbers for ends.
/// See <see cref="Inequality.SolveNumerically(string, Assumptions?)"/>.
/// </summary>
public sealed class NumericIntervalSet
{
    internal NumericIntervalSet(string variable, IReadOnlyList<NumericInterval> intervals, IReadOnlyList<Condition> unsolved)
    {
        Variable = variable;
        Intervals = intervals;
        Unsolved = unsolved;
    }

    /// <summary>The unknown.</summary>
    public string Variable { get; }

    /// <summary>The intervals and points, apart from one another, in ascending order.</summary>
    public IReadOnlyList<NumericInterval> Intervals { get; }

    /// <summary>
    /// The inequalities in the unknown whose solutions weren't found: empty if every solution is
    /// listed. The solutions not listed are among theirs.
    /// </summary>
    public IReadOnlyList<Condition> Unsolved { get; }

    /// <summary>Whether every solution is listed, that is, nothing is <see cref="Unsolved"/>.</summary>
    public bool IsComplete => Unsolved.Count == 0;

    /// <summary>Whether the inequality is known to have no solution.</summary>
    public bool IsEmpty => IsComplete && Intervals.Count == 0;

    /// <summary>Whether every real value is a solution: the one interval (-inf, inf).</summary>
    public bool IsEveryValue => IsComplete && Intervals is [{ Lower: double.NegativeInfinity, Upper: double.PositiveInfinity }];

    /// <summary>Whether <paramref name="value"/> is in one of the <see cref="Intervals"/>.</summary>
    /// <param name="value">A value of the unknown.</param>
    public bool Contains(double value)
    {
        // In order and apart, only the last intervals to start at or below the value can hold it.
        int low = 0, high = Intervals.Count - 1;
        while (low <= high)
        {
            int middle = (low + high) / 2;
            if (Intervals[middle].Lower <= value)
                low = middle + 1;
            else
                high = middle - 1;
        }

        for (int i = high; i >= 0 && Intervals[i].Upper >= value; i--)
        {
            if (Intervals[i].Contains(value))
                return true;
        }

        return false;
    }

    /// <summary>
    /// The set as text: <c>(-inf, 1.1673039782614187)</c>, <c>[0, 0.7390851332151607) U (2, inf)</c>,
    /// <c>{-1, 0, 1}</c> for points next to one another, <c>{}</c> for no solution and <c>...</c>
    /// for solutions that weren't found.
    /// </summary>
    public string Print()
    {
        var items = new List<string>();
        for (int i = 0; i < Intervals.Count; i++)
        {
            if (!Intervals[i].IsPoint)
            {
                items.Add(Intervals[i].Print());
                continue;
            }

            var points = new List<string>();
            for (; i < Intervals.Count && Intervals[i].IsPoint; i++)
                points.Add(NumericInterval.Text(Intervals[i].Lower));
            i--;
            items.Add("{" + string.Join(", ", points) + "}");
        }

        if (!IsComplete)
            items.Add("...");
        return items.Count == 0 ? "{}" : string.Join(" U ", items);
    }

    /// <inheritdoc/>
    public override string ToString() => Print();
}

/// <summary>An interval of the real line with numbers for ends, included or not, possibly unbounded, or a single point.</summary>
public sealed class NumericInterval
{
    internal NumericInterval(double lower, bool includesLower, double upper, bool includesUpper)
    {
        Lower = lower;
        Upper = upper;
        IncludesLower = includesLower && double.IsFinite(lower);
        IncludesUpper = includesUpper && double.IsFinite(upper);
    }

    /// <summary>The lower end; <see cref="double.NegativeInfinity"/> where the interval is unbounded below.</summary>
    public double Lower { get; }

    /// <summary>The upper end; <see cref="double.PositiveInfinity"/> where the interval is unbounded above.</summary>
    public double Upper { get; }

    /// <summary>Whether the lower end belongs to the interval: <c>[1, 2)</c>. False where it is unbounded.</summary>
    public bool IncludesLower { get; }

    /// <summary>Whether the upper end belongs to the interval: <c>(1, 2]</c>. False where it is unbounded.</summary>
    public bool IncludesUpper { get; }

    /// <summary>Whether the interval is a single point, <see cref="Lower"/> and <see cref="Upper"/> the same number.</summary>
    public bool IsPoint => Lower == Upper;

    /// <summary>Whether <paramref name="value"/> is in the interval.</summary>
    /// <param name="value">A value of the unknown.</param>
    public bool Contains(double value) =>
        (IncludesLower ? value >= Lower : value > Lower) && (IncludesUpper ? value <= Upper : value < Upper);

    /// <summary>The interval as text: <c>[0, 1.4142135623730951)</c>, <c>(-inf, 2]</c>, <c>{1}</c>.</summary>
    public string Print() =>
        IsPoint ? "{" + Text(Lower) + "}"
        : (IncludesLower ? "[" : "(") + Text(Lower) + ", " + Text(Upper) + (IncludesUpper ? "]" : ")");

    /// <inheritdoc/>
    public override string ToString() => Print();

    internal static string Text(double value) =>
        double.IsNegativeInfinity(value) ? "-inf"
        : double.IsPositiveInfinity(value) ? "inf"
        : value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
