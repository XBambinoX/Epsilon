using Epsilon.Core;

namespace Epsilon.Solving;

// Intersections and unions of the solutions of inequalities in one unknown.
internal sealed partial class Solver
{
    internal IntervalSet Intersect(IntervalSet first, IntervalSet second)
    {
        (first, second) = OnOneIndex(first, second);
        var unordered = new List<Condition>();
        List<Interval> intervals = Grouped(Intersected(first.Intervals, second.Intervals, unordered)!);

        // What wasn't found of one set can be in both only where the other has solutions.
        var unsolved = new List<Condition>();
        if (!second.IsEmpty)
            unsolved.AddRange(first.Unsolved);
        if (!first.IsEmpty)
            unsolved.AddRange(second.Unsolved);
        unsolved.AddRange(unordered);
        return IntervalSet.Of(variable, intervals, [.. unsolved.Distinct()], assumptions);
    }

    // The values in [from, to], as Intersect gives them.
    internal static IntervalSet IntervalsWithin(IntervalSet set, Expr from, Expr to, Assumptions assumptions) =>
        new Solver(set.Variable, assumptions, complex: false) { _nearIsAt = true }
            .Intersect(set, IntervalSet.Of(set.Variable, [new Interval(from.Simplify(assumptions), true, to.Simplify(assumptions), true, [])], [], assumptions));

    internal IntervalSet Union(IntervalSet first, IntervalSet second)
    {
        (first, second) = OnOneIndex(first, second);
        List<Interval> intervals = Grouped([.. first.Intervals, .. second.Intervals]);
        if (intervals.Find(interval => interval is { Lower: null, Upper: null, Conditions.Count: 0 }) is { } everything)
            return IntervalSet.Of(variable, [everything], [], assumptions);
        return IntervalSet.Of(variable, intervals, [.. first.Unsolved.Concat(second.Unsolved).Distinct()], assumptions);
    }

    // The families of both sets with this solver's index, that of the first family in either.
    private (IntervalSet, IntervalSet) OnOneIndex(IntervalSet first, IntervalSet second)
    {
        _index = first.Index ?? second.Index ?? _index;
        IntervalSet Renamed(IntervalSet set) => set.Index is null || set.Index == _index
            ? set
            : IntervalSet.Of(variable, [.. set.Intervals.Select(interval => interval.Index is null ? interval : interval.Renamed(_index))], set.Unsolved, assumptions);
        return (Renamed(first), Renamed(second));
    }

    // The values in both, under the conditions of both, and where two ends can't be ordered, in the
    // cases that order them; null where those aren't found either, or with unordered, the bounds of
    // those two intervals added to it in place of their overlap.
    private List<Interval>? Intersected(IReadOnlyList<Interval> first, IReadOnlyList<Interval> second, List<Condition>? unordered = null)
    {
        var intervals = new List<Interval>();
        foreach (Interval a in first)
        {
            foreach (Interval b in second)
            {
                if (Joint(Others(a), Others(b)) is not { } conditions)
                    continue;
                if ((Overlaps(a, b, conditions) ?? OverlapInCases(a, b, conditions)) is { } parts)
                    intervals.AddRange(parts);
                else if (unordered is null)
                    return null;
                else
                    unordered.AddRange([.. Bounds(a), .. Bounds(b)]);
            }
        }

        return intervals;
    }

    // The conditions of an interval but those on the index of a family, which are its own.
    private IReadOnlyList<Condition> Others(Interval interval) =>
        interval.Index is null ? interval.Conditions : [.. interval.Conditions.Where(condition => !OnIndex(condition))];

    // The values in a and b, under the conditions given and those on the index of a family; null
    // where the ends can't be ordered.
    private List<Interval>? Overlaps(Interval a, Interval b, List<Condition> conditions) => (a.Index, b.Index) switch
    {
        (null, null) => Overlap(a, b, conditions, out Interval? overlap) ? overlap is null ? [] : [overlap] : null,
        (_, null) => Clipped(a, b, conditions),
        (null, _) => Clipped(b, a, conditions),
        _ => Crossed(a, b, conditions),
    };

