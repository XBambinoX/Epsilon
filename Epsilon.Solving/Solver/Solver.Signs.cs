using Epsilon.Core;

namespace Epsilon.Solving;

internal sealed partial class Solver
{
    // A rational function of the unknown compared with 0, by its sign between the points where it
    // is 0 or undefined: a number between two of them shows the sign on the whole stretch. A root
    // where the sign doesn't change, as 0 of x^2, is a point of its own.
    private List<Interval>? Charted(Expr difference, Comparison comparison)
    {
        if (difference.GetVariables().Any(name => name != variable))
            return null;
        var (numerator, denominator) = Together(difference);
        if (Polynomials.Coefficients(numerator, variable, MaxDegree) is null || Polynomials.Coefficients(denominator, variable, MaxDegree) is null)
            return null;
        List<Condition> defined = Domain.Conditions(difference, variable, complex: false);
        if (defined.Any(condition => condition.Comparison != Comparison.NotEqual))
            return null;

        // Without the sign assumed for the unknown, which would leave out roots that bound the
        // stretches the sign is taken on; the intervals are cut to it afterwards.
        var points = new List<(Expr Value, bool Excluded)>();
        if (SingleRoots(difference, 0) is not { } zeros || zeros.Any(zero => !Inserted(points, zero, excluded: false)))
            return null;
        foreach (Condition condition in defined)
        {
            if (SingleRoots(condition.Left, condition.Right) is not { } poles || poles.Any(pole => !Inserted(points, pole, excluded: true)))
                return null;
        }

        // The stretches and the points between them in order: stretch 0, point 0, stretch 1, ...
        double[] values = [.. points.Select(point => point.Value.Evaluate())];
        var holds = new List<bool>();
        for (int i = 0; i <= points.Count; i++)
        {
            Rational? sample = i == 0 && i == points.Count ? 0
                : i == 0 ? Whole(Math.Floor(values[0] - Math.Max(1, Math.Abs(values[0]))))
                : i == points.Count ? Whole(Math.Ceiling(values[^1] + Math.Max(1, Math.Abs(values[^1]))))
                : Between(values[i - 1], values[i]);
            if (sample is not { } at || SignOf(difference.Substitute(variable, new Constant(at)).Simplify(assumptions)) is not int sign)
                return null;
            holds.Add(Holds(sign, comparison));
            if (i < points.Count)
                holds.Add(!points[i].Excluded && Holds(0, comparison));
        }

        var intervals = new List<Interval>();
        for (int start = 0; start < holds.Count; start++)
        {
            if (!holds[start])
                continue;
            int end = start;
            while (end + 1 < holds.Count && holds[end + 1])
                end++;

            // Even places are stretches, open at the points around them; odd ones are points.
            Expr? lower = start % 2 == 1 ? points[start / 2].Value : start == 0 ? null : points[start / 2 - 1].Value;
            Expr? upper = end % 2 == 1 ? points[end / 2].Value : end == holds.Count - 1 ? null : points[end / 2].Value;
            intervals.Add(start == end && start % 2 == 1
                ? Interval.Point(lower!, [])
                : new Interval(lower, start % 2 == 1, upper, end % 2 == 1, []));
            start = end;
        }

        return intervals;
    }

    // The real solutions of left = right, all of them single numbers; null where they aren't, or
    // aren't all found.
    private List<Expr>? SingleRoots(Expr left, Expr right)
    {
        SolutionSet roots = new Solver(variable, assumptions, complex: false, outer: this).Solve(left, right);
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
