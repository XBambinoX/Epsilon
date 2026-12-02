using Epsilon.Core;

namespace Epsilon.Solving;

internal sealed partial class Solver
{
    // More conditions on the domain than this aren't charted, as the points mark them in a long.
    private const int MaxConditions = 63;

    // A point of a chart, where the function is 0 if it is a root, and where the conditions of its
    // domain in Ends, bit j for condition j, turn.
    private readonly record struct ChartPoint(Expr Value, bool Root, long Ends);

    // A function of the unknown compared with 0, by its sign between the points where it is 0 or
    // its domain ends: continuous between them, it keeps one sign on each stretch, which a number
    // in it shows. A root where the sign doesn't change, as 0 of x^2, is a point of its own.
    private List<Interval>? Charted(Expr difference, Comparison comparison)
    {
        if (difference.GetVariables().Any(name => name != variable) || !Continuous(difference))
            return null;
        List<Condition> defined = Domain.Conditions(difference, variable, complex: false);

        // Without the sign assumed for the unknown, which would leave out roots that bound the
        // stretches the sign is taken on; the intervals are cut to it afterwards. A domain ends
        // where one of its conditions turns, at a root of its two sides being equal.
        var points = new List<ChartPoint>();
        if (defined.Count > MaxConditions || SingleRoots(difference, 0) is not { } roots || roots.Any(root => !Inserted(points, new(root, true, 0))))
            return null;
        for (int j = 0; j < defined.Count; j++)
        {
            if (SingleRoots(defined[j].Left, defined[j].Right) is not { } ends || ends.Any(end => !Inserted(points, new(end, false, 1L << j))))
                return null;
        }

        if (!RangeEnds(points))
            return null;

        // The stretches and the points between them in order: stretch 0, point 0, stretch 1, ...
        double[] values = [.. points.Select(point => point.Value.Evaluate())];
        var holds = new List<bool>();
        for (int i = 0; i <= points.Count; i++)
        {
            if (Sample(values, i) is not { } at)
                return null;
            bool? stretch = OutOfRange(at.ToDouble()) ? false : HoldsAt(new ChartPoint(new Constant(at), false, 0), difference, defined, comparison);
            if (stretch is null)
                return null;
            holds.Add(stretch.Value);
            if (i == points.Count)
                break;
            bool? point = OutOfRange(values[i]) ? false : HoldsAt(points[i], difference, defined, comparison);
            if (point is null)
                return null;
            holds.Add(point.Value);
        }

        return Runs([.. points.Select(point => point.Value)], holds);
    }

    // The intervals where an inequality holds, from whether it does on each stretch and at each
    // point between them, in order: stretch 0, point 0, stretch 1, ...
    private static List<Interval> Runs(IReadOnlyList<Expr> points, List<bool> holds)
    {
        var intervals = new List<Interval>();
        for (int start = 0; start < holds.Count; start++)
        {
            if (!holds[start])
                continue;
            int end = start;
            while (end + 1 < holds.Count && holds[end + 1])
                end++;

            // Even places are stretches, open at the points around them; odd ones are points.
            Expr? lower = start % 2 == 1 ? points[start / 2] : start == 0 ? null : points[start / 2 - 1];
            Expr? upper = end % 2 == 1 ? points[end / 2] : end == holds.Count - 1 ? null : points[end / 2];
            intervals.Add(start == end && start % 2 == 1
                ? Interval.Point(lower!, [])
                : new Interval(lower, start % 2 == 1, upper, end % 2 == 1, []));
            start = end;
        }

        return intervals;
    }

    // An absolute value of a part of the unknown, by the stretches where that part keeps its sign,
    // where it is the part or minus it: abs(x) > x is -x > x for x < 0 and x > x for x > 0, and
    // false at 0. It takes over where the chart can't find the roots: abs(x) = x for every x >= 0.
    private List<Interval>? Unfolded(Expr difference, Comparison comparison)
    {
        if (difference.GetVariables().Any(name => name != variable) || !Continuous(difference) || Innermost(difference) is not { } absolute)
            return null;
        List<Condition> defined = Domain.Conditions(difference, variable, complex: false);

        var points = new List<ChartPoint>();
        if (defined.Count > MaxConditions || SingleRoots(absolute.Argument, 0) is not { } roots || roots.Any(root => !Inserted(points, new(root, false, 0))))
            return null;
        for (int j = 0; j < defined.Count; j++)
        {
            if (SingleRoots(defined[j].Left, defined[j].Right) is not { } ends || ends.Any(end => !Inserted(points, new(end, false, 1L << j))))
                return null;
        }

        if (!RangeEnds(points))
            return null;

        double[] values = [.. points.Select(point => point.Value.Evaluate())];
        var intervals = new List<Interval>();
        for (int i = 0; i <= points.Count; i++)
        {
            Rational? sample = Sample(values, i);
            if (sample is not { } at || (OutOfRange(at.ToDouble()) ? false : Defined(new ChartPoint(new Constant(at), false, 0), defined)) is not bool inside)
                return null;
            if (inside)
            {
                if (SignOf(absolute.Argument.Substitute(variable, new Constant(at)).Simplify(assumptions)) is not int sign)
                    return null;
                Expr part = sign < 0 ? -absolute.Argument : absolute.Argument;
                Expr unfolded = Replaced(difference, absolute, part).Simplify(assumptions, SimplifyMode.Strict);
                if (Absolutes(unfolded) >= Absolutes(difference))
                    return null;
                var stretch = new Interval(i == 0 ? null : points[i - 1].Value, false, i == points.Count ? null : points[i].Value, false, []);
                if (Intervals(unfolded, 0, unfolded, comparison) is not { } solved || Intersected(solved, [stretch]) is not { } there)
                    return null;
                intervals.AddRange(there);
            }

            if (i == points.Count)
                break;
            if ((OutOfRange(values[i]) ? false : HoldsAt(points[i], difference, defined, comparison)) is not bool point)
                return null;
            if (point)
                intervals.Add(Interval.Point(points[i].Value, []));
        }

        return Grouped(intervals);

        static Expr Replaced(Expr e, Expr target, Expr with) =>
            e.Equals(target) ? with : e.Children.Length == 0 ? e : e.MapChildren(child => Replaced(child, target, with));

        static int Absolutes(Expr e) => (e is Abs ? 1 : 0) + e.Children.Sum(Absolutes);
    }