    // The intervals of a family in a single one: those wholly in it as the family with its index
    // bounded, or one by one where it has at most MaxListed of them, and the parts of those across
    // its ends; null where the ends aren't numbers.
    private List<Interval>? Clipped(Interval family, Interval single, List<Condition> conditions)
    {
        Expr lower = family.LowerStart!, upper = family.UpperStart!, period = family.Period!;
        if (new[] { lower, upper, period, single.Lower, single.Upper }.Any(end => end is not null && end.GetVariables().Count > 0))
            return null;
        List<Condition> all = [.. conditions, .. family.Conditions.Where(OnIndex)];

        // From the lower end of the single interval, the first index whose interval reaches into
        // it and the first wholly in it; from the upper end, the last of each.
        Rational? reaching = null, inside = null, lastReaching = null, lastInside = null;
        if (single.Lower is { } a)
        {
            reaching = First(upper, period, a, order => order > 0 || order == 0 && family.IncludesUpper && single.IncludesLower);
            inside = First(lower, period, a, order => order > 0 || order == 0 && (single.IncludesLower || !family.IncludesLower));
            if (reaching is null || inside is null)
                return null;
        }

        if (single.Upper is { } b)
        {
            Rational? beyond = First(lower, period, b, order => order > 0 || order == 0 && !(family.IncludesLower && single.IncludesUpper));
            Rational? across = First(upper, period, b, order => order > 0 || order == 0 && family.IncludesUpper && !single.IncludesUpper);
            if (beyond is null || across is null)
                return null;
            (lastReaching, lastInside) = (beyond - 1, across - 1);
        }

        var parts = new List<Interval>();
        bool Add(Rational? from, Rational? to)
        {
            for (Rational? index = from; index <= to; index += 1)
            {
                if (Member(lower, family.IncludesLower, upper, family.IncludesUpper, period, index!.Value, all) is not { } member)
                    continue;
                if (!Overlap(member, single, [.. member.Conditions], out Interval? overlap))
                    return false;
                if (overlap is not null)
                    parts.Add(overlap);
            }

            return true;
        }

        if (reaching is { } low && lastReaching is { } high && high - low < MaxListed)
            return Add(low, high) ? parts : null;

        // Only an interval or two can be across an end.
        if (inside - reaching > 2 || lastReaching - lastInside > 2)
            return null;

        var k = new Variable(_index);
        List<Condition> bounded = [.. all];
        if (inside is { } fromInside)
            bounded.Add(new Condition(k, Comparison.GreaterOrEqual, fromInside));
        if (lastInside is { } toInside)
            bounded.Add(new Condition(k, Comparison.LessOrEqual, toInside));
        if (!Add(reaching, inside - 1))
            return null;
        if (Family(lower, family.IncludesLower, upper, family.IncludesUpper, period, bounded) is { } whole)
            parts.Add(whole);
        return Add(lastInside + 1, lastReaching) ? parts : null;
    }

    // The values in two families. Over a common period, an interval of one meets those of the other
    // a few periods on or back the same way at every index. Bounds on an index are rays the
    // intervals are cut to afterwards. Null where the periods have no common multiple, or the ends
    // aren't numbers.
    private List<Interval>? Crossed(Interval a, Interval b, List<Condition> conditions)
    {
        if (new[] { a.LowerStart!, a.UpperStart!, a.Period!, b.LowerStart!, b.UpperStart!, b.Period! }.Any(end => end.GetVariables().Count > 0)
            || !IndexRay(a, out Interval? rayA) || !IndexRay(b, out Interval? rayB) || CommonPeriod([a.Period!, b.Period!]) is not { } common)
            return null;

        double length = common.Evaluate();
        var families = new List<Interval>();
        foreach (Interval x in Copies(a, common))
        {
            foreach (Interval y in Copies(b, common))
            {
                double from = Math.Floor((x.Lower!.Evaluate() - y.Upper!.Evaluate()) / length) - 1;
                double to = Math.Ceiling((x.Upper!.Evaluate() - y.Lower!.Evaluate()) / length) + 1;
                for (double steps = from; steps <= to; steps++)
                {
                    Expr shift = (steps * common).Simplify(assumptions);
                    Interval moved = Like(y, (y.Lower! + shift).Simplify(assumptions), (y.Upper! + shift).Simplify(assumptions), []);
                    if (!Overlap(x, moved, [], out Interval? overlap))
                        return null;
                    if (overlap is not null && Family(overlap.Lower!, overlap.IncludesLower, overlap.Upper!, overlap.IncludesUpper, common, conditions) is { } family)
                        families.Add(family);
                }
            }
        }

        List<Interval>? cut = Grouped(families);
        if (rayA is not null)
            cut = Intersected(cut, [rayA]);
        if (cut is not null && rayB is not null)
            cut = Intersected(cut, [rayB]);
        return cut;
    }

