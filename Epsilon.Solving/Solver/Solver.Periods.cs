using Epsilon.Core;

namespace Epsilon.Solving;

// Inequalities with a periodic function of the unknown, solved over one period as families of
// intervals that repeat with it: cos(x) > 0 on (-π / 2 + 2 * π * k, π / 2 + 2 * π * k).
internal sealed partial class Solver
{
    // A common period more than this many times another isn't used.
    private const int MaxPeriods = 64;

    // More points than this in one period aren't charted.
    private const int MaxPoints = 4096;

    // A periodic function of the unknown compared with 0, by its sign over one period, as Charted
    // takes it: around the circle a period closes, between the points where it is 0 or its domain
    // ends, it keeps one sign on each stretch, and so does every shift of it by a period.
    private List<Interval>? Periodic(Expr difference, Comparison comparison)
    {
        if (difference.GetVariables().Any(name => name != variable) || !Continuous(difference) || PeriodOf(difference) is not { } period)
            return null;
        List<Condition> defined = Domain.Conditions(difference, variable, complex: false);
        if (defined.Count > MaxConditions)
            return null;

        Expr from = (-period / 2).Simplify(assumptions);
        var points = new List<ChartPoint>();
        if (RootsInPeriod(difference, 0, from, period) is not { } roots || roots.Any(root => !Inserted(points, new(root, true, 0))))
            return null;
        for (int j = 0; j < defined.Count; j++)
        {
            if (RootsInPeriod(defined[j].Left, defined[j].Right, from, period) is not { } ends
                || ends.Any(end => !Inserted(points, new(end, false, 1L << j))))
                return null;
        }

        if (points.Count == 0)
        {
            return HoldsAt(new ChartPoint(0, false, 0), difference, defined, comparison) switch
            {
                true => [Interval.Everything([])],
                false => [],
                null => null,
            };
        }

        // Place 2i is point i, place 2i + 1 the stretch after it, the last one up to point 0 a period on.
        double[] values = [.. points.Select(point => point.Value.Evaluate()), points[0].Value.Evaluate() + period.Evaluate()];
        var holds = new List<bool>();
        for (int i = 0; i < points.Count; i++)
        {
            if (HoldsAt(points[i], difference, defined, comparison) is not bool point
                || Between(values[i], values[i + 1]) is not { } at
                || HoldsAt(new ChartPoint(new Constant(at), false, 0), difference, defined, comparison) is not bool stretch)
                return null;
            holds.Add(point);
            holds.Add(stretch);
        }

        if (holds.TrueForAll(held => held))
            return [Interval.Everything([])];

        // Once round from a place where it fails, each run of places where it holds is an interval
        // of a family; a place n round the circle is a period on for each time round.
        int count = holds.Count, start = holds.IndexOf(false) + 1;
        Expr PointAt(int place) => (points[place % count / 2].Value + place / count * period).Simplify(assumptions);
        var families = new List<Interval>();
        for (int place = start; place < start + count; place++)
        {
            if (!holds[place % count])
                continue;
            int first = place;
            while (place + 1 < start + count && holds[(place + 1) % count])
                place++;

            bool closedBelow = first % 2 == 0, closedAbove = place % 2 == 0;
            Expr lower = PointAt(closedBelow ? first : first - 1), upper = PointAt(closedAbove ? place : place + 1);
            families.Add(Family(lower, closedBelow, upper, closedAbove, period, [])!);
        }

        return Sorted(Shortest(families, period));
    }