    // An absolute value of the unknown with none inside it.
    private Abs? Innermost(Expr expr)
    {
        foreach (Expr child in expr.Children)
        {
            if (Innermost(child) is { } inner)
                return inner;
        }

        return expr is Abs absolute && absolute.Argument.DependsOn(variable) ? absolute : null;
    }

    // A number in stretch i of those the points split the line into.
    private static Rational? Sample(double[] values, int i) =>
        i == 0 && i == values.Length ? 0
        : i == 0 ? Whole(Math.Floor(values[0] - Math.Max(1, Math.Abs(values[0]))))
        : i == values.Length ? Whole(Math.Ceiling(values[^1] + Math.Max(1, Math.Abs(values[^1]))))
        : Between(values[i - 1], values[i]);

    // Whether the unknown may be the point: null where that isn't known. The conditions of the
    // inner parts come first, so none is taken where its own parts are undefined. Where a condition
    // turns its sides are equal, which its value there, sin(π - asin(1/3)) - 1/3, may not show.
    private bool? Defined(ChartPoint point, List<Condition> defined)
    {
        for (int j = 0; j < defined.Count; j++)
        {
            Condition condition = defined[j];
            bool? met = (point.Ends >> j & 1) != 0
                ? Holds(0, condition.Comparison)
                : Decide(new Condition(condition.Left.Substitute(variable, point.Value), condition.Comparison, condition.Right.Substitute(variable, point.Value)));
            if (met is not true)
                return met;
        }

        return true;
    }

    // Whether the inequality holds at the point: false where it is undefined there, null where
    // that isn't known. The solver keeps the roots in the domain.
    private bool? HoldsAt(ChartPoint point, Expr difference, List<Condition> defined, Comparison comparison) =>
        point.Root ? Holds(0, comparison)
        : Defined(point, defined) is not true and var defines ? defines
        : SignOf(difference.Substitute(variable, point.Value).Simplify(assumptions)) is int sign ? Holds(sign, comparison) : null;

    // Whether expr is continuous wherever it is defined, so that its sign changes only at its roots
    // and where its domain ends: not with floor, ceiling, round or sign, which jump.
    private bool Continuous(Expr expr) => expr switch
    {
        _ when !expr.DependsOn(variable) => true,
        Variable => true,
        Add or Subtract or Multiply or Divide or Power or NthRoot or Min or Max
            or Negate or Abs or Sqrt or Exp or Ln
            or Sin or Cos or Tan or Cot or Sec or Csc or Asin or Acos or Atan
            or Sinh or Cosh or Tanh or Coth or Sech or Csch or Asinh or Acosh or Atanh => expr.Children.All(Continuous),
        _ => false,
    };

    // Solving numerically in a range, its ends are points of the chart, so that a stretch is
    // wholly in it or out of it. Out of it, where the roots aren't known, nothing is a solution.
    private bool RangeEnds(List<ChartPoint> points) =>
        region is not var (low, high)
        || ((double[])[low.Real, high.Real]).All(end => !double.IsFinite(end) || Inserted(points, new(new Constant(end), false, 0)));

    private bool OutOfRange(double value) => region is var (low, high) && (value < low.Real || value > high.Real);

    // The real solutions of left = right, all of them single numbers; null where they aren't, or
    // aren't all found. Numerically, those of polynomials without a formula too, and in a range,
    // those there, the rest found by a scan.
    private List<Expr>? SingleRoots(Expr left, Expr right)
    {
        SolutionSet roots = new Solver(variable, assumptions, complex: false, numeric, region, this).Solve(left, right);
        if (!roots.IsComplete || roots.Solutions.Any(root => root.Index is not null || root.Conditions.Count > 0 || root.Value.GetVariables().Count > 0))
            return null;

        // Every value where it is defined: no root that bounds a stretch.
        return roots.IsEveryValue ? [] : [.. roots.Solutions.Select(root => root.Value)];
    }

    private static bool Holds(int sign, Comparison comparison) => comparison switch
    {
        Comparison.Less => sign < 0,
        Comparison.LessOrEqual => sign <= 0,
        Comparison.Greater => sign > 0,
        Comparison.GreaterOrEqual => sign >= 0,
        Comparison.NotEqual => sign != 0,
        _ => sign == 0,
    };

    private static Rational Whole(double value) => new(new System.Numerics.BigInteger(value));

    // The fraction with the smallest power of 2 below it strictly between a and b, exact as a
    // double too; null where there is none, as for a and b one double apart.
    private static Rational? Between(double a, double b)
    {
        double scale = 1;
        for (int power = 0; power <= 1100 && double.IsFinite(a * scale); power++, scale *= 2)
        {
            double numerator = Math.Floor(a * scale) + 1;
            if (numerator / scale < b)
                return new Rational(new System.Numerics.BigInteger(numerator), System.Numerics.BigInteger.Pow(2, power));
        }

        return null;
    }
}