    // A family's bounds on its index, k >= 1 or k <= 3, as the ray its intervals there make up:
    // [3 * π / 2, inf) for (-π / 2 + 2 * π * k, π / 2 + 2 * π * k) with k >= 1, closed where its
    // intervals are; null without bounds, false where a condition on the index isn't such a bound.
    private bool IndexRay(Interval family, out Interval? ray)
    {
        ray = null;
        Rational? from = null, to = null;
        foreach (Condition condition in family.Conditions.Where(OnIndex))
        {
            if (condition is not { Left: Variable, Right: Constant { Value: var n } })
                return false;
            switch (condition.Comparison)
            {
                case Comparison.GreaterOrEqual:
                    from = n;
                    break;
                case Comparison.LessOrEqual:
                    to = n;
                    break;
                default:
                    return false;
            }
        }

        if (from is not null || to is not null)
        {
            Expr? lower = from is { } first ? (family.LowerStart! + first * family.Period!).Simplify(assumptions) : null;
            Expr? upper = to is { } last ? (family.UpperStart! + last * family.Period!).Simplify(assumptions) : null;
            ray = new Interval(lower, family.IncludesLower, upper, family.IncludesUpper, []);
        }

        return true;
    }

    // The intervals of a family at index 0 that start the common period, a multiple of its own.
    private List<Interval> Copies(Interval family, Expr common)
    {
        var copies = new List<Interval>();
        var times = (int)((Constant)Ratio(common, family.Period!)).Value.ToDouble();
        for (int i = 0; i < times; i++)
        {
            Expr shift = (i * family.Period!).Simplify(assumptions);
            copies.Add(Like(family, (family.LowerStart! + shift).Simplify(assumptions), (family.UpperStart! + shift).Simplify(assumptions), []));
        }

        return copies;
    }

    // A single interval with the ends of another between other values.
    private static Interval Like(Interval like, Expr lower, Expr upper, IReadOnlyList<Condition> conditions) =>
        lower.Equals(upper) ? Interval.Point(lower, conditions) : new Interval(lower, like.IncludesLower, upper, like.IncludesUpper, conditions);

    // Whether the ends of a and b can be ordered, and then the values in both; null where there are
    // none. Ends known only to be in order, as 0 <= a^2, are taken as they are where coming together
    // leaves the same values: [0, a^2) of [0, inf) and (-inf, a^2) is empty at a = 0, as it should be.
    private bool Overlap(Interval a, Interval b, List<Condition> conditions, out Interval? overlap)
    {
        overlap = null;
        if (Inner(a.Lower, a.IncludesLower, b.Lower, b.IncludesLower, lower: true) is not bool lower
            || Inner(a.Upper, a.IncludesUpper, b.Upper, b.IncludesUpper, lower: false) is not bool upper)
            return false;

        Interval low = lower ? a : b, high = upper ? a : b;
        bool closed = low.IncludesLower && high.IncludesUpper;
        switch (low.Lower is null || high.Upper is null ? Comparison.Greater : Compared(high.Upper, low.Lower))
        {
            case null:
            case Comparison.LessOrEqual when closed:
                return false;
            case Comparison.Greater or Comparison.GreaterOrEqual:
                overlap = new Interval(low.Lower, low.IncludesLower, high.Upper, high.IncludesUpper, conditions);
                break;
            case Comparison.Equal when closed:
                overlap = Interval.Point(low.Lower!, conditions);
                break;
        }

        return true;
    }

