using Epsilon.Core;
using Epsilon.Solving;

namespace Epsilon.Calculus;

// A part of the line, without ends where it goes on to -inf or inf, and what an expression is
// between them: null where it has no value.
internal readonly record struct Stretch(Expr? From, Expr? To, Expr? Value, bool IncludesFrom = false, bool IncludesTo = false);

internal static class Cases
{
    // Simplify never folds 0/0.
    private static readonly Expr Undefined = new Divide(0, 0);

    public static bool In(Expr e, string variable) => Outermost(e, variable) is not null;

    // abs, sign, min and max of the variable as piecewise expressions.
    public static Expr Unfolded(Expr e, string variable)
    {
        if (!e.DependsOn(variable) || ComplexParts.HasImaginaryUnit(e) && e is Abs or Sign or Min or Max)
            return e;

        return e.MapChildren(child => Unfolded(child, variable)) switch
        {
            Abs { Argument: var u } => new Piecewise([new PiecewiseBranch(-u, [u < 0])], u),
            Sign { Argument: var u } => new Piecewise([new PiecewiseBranch(-1, [u < 0]), new PiecewiseBranch(1, [u > 0])], 0),
            Min { Left: var u, Right: var v } => new Piecewise([new PiecewiseBranch(u, [u < v])], v),
            Max { Left: var u, Right: var v } => new Piecewise([new PiecewiseBranch(u, [u > v])], v),
            var other => other,
        };
    }

    // The stretches between the points where the cases meet, in ascending order: null where those
    // points aren't found, or a symbol decides their order.
    public static List<Stretch>? Split(Expr f, string variable, Expr? from = null, Expr? to = null)
    {
        if (Parts(f, variable, from, to) is not { } parts)
            return null;

        var stretches = new List<Stretch>();
        foreach (Stretch part in parts)
        {
            if (stretches.Count > 0 && stretches[^1].Value!.Equals(part.Value))
                stretches[^1] = stretches[^1] with { To = part.To };
            else
                stretches.Add(part);
        }

        return [.. stretches.Select(stretch => stretch with { Value = IsUndefined(stretch.Value!) ? null : Known(stretch, variable) })];
    }

    // An antiderivative on each stretch, with constants by which it goes on from one to the next
    // where it is finite between them.
    public static List<Stretch>? Integrals(Expr f, string variable)
    {
        if (Split(f, variable) is not { } stretches)
            return null;

        var integrals = new List<Stretch>();
        Expr? reached = null;
        foreach (var (from, to, value, _, _) in stretches)
        {
            if (value is null)
            {
                integrals.Add(new Stretch(from, to, null));
                reached = null;
                continue;
            }

            Expr integral = Each(value, variable, part => part.Integrate(variable));
            var (start, includesFrom) = from is null ? default : End(integral, variable, from, LimitDirection.Right);
            if (reached is not null && start is not null)
                integral += (reached - start).Simplify();

            (reached, bool includesTo) = to is null ? default : End(integral, variable, to, LimitDirection.Left);
            integrals.Add(new Stretch(from, to, integral, includesFrom, includesTo));
        }

        return integrals;
    }

    public static Expr Joined(List<Stretch> stretches, string variable)
    {
        var x = new Variable(variable);
        var branches = new List<PiecewiseBranch>();
        Expr? otherwise = null;
        bool gap = false;
        for (int i = 0; i < stretches.Count; i++)
        {
            var (from, to, value, includesFrom, includesTo) = stretches[i];
            if (value is null)
            {
                gap = true;
                continue;
            }

            var conditions = new List<Condition>();
            if (gap)
                conditions.Add(includesFrom ? x >= from! : x > from!);
            if (to is not null)
                conditions.Add(includesTo && !stretches[i + 1].IncludesFrom ? x <= to : x < to);

            if (conditions.Count == 0)
                otherwise = value;
            else
                branches.Add(new PiecewiseBranch(value, conditions));
        }

        return branches.Count == 0 ? otherwise ?? Undefined : new Piecewise(branches, otherwise);
    }

    // Case by case where the conditions don't have the variable: by x, piecewise(x, n > 0, 1) is
    // integrated as piecewise(x^2 / 2, n > 0, x).
    public static Expr Each(Expr e, string variable, Func<Expr, Expr> map)
    {
        if (Outermost(e, variable) is not { } cases || Changing(e, variable) is not null)
            return map(e);

        Expr Of(Expr value) => Each(Breakpoints.Replaced(e, cases, value), variable, map);
        return new Piecewise([.. cases.Branches.Select(branch => new PiecewiseBranch(Of(branch.Value), branch.Conditions))],
            cases.Otherwise is { } otherwise ? Of(otherwise) : null);
    }

    private static Piecewise? Outermost(Expr e, string variable) => e is not Piecewise piecewise
        ? First(e.Children, child => Outermost(child, variable))
        : piecewise.DependsOn(variable) ? piecewise : null;

    private static Piecewise? First(IEnumerable<Expr> parts, Func<Expr, Piecewise?> find) =>
        parts.Select(find).FirstOrDefault(found => found is not null);

