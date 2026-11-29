using Epsilon.Core;

namespace Epsilon.Solving;

// Intersections and unions of the solutions of inequalities in one unknown.
internal sealed partial class Solver
{
    internal IntervalSet Intersect(IntervalSet first, IntervalSet second)
    {
        var unordered = new List<Condition>();
        List<Interval> intervals = Grouped(Intersected(first.Intervals, second.Intervals, unordered)!);

        // What wasn't found of one set can be in both only where the other has solutions.
        var unsolved = new List<Condition>();
        if (!second.IsEmpty)
            unsolved.AddRange(first.Unsolved);
        if (!first.IsEmpty)
            unsolved.AddRange(second.Unsolved);
        unsolved.AddRange(unordered);
        return IntervalSet.Of(variable, intervals, [.. unsolved.Distinct()]);
    }

    internal IntervalSet Union(IntervalSet first, IntervalSet second)
    {
        List<Interval> intervals = Grouped([.. first.Intervals, .. second.Intervals]);
        if (intervals.Find(interval => interval is { Lower: null, Upper: null, Conditions.Count: 0 }) is { } everything)
            return IntervalSet.Of(variable, [everything], []);
        return IntervalSet.Of(variable, intervals, [.. first.Unsolved.Concat(second.Unsolved).Distinct()]);
    }

    // The values in both, under the conditions of both; null where two ends can't be ordered, or
    // with unordered, the bounds of those two intervals added to it in place of their overlap.
    private List<Interval>? Intersected(IReadOnlyList<Interval> first, IReadOnlyList<Interval> second, List<Condition>? unordered = null)
    {
        var intervals = new List<Interval>();
        foreach (Interval a in first)
        {
            foreach (Interval b in second)
            {
                if (Joint(a, b) is not { } conditions)
                    continue;
                if (!Overlap(a, b, conditions, out Interval? overlap))
                {
                    if (unordered is null)
                        return null;
                    unordered.AddRange([.. Bounds(a), .. Bounds(b)]);
                }
                else if (overlap is not null)
                {
                    intervals.Add(overlap);
                }
            }
        }

        return intervals;
    }

    // Whether the ends of a and b can be ordered, and then the values in both; null where there are none.
    private bool Overlap(Interval a, Interval b, List<Condition> conditions, out Interval? overlap)
    {
        overlap = null;
        if (CompareLower(a, b) is not int lower || CompareUpper(a, b) is not int upper)
            return false;

        Interval low = lower >= 0 ? a : b, high = upper <= 0 ? a : b;
        int? width = low.Lower is null || high.Upper is null ? 1 : Order(high.Upper, low.Lower);
        if (width is null)
            return false;
        if (width > 0)
            overlap = new Interval(low.Lower, low.IncludesLower, high.Upper, high.IncludesUpper, conditions);
        else if (width == 0 && low.IncludesLower && high.IncludesUpper)
            overlap = Interval.Point(low.Lower!, conditions);
        return true;
    }

    // The conditions of both intervals, null where they can't hold together.
    private List<Condition>? Joint(Interval a, Interval b)
    {
        if (b.Conditions.Count == 0)
            return [.. a.Conditions];
        if (a.Conditions.Count == 0)
            return [.. b.Conditions];
        if (Needed([.. a.Conditions, .. b.Conditions]) is not { } needs)
            return null;
        List<Condition> merged = Merged(needs);
        return Contradictory(merged) ? null : merged;
    }

    // Whether no value meets them all, as a > 1 and a < 0; false where that isn't known. Two
    // bounds on one expression split the line at most at the two numbers: one value from each
    // stretch and each number shows whether any meets both.
    private static bool Contradictory(List<Condition> conditions)
    {
        for (int i = 0; i < conditions.Count; i++)
        {
            for (int j = i + 1; j < conditions.Count; j++)
            {
                Condition a = conditions[i], b = conditions[j];
                if (!a.Left.Equals(b.Left) || a.Right.GetVariables().Count > 0 || b.Right.GetVariables().Count > 0)
                    continue;
                double p = a.Right.Evaluate(), q = b.Right.Evaluate(), low = Math.Min(p, q), high = Math.Max(p, q);
                double[] values = [low - 1, low, (low + high) / 2, high, high + 1];
                if (!values.Any(value => Holds(value.CompareTo(p), a.Comparison) && Holds(value.CompareTo(q), b.Comparison)))
                    return true;
            }
        }

        return false;
    }