    // The values in two single intervals whose ends can't be ordered, in the cases that order them,
    // solved under the conditions of both: (-a, inf) and [0, 1] are (-a, 1] if a <= 0 and a > -1,
    // and [0, 1] if a > 0. Null where those aren't found.
    private List<Interval>? OverlapInCases(Interval a, Interval b, List<Condition> conditions) =>
        a.Index is null && b.Index is null ? InCase(conditions, solver => solver.OverlapOrdered(a.With([]), b.With([]))) : null;

    private List<Interval>? OverlapOrdered(Interval a, Interval b)
    {
        a = new Interval(Assigned(a.Lower), a.IncludesLower, Assigned(a.Upper), a.IncludesUpper, []);
        b = new Interval(Assigned(b.Lower), b.IncludesLower, Assigned(b.Upper), b.IncludesUpper, []);
        if (Overlap(a, b, [], out Interval? overlap))
            return overlap is null ? [] : [overlap];
        return Cases(solver => solver.OverlapOrdered(a, b), OrderCases(a, b));
    }

    // The two cases that order the first two ends Overlap can't, the lower ends, the upper ones or
    // the inner two of those, each with the case where they are the same folded into the one that
    // gives its values: of (-a, inf) and [0, 1], -a >= 0, where the open end is the inner one, and -a < 0.
    private IReadOnlyList<Condition>[] OrderCases(Interval a, Interval b)
    {
        static IReadOnlyList<Condition>[] Two(Expr p, Comparison comparison, Expr q) =>
            [[new Condition(p, comparison, q)], [Negated(new Condition(p, comparison, q))]];

        if (Inner(a.Lower, a.IncludesLower, b.Lower, b.IncludesLower, lower: true) is not bool lower)
            return Two(a.Lower!, !a.IncludesLower || b.IncludesLower ? Comparison.GreaterOrEqual : Comparison.Greater, b.Lower!);
        if (Inner(a.Upper, a.IncludesUpper, b.Upper, b.IncludesUpper, lower: false) is not bool upper)
            return Two(a.Upper!, !a.IncludesUpper || b.IncludesUpper ? Comparison.LessOrEqual : Comparison.Less, b.Upper!);

        Interval low = lower ? a : b, high = upper ? a : b;
        return Two(low.Lower!, low.IncludesLower && high.IncludesUpper ? Comparison.LessOrEqual : Comparison.Less, high.Upper!);
    }

    // Whether a is the inner of two lower ends, the higher, or of two upper ends, the lower; at the
    // same value the one that isn't included. Null where that isn't known, or the two are known only
    // to be in order and the outer one is the one that isn't included, as at the same value it would
    // be the inner one.
    private bool? Inner(Expr? a, bool includesA, Expr? b, bool includesB, bool lower)
    {
        if (a is null || b is null)
            return b is null && (a is not null || lower);
        Comparison? order = Compared(a, b);
        if (!lower && order is { } turned && turned is not (Comparison.Equal or Comparison.NotEqual))
            order = Flipped(turned);
        return order switch
        {
            Comparison.Greater => true,
            Comparison.Less => false,
            Comparison.Equal => !includesA || includesB,
            Comparison.GreaterOrEqual when !includesA || includesB => true,
            Comparison.LessOrEqual when !includesB || includesA => false,
            _ => null,
        };
    }