    private static bool HasUndefined(Expr e) => e.Equals(Undefined) || e.Children.Any(HasUndefined);

    public static bool IsUndefined(Expr e) => e.Equals(Undefined) || e is not Piecewise && e.Children.Any(IsUndefined);

    // Simplified with what the stretch says of the variable: abs(x) is x where x > 0.
    private static Expr Known(Stretch stretch, string variable)
    {
        var x = new Variable(variable);
        Expr value = stretch.Value!.Simplify();
        var there = new List<Condition>();
        if (stretch.From is { } from)
            there.Add(x > from);
        if (stretch.To is { } to)
            there.Add(x < to);

        return there.Count > 0 && !HasPiecewise(value)
            && new Piecewise([new PiecewiseBranch(value, there)]).Simplify() is Piecewise { Branches: [var known], Otherwise: null }
            ? known.Value
            : value;
    }

    private static bool HasPiecewise(Expr e) => e is Piecewise || e.Children.Any(HasPiecewise);

    private static List<Stretch>? Parts(Expr f, string variable, Expr? from, Expr? to)
    {
        if (Changing(f, variable) is not { } cases)
            return [new Stretch(from, to, f)];

        var ends = new List<Expr?> { from, to };
        var sets = new Dictionary<(Expr, Expr), (IntervalSet AtMost, IntervalSet AtLeast)>();
        foreach (Condition condition in cases.Branches.SelectMany(branch => branch.Conditions).Where(condition => Depends(condition, variable)))
        {
            if (sets.ContainsKey((condition.Left, condition.Right)))
                continue;
            if (Solved(condition, Comparison.LessOrEqual, variable, from, to) is not { } atMost
                || Solved(condition, Comparison.GreaterOrEqual, variable, from, to) is not { } atLeast)
                return null;

            sets[(condition.Left, condition.Right)] = (atMost, atLeast);
            foreach (Expr end in atMost.Intervals.Concat(atLeast.Intervals).SelectMany(interval => new[] { interval.Lower, interval.Upper }).OfType<Expr>())
            {
                if (Place(end, ends) is not var (index, there))
                    return null;
                if (!there)
                    ends.Insert(index, end);
            }
        }

        var spans = sets.ToDictionary(pair => pair.Key, pair => (AtMost: Spans(pair.Value.AtMost, ends), AtLeast: Spans(pair.Value.AtLeast, ends)));
        var stretches = new List<Stretch>();
        for (int i = 0; i + 1 < ends.Count; i++)
        {
            Expr taken = Taken(cases, variable, condition =>
            {
                var (atMost, atLeast) = spans[(condition.Left, condition.Right)];
                return Holds(condition.Comparison, atMost.Any(Covers), atLeast.Any(Covers));
            });
            if (Parts(Breakpoints.Replaced(f, cases, taken), variable, ends[i], ends[i + 1]) is not { } parts)
                return null;
            stretches.AddRange(parts);

            bool Covers((int From, int To) span) => span.From <= i && i < span.To;
        }

        return stretches;
    }

    // The outermost with the variable in a condition, so that the cases inside one that isn't
    // taken don't count, but those in its conditions before it.
    private static Piecewise? Changing(Expr e, string variable)
    {
        if (!e.DependsOn(variable))
            return null;
        if (e is not Piecewise piecewise || !piecewise.Branches.Any(branch => branch.Conditions.Any(condition => Depends(condition, variable))))
            return First(e.Children, child => Changing(child, variable));

        var sides = piecewise.Branches.SelectMany(branch => branch.Conditions).SelectMany(condition => new[] { condition.Left, condition.Right });
        return First(sides, side => Changing(side, variable)) ?? piecewise;
    }

    private static bool Depends(Condition condition, string variable) => condition.Left.DependsOn(variable) || condition.Right.DependsOn(variable);

    private static IntervalSet? Solved(Condition condition, Comparison comparison, string variable, Expr? from, Expr? to)
    {
        Expr left = condition.Left, right = condition.Right;
        // floor(u)' has u != floor(u), which fails only at single points.
        if (right is Floor { Argument: var u } && u.Equals(left) && Breakpoints.IsSmooth(u, variable))
            (left, right) = (1, 0);
        // Neither <= nor >= holds for a side without a value.
        if (IsUndefined(left) || IsUndefined(right))
            (left, comparison, right) = (1, Comparison.Less, 0);

        IntervalSet set = new Inequality(left, comparison, right).Solve(variable);
        if (from is not null && to is not null && set.Intervals.Any(interval => interval.Index is not null))
            set = set.Within(from, to);

        return set.IsComplete && set.Intervals.All(interval => interval.Index is null && interval.Conditions.Count == 0) ? set : null;
    }

