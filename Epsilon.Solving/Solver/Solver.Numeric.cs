using Epsilon.Core;

namespace Epsilon.Solving;

// Inequalities solved numerically: the intervals with numbers for ends, and in a range those of
// each family there one by one.
internal sealed partial class Solver
{
    internal static NumericIntervalSet Numerically(
        string variable, Assumptions assumptions, Expr left, Comparison comparison, Expr right, (double From, double To)? range)
    {
        var solver = new Solver(variable, assumptions, complex: false, numeric: true);
        IntervalSet set = solver.Solve(left, comparison, right);
        var whole = new Condition(left, comparison, right);
        if (range is not var (from, to))
            return solver.Approximated(set, whole);

        // Solved on the whole line, the solutions need only cutting to the range; the scan for the
        // ends of the rest needs it to be finite, or a change of variable.
        if (!set.IsComplete)
        {
            solver = new Solver(variable, assumptions, complex: false, numeric: true, region: (from, to)) { _nearIsAt = true };
            set = solver.Solve(left, comparison, right);
        }

        solver._nearIsAt = true;
        Expr? End(double end) => double.IsFinite(end) ? end : null;
        var cut = IntervalSet.Of(variable, [new Interval(End(from), true, End(to), true, [])], [], assumptions);
        return solver.Approximated(solver.Intersect(set, cut), whole);
    }

    // A family too many intervals to list, as on the whole line, leaves the whole inequality
    // unsolved: its intervals are among the solutions of that.
    private NumericIntervalSet Approximated(IntervalSet set, Condition whole)
    {
        var intervals = new List<NumericInterval>();
        bool listed = true;
        foreach (Interval interval in set.Intervals)
        {
            if (interval.Index is not null)
                listed &= Members(interval, intervals);
            else if (interval.Conditions.Count > 0)
                listed = false;
            else
                intervals.Add(new(Number(interval.Lower, double.NegativeInfinity), interval.IncludesLower, Number(interval.Upper, double.PositiveInfinity), interval.IncludesUpper));
        }

        List<Condition> unsolved = [.. set.Unsolved];
        if (!listed && !unsolved.Contains(whole))
            unsolved.Add(whole);
        return new NumericIntervalSet(variable, [.. intervals.OrderBy(interval => interval.Lower).ThenBy(interval => interval.Upper)], unsolved);
    }

    private double Number(Expr? end, double unbounded) => end is null ? unbounded : Number(end).Real;

    // The intervals of a family with its index bounded both ways; false where it isn't, or they
    // are more than MaxNumbers.
    private bool Members(Interval family, List<NumericInterval> intervals)
    {
        if (IndexBounds(family.Conditions, family.Index!) is not var (first, last, excluded)
            || !double.IsFinite(first) || !double.IsFinite(last) || last - first > MaxNumbers)
            return false;

        double lower = Number(family.LowerStart!).Real, upper = Number(family.UpperStart!).Real, period = Number(family.Period!).Real;
        for (double k = first; k <= last; k++)
        {
            if (!excluded.Contains(k))
                intervals.Add(new(Math.FusedMultiplyAdd(k, period, lower), family.IncludesLower, Math.FusedMultiplyAdd(k, period, upper), family.IncludesUpper));
        }

        return true;
    }
}