    // The conditions of both, null where they can't hold together.
    private List<Condition>? Joint(IReadOnlyList<Condition> a, IReadOnlyList<Condition> b)
    {
        if (b.Count == 0)
            return [.. a];
        if (a.Count == 0)
            return [.. b];
        if (Needed([.. a, .. b]) is not { } needs)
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
    // Those of a family as one periodic condition, cos(2 * π * (x - middle) / period) compared with
    // cos(π * width / period), cos(x) > 0 for (-π / 2 + 2 * π * k, π / 2 + 2 * π * k); where only one
    // end is in it, it holds at the other end too, and on any index.
    private List<Condition> Bounds(Interval interval)
    {
        var x = new Variable(variable);
        if (interval.Period is { } period)
        {
            Expr middle = (interval.LowerStart! + interval.UpperStart!) / 2, width = interval.UpperStart! - interval.LowerStart!;
            return [new Condition(
                new Cos(2 * Expr.PI * (x - middle) / period).Simplify(assumptions),
                interval.IncludesLower || interval.IncludesUpper ? Comparison.GreaterOrEqual : Comparison.Greater,
                new Cos(Expr.PI * width / period).Simplify(assumptions))];
        }

        var bounds = new List<Condition>();
        if (interval.Lower is { } lower)
            bounds.Add(new Condition(x, interval.IncludesLower ? Comparison.GreaterOrEqual : Comparison.Greater, lower));
        if (interval.Upper is { } upper)
            bounds.Add(new Condition(x, interval.IncludesUpper ? Comparison.LessOrEqual : Comparison.Less, upper));
        return bounds;
    }

    // The intervals with the same conditions together, in the order those first come, each group
    // in ascending order and those in it that overlap or touch as one, the families after the
    // single ones; a group whose ends can't all be ordered stays as it is. Families that cover the
    // line are every value, and the single intervals with them nothing more.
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

        return [.. groups.SelectMany(IEnumerable<Interval> (group) =>
        {
            List<Interval> singles = group.FindAll(interval => interval.Index is null), families = group.FindAll(interval => interval.Index is not null);
            if (families.Count == 0)
                return Joined(singles) ?? singles;
            if (JoinedFamilies(families) is not { } joined)
                return [.. Joined(singles) ?? singles, .. families.Where((family, i) => !families.Take(i).Any(earlier => Same(earlier, family)))];
            if (joined is [{ Index: null } everything])
                return [everything];
            return [.. Joined(singles) ?? singles, .. joined];
        })];
    }

    // Families with the same conditions, none on the index, as fewest: those whose intervals overlap
    // or touch over a common period as one, or every value where they cover the line; null where
    // they have no common period or the ends aren't numbers.
    private List<Interval>? JoinedFamilies(List<Interval> families)
    {
        if (families.Any(family => family.Conditions.Any(OnIndex)
            || new[] { family.LowerStart!, family.UpperStart!, family.Period! }.Any(end => end.GetVariables().Count > 0))
            || CommonPeriod([.. families.Select(family => family.Period!)]) is not { } common)
            return null;

        // Each interval over the common period moved to start in [0, common), in ascending order.
        var copies = new List<Interval>();
        foreach (Interval copy in families.SelectMany(family => Copies(family, common)))
        {
            Expr quotient = Ratio(copy.Lower!, common);
            Rational shift = quotient is Constant { Value: var q } ? q.Floor() : (Rational)Math.Floor(quotient.Evaluate());
            copies.Add(Like(copy, (copy.Lower! - shift * common).Simplify(assumptions), (copy.Upper! - shift * common).Simplify(assumptions), []));
        }

        if (Joined(copies) is not { } joined)
            return null;

        // The last may reach round into the first ones a period on; no other can.
        while (joined.Count > 1)
        {
            Interval last = joined[^1], next = joined[0];
            Expr nextLower = (next.Lower! + common).Simplify(assumptions), nextUpper = (next.Upper! + common).Simplify(assumptions);
            if (Order(nextLower, last.Upper!) is not int gap)
                return null;
            if (gap > 0 || gap == 0 && !next.IncludesLower && !last.IncludesUpper)
                break;
            if (Order(nextUpper, last.Upper!) is not int further)
                return null;
            if (further > 0 || further == 0 && next.IncludesUpper)
                joined[^1] = new Interval(last.Lower, last.IncludesLower, nextUpper, next.IncludesUpper, []);
            joined.RemoveAt(0);
        }

        IReadOnlyList<Condition> conditions = families[0].Conditions;
        var result = new List<Interval>();
        foreach (Interval interval in joined)
        {
            // Wider than the period, or as wide with an end in it, it covers the line.
            if (Order((interval.Upper! - interval.Lower!).Simplify(assumptions), common) is not int wide)
                return null;
            if (wide > 0 || wide == 0 && (interval.IncludesLower || interval.IncludesUpper))
                return [Interval.Everything(conditions)];
            if (Family(interval.Lower!, interval.IncludesLower, interval.Upper!, interval.IncludesUpper, common, conditions) is not { } family)
                return null;
            result.Add(family);
        }

        return Sorted(Shortest(result, common));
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