    // The index of a point among ascending ends, of the first or the last of them where it is
    // beyond, and whether it is one of them; null where a symbol decides.
    private static (int Index, bool There)? Place(Expr point, List<Expr?> ends)
    {
        int low = 0, high = ends.Count - 1;
        if (ends[low] is { } first && Order(point, first) is not > 0 and var below)
            return below is null ? null : (low, true);
        if (ends[high] is { } last && Order(point, last) is not < 0 and var above)
            return above is null ? null : (high, true);

        while (high - low > 1)
        {
            int middle = (low + high) / 2;
            switch (Order(point, ends[middle]!))
            {
                case null:
                    return null;
                case 0:
                    return (middle, true);
                case < 0:
                    high = middle;
                    break;
                default:
                    low = middle;
                    break;
            }
        }

        return (high, false);
    }

    private static int? Order(Expr a, Expr b)
    {
        Expr sign = a.Equals(b) ? 0 : new Sign(a - b).Simplify();
        if (sign is Constant { Value.Sign: var known })
            return known;
        if (sign.GetVariables().Count > 0)
            return null;

        double x = a.Evaluate(), y = b.Evaluate();
        return Math.Abs(x - y) <= 1e-14 * Math.Max(Math.Abs(x), Math.Abs(y)) ? 0 : x.CompareTo(y);
    }

    private static List<(int From, int To)> Spans(IntervalSet set, List<Expr?> ends) =>
        [.. set.Intervals.Select(interval => (
            interval.Lower is { } lower ? Place(lower, ends)!.Value.Index : 0,
            interval.Upper is { } upper ? Place(upper, ends)!.Value.Index : ends.Count - 1))];

    // Null where a side has no value, and so left <= right and left >= right both fail.
    private static bool? Holds(Comparison comparison, bool atMost, bool atLeast) => !atMost && !atLeast ? null : comparison switch
    {
        Comparison.Equal => atMost && atLeast,
        Comparison.NotEqual => !(atMost && atLeast),
        Comparison.Less => !atLeast,
        Comparison.LessOrEqual => atMost,
        Comparison.Greater => !atMost,
        _ => atLeast,
    };

    // What the cases are where the conditions on the variable hold or fail as told; the other
    // conditions stay.
    private static Expr Taken(Piecewise cases, string variable, Func<Condition, bool?> holds)
    {
        var branches = new List<PiecewiseBranch>();
        foreach (var (value, conditions) in cases.Branches)
        {
            var told = conditions.Where(condition => Depends(condition, variable)).Select(holds).ToList();
            if (told.Contains(false))
                continue;

            Expr taken = told.Contains(null) ? Undefined : value;
            List<Condition> rest = [.. conditions.Where(condition => !Depends(condition, variable))];
            if (rest.Count == 0)
                return branches.Count == 0 ? taken : new Piecewise(branches, taken);
            branches.Add(new PiecewiseBranch(taken, rest));
        }

        return branches.Count == 0 ? cases.Otherwise ?? Undefined : new Piecewise(branches, cases.Otherwise);
    }

    // e with the cases that hold where sign tells the signs of left - right for their conditions,
    // null for one without a value.
    public static Expr Settled(Expr e, string variable, Func<Expr, int?> sign)
    {
        if (e is not Piecewise cases || !cases.Branches.Any(branch => branch.Conditions.Any(condition => Depends(condition, variable))))
            return e.DependsOn(variable) ? e.MapChildren(child => Settled(child, variable, sign)) : e;

        // Of no matter where another condition of the same branch fails.
        NotSupportedException? unknown = null;
        Expr taken = Taken(cases, variable, condition =>
        {
            try
            {
                Expr difference = Settled(condition.Left - condition.Right, variable, sign);
                return !IsUndefined(difference) && sign(difference) is { } known ? Holds(condition.Comparison, known <= 0, known >= 0) : null;
            }
            catch (NotSupportedException failure)
            {
                unknown ??= failure;
                return null;
            }
        });

        return unknown is not null && HasUndefined(taken) ? throw unknown : Settled(taken, variable, sign);
    }

    // The limit at an end of the stretch, null where it isn't a finite real number, and whether
    // the integral has it as its value there.
    private static (Expr? Limit, bool Taken) End(Expr integral, string variable, Expr point, LimitDirection side)
    {
        if (!Breakpoints.SingularAt(integral, variable, point))
            return integral.Substitute(variable, point).Simplify() is var value && IsFinite(value) ? (value, true) : default;

        Limit limit;
        try
        {
            limit = integral.Limit(variable, point, side);
        }
        catch (InvalidOperationException)
        {
            return default;
        }

        return limit.Kind == LimitKind.Finite ? (limit.Value, IsAt(integral, variable, point, limit.Value)) : default;
    }

    private static bool IsFinite(Expr value) =>
        value.GetVariables().Count > 0 || ComplexParts.HasImaginaryUnit(value) || double.IsFinite(value.Evaluate());

    private static bool IsAt(Expr integral, string variable, Expr point, Expr limit)
    {
        try
        {
            return Order(integral.Substitute(variable, point).Simplify(), limit) == 0;
        }
        catch (Exception e) when (e is ArithmeticException or InvalidOperationException)
        {
            return false;
        }
    }
}
