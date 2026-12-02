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

        List<Interval>? intervals = Intervals(left, right, difference, comparison);
        if (intervals is not null && SignAssumed().FirstOrDefault() is { } sign)
            intervals = Intersected(intervals, Ray(sign));

        // The families after the single intervals the cut leaves of some.
        return intervals is null
            ? IntervalSet.Of(variable, [], [new Condition(left, comparison, right)], assumptions)
            : IntervalSet.Of(variable, [.. intervals.Where(interval => interval.Index is null), .. intervals.Where(interval => interval.Index is not null)], [], assumptions);
    }

    private List<Interval>? Intervals(Expr left, Expr right, Expr difference, Comparison comparison) =>
        !difference.DependsOn(variable) ? WithoutUnknown(difference, comparison)
        : (comparison == Comparison.NotEqual ? Apart(left, right, difference) : Bounded(difference, comparison))
            ?? Charted(difference, comparison) ?? Periodic(difference, comparison) ?? Unfolded(difference, comparison)
            ?? Unwrapped(difference, comparison) ?? Cased(difference, comparison);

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
        var sorted = new List<ChartPoint>();
        return points.All(point => Inserted(sorted, new(point, false, 0))) ? [.. sorted.Select(point => point.Value)] : null;
    }

    // Puts the point in its place among those in ascending order, once, with the marks of both
    // where it is there already; false where it can't be ordered.
    private bool Inserted(List<ChartPoint> sorted, ChartPoint point)
    {
        for (int at = sorted.Count; ; at--)
        {
            int? order = at == 0 ? 1 : Order(point.Value, sorted[at - 1].Value);
            if (order is null)
                return false;
            if (order == 0)
            {
                ChartPoint there = sorted[at - 1];
                sorted[at - 1] = there with { Root = there.Root || point.Root, Ends = there.Ends | point.Ends };
                return true;
            }

            if (order > 0)
            {
                sorted.Insert(at, point);
                return true;
            }
        }
    }

    // Within a range given as doubles, an end too close to one of the range to tell from it counts
    // as at it: 2 * π at 2 * Math.PI.
    private bool _nearIsAt;

    // The sign of a - b, as the case decides it where there is one; null where it isn't known.
    private int? Order(Expr a, Expr b)
    {
        if (a.Equals(b))
            return 0;
        Expr difference = (a - b).Simplify(assumptions);
        return SignOf(difference) ?? (_context.Count > 0 ? SignIn(difference) : null) ?? (_nearIsAt && difference.GetVariables().Count == 0 ? 0 : null);
    }
}
