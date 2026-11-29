using Epsilon.Core;

namespace Epsilon.Solving;

internal sealed partial class Solver
{
    internal IntervalSet Solve(Expr left, Comparison comparison, Expr right)
    {
        _index = FreeIndex(variable, left, right);
        left = left.Simplify(assumptions, SimplifyMode.Strict);
        right = right.Simplify(assumptions, SimplifyMode.Strict);
        Expr difference = (left - right).Simplify(assumptions, SimplifyMode.Strict);

        List<Interval>? intervals = !difference.DependsOn(variable) ? WithoutUnknown(difference, comparison)
            : comparison == Comparison.NotEqual ? Apart(left, right, difference) ?? Charted(difference, comparison)
            : Bounded(difference, comparison) ?? Charted(difference, comparison);
        if (intervals is not null && SignAssumed().FirstOrDefault() is { } sign)
            intervals = Intersected(intervals, Ray(sign));

        return intervals is null
            ? IntervalSet.Of(variable, [], [new Condition(left, comparison, right)])
            : IntervalSet.Of(variable, intervals, []);
    }

    // Without the unknown, the inequality holds for every value or for none, as the parameters decide.
    private List<Interval> WithoutUnknown(Expr difference, Comparison comparison)
    {
        List<Condition> defined = Domain.Conditions(difference, variable, complex: false, parameters: true);
        return Needed([.. defined, new Condition(difference, comparison, 0)]) is { } needs ? [Interval.Everything(Merged(needs))] : [];
    }

    // Every value but the solutions of left = right.
    private List<Interval>? Apart(Expr left, Expr right, Expr difference)
    {
        if (Domain.Conditions(difference, variable, complex: false).Count > 0)
            return null;

        SolutionSet roots = Solve(left, right);
        if (!roots.IsComplete || roots.IsEveryValue || roots.Solutions.Any(root => root.Index is not null || root.Conditions.Count > 0))
            return null;
        if (Ascending([.. roots.Solutions.Select(root => root.Value)]) is not { } points)
            return null;

        var intervals = new List<Interval>();
        Expr? lower = null;
        foreach (Expr point in points)
        {
            intervals.Add(new Interval(lower, false, point, false, []));
            lower = point;
        }

        intervals.Add(new Interval(lower, false, null, false, []));
        return intervals;
    }

    // a x + b compared with 0, where the sign of a is known.
    private List<Interval>? Bounded(Expr difference, Comparison comparison)
    {
        List<Condition> defined = Domain.Conditions(difference, variable, complex: false, parameters: true);
        if (defined.Any(condition => condition.Left.DependsOn(variable) || condition.Right.DependsOn(variable)))
            return null;
        if (Polynomials.Coefficients(difference, variable, 1) is not [var constant, var slope] || SignOf(slope) is not int sign || sign == 0)
            return null;
        if (Needed([.. defined]) is not { } needs)
            return [];

        Expr end = (-constant / slope).Simplify(assumptions);
        List<Condition> conditions = Merged(needs);
        return (sign < 0 ? Flipped(comparison) : comparison) switch
        {
            Comparison.Less => [new Interval(null, false, end, false, conditions)],
            Comparison.LessOrEqual => [new Interval(null, false, end, true, conditions)],
            Comparison.Greater => [new Interval(end, false, null, false, conditions)],
            _ => [new Interval(end, true, null, false, conditions)],
        };
    }

    // The values a condition on the sign of the unknown allows.
    private static List<Interval> Ray(Condition sign) => sign.Comparison switch
    {
        Comparison.Greater => [new Interval(0, false, null, false, [])],
        Comparison.GreaterOrEqual => [new Interval(0, true, null, false, [])],
        Comparison.Less => [new Interval(null, false, 0, false, [])],
        Comparison.LessOrEqual => [new Interval(null, false, 0, true, [])],
        _ => [new Interval(null, false, 0, false, []), new Interval(0, false, null, false, [])],
    };

    // The points in ascending order, or null where two can't be ordered.
    private List<Expr>? Ascending(List<Expr> points)
    {
        var sorted = new List<(Expr Value, bool Excluded)>();
        return points.All(point => Inserted(sorted, point, excluded: false)) ? [.. sorted.Select(point => point.Value)] : null;
    }

    // Puts the point in its place among those in ascending order, once, excluded if it is either
    // time; false where it can't be ordered.
    private bool Inserted(List<(Expr Value, bool Excluded)> sorted, Expr value, bool excluded)
    {
        for (int at = sorted.Count; ; at--)
        {
            int? order = at == 0 ? 1 : Order(value, sorted[at - 1].Value);
            if (order is null)
                return false;
            if (order == 0)
            {
                sorted[at - 1] = (sorted[at - 1].Value, sorted[at - 1].Excluded || excluded);
                return true;
            }

            if (order > 0)
            {
                sorted.Insert(at, (value, excluded));
                return true;
            }
        }
    }

    // The sign of a - b, or null where it isn't known.
    private int? Order(Expr a, Expr b) => a.Equals(b) ? 0 : SignOf((a - b).Simplify(assumptions));

    // The values in both, each list apart and in ascending order; null where two ends can't be ordered.
    private List<Interval>? Intersected(IReadOnlyList<Interval> first, IReadOnlyList<Interval> second)
    {
        var intervals = new List<Interval>();
        for (int i = 0, j = 0; i < first.Count && j < second.Count;)
        {
            Interval a = first[i], b = second[j];
            if (CompareLower(a, b) is not int lower || CompareUpper(a, b) is not int upper)
                return null;

            Interval low = lower >= 0 ? a : b, high = upper <= 0 ? a : b;
            bool includesLower = low.IncludesLower && (lower != 0 || b.IncludesLower);
            bool includesUpper = high.IncludesUpper && (upper != 0 || b.IncludesUpper);
            int? width = low.Lower is null || high.Upper is null ? 1 : Order(high.Upper, low.Lower);
            if (width is null)
                return null;
            List<Condition> conditions = Merged([.. a.Conditions, .. b.Conditions]);
            if (width > 0)
                intervals.Add(new Interval(low.Lower, includesLower, high.Upper, includesUpper, conditions));
            else if (width == 0 && includesLower && includesUpper)
                intervals.Add(Interval.Point(low.Lower!, conditions));

            if (upper <= 0)
                i++;
            if (upper >= 0)
                j++;
        }

        return intervals;
    }

    // Which lower end is higher, an open one above a closed one at the same value; null where it isn't known.
    private int? CompareLower(Interval a, Interval b) =>
        (a.Lower, b.Lower) switch
        {
            (null, null) => 0,
            (null, _) => -1,
            (_, null) => 1,
            var (x, y) => Order(x, y) is int order && order == 0 ? b.IncludesLower.CompareTo(a.IncludesLower) : Order(x, y),
        };

    // Which upper end is higher, a closed one above an open one at the same value; null where it isn't known.
    private int? CompareUpper(Interval a, Interval b) =>
        (a.Upper, b.Upper) switch
        {
            (null, null) => 0,
            (null, _) => 1,
            (_, null) => -1,
            var (x, y) => Order(x, y) is int order && order == 0 ? a.IncludesUpper.CompareTo(b.IncludesUpper) : Order(x, y),
        };
}