    // The period of expr, where the unknown is only in trigonometric functions of a multiple of it
    // plus a number: a common multiple of theirs, 2 * π for sin(x) + cos(2x), 2 for sin(π * x); null
    // where the unknown is elsewhere, or they have none, as sin(x) and sin(π * x).
    private Expr? PeriodOf(Expr expr)
    {
        var periods = new List<Expr>();
        bool Collect(Expr e)
        {
            switch (e)
            {
                case Sin or Cos or Tan or Cot or Sec or Csc when e.Children[0].DependsOn(variable):
                    Expr slope = e.Children[0].Differentiate(variable).Simplify(assumptions);
                    if (slope.GetVariables().Count > 0 || SignOf(slope) is not int sign || sign == 0)
                        return e.Children.All(Collect);
                    periods.Add(((e is Tan or Cot ? Expr.PI : 2 * Expr.PI) / (sign * slope)).Simplify(assumptions));
                    return true;
                case Variable unknown when unknown.Name == variable:
                    return false;
                default:
                    return e.Children.All(Collect);
            }
        }

        return Collect(expr) && periods.Count > 0 ? CommonPeriod(periods) : null;
    }

    // The least common multiple of periods, numbers; null where they have none, or it is more than
    // MaxPeriods times one of them.
    private Expr? CommonPeriod(IReadOnlyList<Expr> periods)
    {
        Expr common = periods[0];
        foreach (Expr period in periods.Skip(1))
        {
            // period = n / d * common, n and d coprime: the least multiple of both is n * common.
            if (Ratio(period, common) is not Constant { Value: { Sign: > 0 } ratio } || ratio.Numerator > MaxPeriods)
                return null;
            common = (common * new Rational(ratio.Numerator)).Simplify(assumptions);
        }

        return periods.All(period => Ratio(common, period) is Constant { Value: { IsInteger: true } times } && times <= MaxPeriods) ? common : null;
    }

    // The solutions of left = right in [from, from + period), where all of them are families of
    // numbers; null where they aren't, or aren't all found.
    private List<Expr>? RootsInPeriod(Expr left, Expr right, Expr from, Expr period)
    {
        SolutionSet roots = new Solver(variable, assumptions, complex: false, outer: this).Solve(left, right);
        if (!roots.IsComplete || roots.Solutions.Any(root => root.Index is null || root.Conditions.Count > 0
            || root.Start.GetVariables().Count > 0 || root.Period!.GetVariables().Count > 0))
            return null;

        Expr to = (from + period).Simplify(assumptions);
        var values = new List<Expr>();
        foreach (Solution family in roots.Solutions)
        {
            if (First(family.Start, family.Period!, from, order => order >= 0) is not { } index)
                return null;
            for (; ; index += 1)
            {
                Expr value = (family.Start + index * family.Period!).Simplify(assumptions);
                if (Order(value, to) is not int order)
                    return null;
                if (order >= 0)
                    break;
                values.Add(value);
                if (values.Count > MaxPoints)
                    return null;
            }
        }

        return values;
    }

    // The first index whose value of start + period * index is past an end, past telling that
    // by how the value compares with it, and false before; null where that isn't known.
    private Rational? First(Expr start, Expr period, Expr end, Func<int, bool> past)
    {
        Expr quotient = Ratio(end - start, period);
        double estimate = quotient is Constant { Value: var q } ? q.Floor().ToDouble() : Math.Floor(quotient.Evaluate());
        if (!double.IsFinite(estimate))
            return null;

        var near = (Rational)estimate;
        for (Rational index = near - 2; index <= near + 3; index += 1)
        {
            if (Order((start + index * period).Simplify(assumptions), end) is not int order)
                return null;
            if (past(order))
                return index == near - 2 ? null : index;
        }

        return null;
    }

    // The family from lower + period * k to upper + period * k, moved by whole periods to have its
    // middle at index 0 in (-period / 2, period / 2], as it is usually written, and its conditions
    // on the index turned into bounds; null where no index meets them, the one interval where one does.
    private Interval? Family(Expr lower, bool includesLower, Expr upper, bool includesUpper, Expr period, IReadOnlyList<Condition> conditions)
    {
        var k = new Variable(_index);
        lower = lower.Simplify(assumptions);
        upper = upper.Simplify(assumptions);
        period = period.Simplify(assumptions);
        if (Shift(Ratio((lower + upper) / 2, period)) is { IsZero: false } shift)
        {
            lower = (lower - shift * period).Simplify(assumptions);
            upper = (upper - shift * period).Simplify(assumptions);
            conditions = Reindexed(conditions, k + shift);
        }

        return Collapsed(conditions) switch
        {
            null => null,
            (var open, { } only) => Member(lower, includesLower, upper, includesUpper, period, only, open),
            var (open, _) => new Interval(lower, includesLower, upper, includesUpper, period, _index, open, assumptions),
        };
    }