    // The inequalities on the unknown that the ends of an interval state: x > 1 and x <= 2 for (1, 2].
    private List<Condition> Bounds(Interval interval)
    {
        var x = new Variable(variable);
        var bounds = new List<Condition>();
        if (interval.Lower is { } lower)
            bounds.Add(new Condition(x, interval.IncludesLower ? Comparison.GreaterOrEqual : Comparison.Greater, lower));
        if (interval.Upper is { } upper)
            bounds.Add(new Condition(x, interval.IncludesUpper ? Comparison.LessOrEqual : Comparison.Less, upper));
        return bounds;
    }

    // The intervals with the same conditions together, in the order those first come, each group
    // in ascending order and those in it that overlap or touch as one; a group whose ends can't all
    // be ordered stays as it is.
    private List<Interval> Grouped(List<Interval> intervals)
    {
        var groups = new List<List<Interval>>();
        foreach (Interval interval in intervals)
        {
            if (groups.Find(group => group[0].Conditions.Count == interval.Conditions.Count && group[0].Conditions.All(interval.Conditions.Contains)) is { } group)
                group.Add(interval);
            else
                groups.Add([interval]);
        }

        return [.. groups.SelectMany(group => Joined(group) ?? group)];
    }

    // The intervals in ascending order, those that overlap or touch as one: [0, 1) and [1, 2] as
    // [0, 2], (0, 1) and {1} as (0, 1]; null where two ends can't be ordered.
    private List<Interval>? Joined(List<Interval> intervals)
    {
        var sorted = new List<Interval>();
        foreach (Interval interval in intervals)
        {
            int at = sorted.Count;
            for (; at > 0; at--)
            {
                if (CompareLower(interval, sorted[at - 1]) is not int order)
                    return null;
                if (order >= 0)
                    break;
            }

            sorted.Insert(at, interval);
        }

        var joined = new List<Interval>();
        foreach (Interval next in sorted)
        {
            if (joined.Count == 0)
            {
                joined.Add(next);
                continue;
            }

            Interval last = joined[^1];
            int? gap = last.Upper is null || next.Lower is null ? -1 : Order(next.Lower, last.Upper);
            if (gap is null)
                return null;
            if (gap > 0 || gap == 0 && !next.IncludesLower && !last.IncludesUpper)
            {
                joined.Add(next);
                continue;
            }

            if (CompareUpper(last, next) is not int upper)
                return null;
            if (upper < 0)
                joined[^1] = new Interval(last.Lower, last.IncludesLower, next.Upper, next.IncludesUpper, last.Conditions);
        }

        return joined;
    }

    // Which lower end is higher, an open one above a closed one at the same value; null where it isn't known.
    private int? CompareLower(Interval a, Interval b) =>
        (a.Lower, b.Lower) switch
        {
            (null, null) => 0,
            (null, _) => -1,
            (_, null) => 1,
            var (x, y) => Order(x, y) is int order ? order != 0 ? order : b.IncludesLower.CompareTo(a.IncludesLower) : (int?)null,
        };

    // Which upper end is higher, a closed one above an open one at the same value; null where it isn't known.
    private int? CompareUpper(Interval a, Interval b) =>
        (a.Upper, b.Upper) switch
        {
            (null, null) => 0,
            (null, _) => 1,
            (_, null) => -1,
            var (x, y) => Order(x, y) is int order ? order != 0 ? order : a.IncludesUpper.CompareTo(b.IncludesUpper) : (int?)null,
        };
}