    // The interval of a family at one index; null where its conditions leave it out.
    private Interval? Member(Expr lower, bool includesLower, Expr upper, bool includesUpper, Expr period, Rational index, IReadOnlyList<Condition> conditions)
    {
        var open = new List<Condition>();
        foreach (Condition condition in Reindexed(conditions, index))
        {
            switch (Decide(condition))
            {
                case false:
                    return null;
                case null:
                    open.Add(Tidied(condition));
                    break;
            }
        }

        Expr low = (lower + index * period).Simplify(assumptions);
        return lower.Equals(upper)
            ? Interval.Point(low, open)
            : new Interval(low, includesLower, (upper + index * period).Simplify(assumptions), includesUpper, open);
    }

    // A family at one index. Deciding conditions doesn't need the unknown, so the index stands in.
    internal static Interval? At(Interval family, Rational index, Assumptions assumptions) =>
        new Solver(family.Index!, assumptions, complex: false) { _index = family.Index! }
            .Member(family.LowerStart!, family.IncludesLower, family.UpperStart!, family.IncludesUpper, family.Period!, index, family.Conditions);

    // Families of one period, with the same conditions, as those of the shortest period they
    // repeat with: (-π / 6 + 2 * π * k, π / 6 + 2 * π * k) and (5 * π / 6 + 2 * π * k, 7 * π / 6 + 2 * π * k)
    // as (-π / 6 + π * k, π / 6 + π * k). A period m times shorter moves each family onto another,
    // so moved to it, they fall into groups of m that are one family.
    private List<Interval> Shortest(List<Interval> families, Expr period)
    {
        if (families.Count > MaxPeriods)
            return families;

        for (int m = families.Count; m >= 2; m--)
        {
            if (families.Count % m != 0)
                continue;
            Expr shorter = (period / m).Simplify(assumptions);
            var groups = new List<(Interval Family, int Count)>();
            foreach (Interval family in families)
            {
                if (Family(family.LowerStart!, family.IncludesLower, family.UpperStart!, family.IncludesUpper, shorter, family.Conditions) is not { Index: not null } moved)
                    break;
                int at = groups.FindIndex(group => Same(group.Family, moved));
                if (at < 0)
                    groups.Add((moved, 1));
                else
                    groups[at] = (groups[at].Family, groups[at].Count + 1);
            }

            if (groups.Count * m == families.Count && groups.TrueForAll(group => group.Count == m))
                return [.. groups.Select(group => group.Family)];
        }

        return families;
    }

    private bool Same(Interval a, Interval b) =>
        a.IncludesLower == b.IncludesLower && a.IncludesUpper == b.IncludesUpper
        && Order(a.LowerStart!, b.LowerStart!) == 0 && Order(a.UpperStart!, b.UpperStart!) == 0
        && a.Conditions.SequenceEqual(b.Conditions);

    // Families in ascending order of their lower ends at index 0, as they are where those can't be ordered.
    private List<Interval> Sorted(List<Interval> families)
    {
        var sorted = new List<Interval>();
        foreach (Interval family in families)
        {
            int at = sorted.Count;
            for (; at > 0; at--)
            {
                if (Order(family.LowerStart!, sorted[at - 1].LowerStart!) is not int order)
                    return families;
                if (order >= 0)
                    break;
            }

            sorted.Insert(at, family);
        }

        return sorted;
    }
}
