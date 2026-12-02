using Epsilon.Core;
using Epsilon.Solving;

namespace Epsilon.Tests.Solving;

public class PeriodicInequalityTests
{
    private static IntervalSet Solved(string inequality, Assumptions? assumptions = null) => Inequality.Parse(inequality).Solve("x", assumptions);

    private static string Printed(string inequality, Assumptions? assumptions = null) => Solved(inequality, assumptions).Print();

    // Each family is written with its middle at k = 0 in (-period / 2, period / 2], as in textbooks.
    [Theory]
    [InlineData("cos(x) > 0", "(-π / 2 + 2 * π * k, π / 2 + 2 * π * k), k in Z")]
    [InlineData("cos(x) < 1/2", "(π / 3 + 2 * π * k, 5 * π / 3 + 2 * π * k), k in Z")]
    [InlineData("sin(x) <= 1/2", "[-7 * π / 6 + 2 * π * k, π / 6 + 2 * π * k], k in Z")]
    [InlineData("sin(x) < 0", "(-π + 2 * π * k, 2 * π * k), k in Z")]
    [InlineData("sin(x) >= 0", "[2 * π * k, π + 2 * π * k], k in Z")]
    [InlineData("sin(x) > 1/3", "(asin(1/3) + 2 * π * k, π - asin(1/3) + 2 * π * k), k in Z")]
    [InlineData("tan(x) > 1", "(π / 4 + π * k, π / 2 + π * k), k in Z")]
    [InlineData("cot(x) > 0", "(π * k, π / 2 + π * k), k in Z")]
    [InlineData("sin(x)/cos(x) > 1", "(π / 4 + π * k, π / 2 + π * k), k in Z")]
    [InlineData("cos(x) - 1 < 0", "(2 * π * k, 2 * π + 2 * π * k), k in Z")]
    public void Trigonometric_functions_give_a_family_of_intervals(string inequality, string expected)
    {
        IntervalSet solutions = Solved(inequality);

        Assert.Equal(expected, solutions.Print());
        Assert.True(solutions.IsComplete);
    }

    // A point where the function only touches the bound is a family of points.
    [Theory]
    [InlineData("cos(x) >= 1", "{2 * π * k}, k in Z")]
    [InlineData("cos(x) <= -1", "{π + 2 * π * k}, k in Z")]
    [InlineData("sin(x)^2 <= 0", "{π * k}, k in Z")]
    [InlineData("abs(sin(2x)) <= 0", "{π * k / 2}, k in Z")]
    public void Points_where_it_only_touches(string inequality, string expected)
    {
        IntervalSet solutions = Solved(inequality);

        Assert.Equal(expected, solutions.Print());
        Assert.True(Assert.Single(solutions.Intervals).IsPoint);
    }

    [Theory]
    [InlineData("sin(x) >= -1", "(-inf, inf)")]
    [InlineData("sin(x)^2 >= 0", "(-inf, inf)")]
    [InlineData("sin(x) > 1", "{}")]
    [InlineData("cos(x)^2 < 0", "{}")]
    [InlineData("tan(x)^2 >= 0", "(-π / 2 + π * k, π / 2 + π * k), k in Z")]
    public void Every_value_where_it_is_defined_or_none(string inequality, string expected) => Assert.Equal(expected, Printed(inequality));

    // Families a shorter period apart are one, as for equations: sin(x)^2 repeats every π.
    [Theory]
    [InlineData("sin(x)^2 < 1/4", "(-π / 6 + π * k, π / 6 + π * k), k in Z")]
    [InlineData("abs(sin(x)) < 1/2", "(-π / 6 + π * k, π / 6 + π * k), k in Z")]
    [InlineData("cos(x)^2 >= 1/2", "[-π / 4 + π * k, π / 4 + π * k], k in Z")]
    [InlineData("tan(x)^2 < 3", "(-π / 3 + π * k, π / 3 + π * k), k in Z")]
    [InlineData("sin(x) != 0", "(π * k, π + π * k), k in Z")]
    [InlineData("tan(x) != 0", "(π * k / 2, π / 2 + π * k / 2), k in Z")]
    public void Families_that_make_one_merge(string inequality, string expected) => Assert.Equal(expected, Printed(inequality));

    [Theory]
    [InlineData("sin(2x) > 0", "(π * k, π / 2 + π * k), k in Z")]
    [InlineData("cos(3x) >= 1/2", "[-π / 9 + 2 * π * k / 3, π / 9 + 2 * π * k / 3], k in Z")]
    [InlineData("sin(x/2) > 0", "(4 * π * k, 2 * π + 4 * π * k), k in Z")]
    [InlineData("sin(pi*x) > 0", "(2k, 1 + 2k), k in Z")]
    [InlineData("sin(2*pi*x) > 0", "(k, 1/2 + k), k in Z")]
    [InlineData("cos(2*pi*x) >= 0", "[-1/4 + k, 1/4 + k], k in Z")]
    [InlineData("sin(x - 1) > 0", "(1 + 2 * π * k, 1 + π + 2 * π * k), k in Z")]
    [InlineData("sin(64x) > 0", "(π * k / 32, π / 64 + π * k / 32), k in Z")]
    [InlineData("sin(x)*sin(x + 1) > 0", "(π * k, π - 1 + π * k), k in Z")]
    [InlineData("sin(x)*cos(x/3) > 0", "(-3 * π / 2 + 3 * π * k, -π + 3 * π * k) U (3 * π * k, π + 3 * π * k), k in Z")]
    public void Linear_arguments_and_a_common_period(string inequality, string expected) => Assert.Equal(expected, Printed(inequality));

    // Where the inequality is undefined is never in it; an end where a root's condition turns, as
    // π - asin(1/3) for 3sin(x) - 1 >= 0, is known to be in the domain without its value.
    [Theory]
    [InlineData("sqrt(sin(x)) > 1/2", "(asin(1/4) + 2 * π * k, π - asin(1/4) + 2 * π * k), k in Z")]
    [InlineData("sqrt(cos(x)) <= 1", "[-π / 2 + 2 * π * k, π / 2 + 2 * π * k], k in Z")]
    [InlineData("sqrt(3sin(x) - 1) >= 0", "[asin(1/3) + 2 * π * k, π - asin(1/3) + 2 * π * k], k in Z")]
    [InlineData("ln(cos(x)) < 0", "(-π / 2 + 2 * π * k, 2 * π * k) U (2 * π * k, π / 2 + 2 * π * k), k in Z")]
    [InlineData("ln(sin(x)) <= 0", "(2 * π * k, π + 2 * π * k), k in Z")]
    [InlineData("exp(sin(x)) > 1", "(2 * π * k, π + 2 * π * k), k in Z")]
    [InlineData("1/sin(x) > 2", "(2 * π * k, π / 6 + 2 * π * k) U (5 * π / 6 + 2 * π * k, π + 2 * π * k), k in Z")]
    [InlineData("sec(x) >= 2", "(-π / 2 + 2 * π * k, -π / 3 + 2 * π * k] U [π / 3 + 2 * π * k, π / 2 + 2 * π * k), k in Z")]
    [InlineData("2cos(x)^2 - cos(x) - 1 <= 0", "[-2 * π / 3 + 2 * π * k, 2 * π / 3 + 2 * π * k], k in Z")]
    [InlineData("sin(x)*(2cos(x) - 1) > 0", "(-π + 2 * π * k, -π / 3 + 2 * π * k) U (2 * π * k, π / 3 + 2 * π * k), k in Z")]
    [InlineData("cos(x) != 1/2", "(-π / 3 + 2 * π * k, π / 3 + 2 * π * k) U (π / 3 + 2 * π * k, 5 * π / 3 + 2 * π * k), k in Z")]
    public void Layers_around_and_domains(string inequality, string expected) => Assert.Equal(expected, Printed(inequality));

    // The interval across 0 is cut; the rest are the family with its index bounded.
    [Theory]
    [InlineData("cos(x) > 0", "positive", "(0, π / 2); (-π / 2 + 2 * π * k, π / 2 + 2 * π * k) if k >= 1, k in Z")]
    [InlineData("cos(x) > 0", "negative", "(-π / 2, 0); (-π / 2 + 2 * π * k, π / 2 + 2 * π * k) if k <= -1, k in Z")]
    [InlineData("sin(x) > 0", "positive", "(2 * π * k, π + 2 * π * k) if k >= 0, k in Z")]
    [InlineData("cos(x) >= 1", "positive", "{2 * π * k} if k >= 1, k in Z")]
    [InlineData("cos(x) >= 1", "nonnegative", "{2 * π * k} if k >= 0, k in Z")]
    public void A_sign_assumed_for_the_unknown_cuts_the_families(string inequality, string sign, string expected)
    {
        Assumptions assumptions = sign switch
        {
            "positive" => Assumptions.None.AssumePositive("x"),
            "negative" => Assumptions.None.AssumeNegative("x"),
            _ => Assumptions.None.AssumeNonNegative("x"),
        };

        Assert.Equal(expected, Printed(inequality, assumptions));
    }

    [Fact]
    public void A_family_is_its_ends_with_the_index_in_them_and_its_period()
    {
        Interval family = Assert.Single(Solved("cos(x) > 0").Intervals);

        Assert.Equal("k", family.Index);
        Assert.Equal("2 * π", family.Period!.Print());
        Assert.Equal(3 * Math.PI / 2, family.Lower!.Evaluate(("k", 1)), 1e-12);
        Assert.Equal(5 * Math.PI / 2, family.Upper!.Evaluate(("k", 1)), 1e-12);
        Assert.False(family.IsPoint);
        Assert.Empty(family.Conditions);
        Assert.Equal("(-π / 2 + 2 * π * k, π / 2 + 2 * π * k)", family.Print());

        Interval single = Assert.Single(Solved("x > 1").Intervals);
        Assert.Null(single.Period);
        Assert.Null(single.Index);
        Assert.Same(single, single.At(3));
    }

    [Theory]
    [InlineData(0, "(-π / 2, π / 2)")]
    [InlineData(1, "(3 * π / 2, 5 * π / 2)")]
    [InlineData(-2, "(-9 * π / 2, -7 * π / 2)")]
    public void At_gives_one_interval_of_a_family(int index, string expected) =>
        Assert.Equal(expected, Solved("cos(x) > 0").Intervals[0].At(index)!.Print());

    [Fact]
    public void At_an_index_the_conditions_leave_out_there_is_none()
    {
        Interval family = Solved("cos(x) > 0", Assumptions.None.AssumePositive("x")).Intervals[1];

        Assert.Null(family.At(0));
        Assert.Equal("(7 * π / 2, 9 * π / 2)", family.At(2)!.Print());
        Assert.Equal("{0}", Solved("cos(x) >= 1").Intervals[0].At(0)!.Print());
    }

    [Fact]
    public void The_index_is_a_name_the_inequality_doesnt_use() =>
        Assert.Equal("(-π / 2 + 2 * π * n, π / 2 + 2 * π * n), n in Z", Inequality.Parse("cos(k) > 0").Solve("k").Print());

    [Fact]
    public void Latex_names_the_index_at_the_end()
    {
        Assert.Equal("\\left\\{2 \\cdot \\pi \\cdot k\\right\\}, k \\in \\mathbb{Z}", Solved("cos(x) >= 1").ToLatex());
        Assert.EndsWith("\\right), k \\in \\mathbb{Z}", Solved("cos(x) > 0").ToLatex());
    }

    // Not periodic, or with roots the equation solver doesn't find, or with parameters (yet).
    [Theory]
    [InlineData("sin(x) + cos(x) > 0", "cos(x) + sin(x) > 0")]
    [InlineData("x*sin(x) > 0", "x * sin(x) > 0")]
    [InlineData("tan(x) > x", "tan(x) > x")]
    [InlineData("sin(x) + sin(pi*x) > 0", "sin(π * x) + sin(x) > 0")]
    [InlineData("sin(x^2) > 0", "sin(x^2) > 0")]
    [InlineData("sin(x) > a", "sin(x) > a")]
    public void What_isnt_charted_stays_unsolved(string inequality, string unsolved)
    {
        IntervalSet solutions = Solved(inequality);

        Assert.False(solutions.IsComplete);
        Assert.Equal(unsolved, Assert.Single(solutions.Unsolved).Print());
    }

    // Every listed set agrees with the inequality itself at points all over the line.
    [Theory]
    [InlineData("cos(x) > 0")]
    [InlineData("sin(x) <= 1/2")]
    [InlineData("tan(x) > 1")]
    [InlineData("sin(x)^2 < 1/4")]
    [InlineData("sin(x) != 0")]
    [InlineData("tan(x) != 0")]
    [InlineData("cos(3x) >= 1/2")]
    [InlineData("sin(x)*cos(x/3) > 0")]
    [InlineData("sin(x)*sin(x + 1) > 0")]
    [InlineData("sqrt(sin(x)) > 1/2")]
    [InlineData("ln(cos(x)) < 0")]
    [InlineData("1/sin(x) > 2")]
    [InlineData("sec(x) >= 2")]
    [InlineData("sin(x)*(2cos(x) - 1) > 0")]
    [InlineData("2sin(x)^2 + 3sin(x) + 1 > 0")]
    [InlineData("sin(pi*x) > 0")]
    public void The_families_are_where_the_inequality_holds(string text)
    {
        Inequality inequality = Inequality.Parse(text);
        IntervalSet solutions = inequality.Solve("x");
        Assert.True(solutions.IsComplete);

        for (double x = -20.003; x <= 20; x += 0.01)
            Assert.True(Membership.Holds(inequality, x) == Membership.Contains(solutions, x), $"{text} at x = {x}");
    }

    [Fact]
    public void A_cut_family_is_where_the_inequality_holds_and_the_unknown_has_its_sign()
    {
        Inequality inequality = Inequality.Parse("cos(x) > 0");
        IntervalSet positive = inequality.Solve("x", Assumptions.None.AssumePositive("x"));

        for (double x = -20.003; x <= 20; x += 0.01)
            Assert.True((x > 0 && Membership.Holds(inequality, x)) == Membership.Contains(positive, x), $"at x = {x}");
    }
}

internal static class Membership
{
    // False where a side is undefined: the sets leave those points out.
    public static bool Holds(Inequality inequality, double x)
    {
        double left = inequality.Left.Evaluate(("x", x)), right = inequality.Right.Evaluate(("x", x));
        if (!double.IsFinite(left) || !double.IsFinite(right))
            return false;
        return inequality.Comparison switch
        {
            Comparison.Less => left < right,
            Comparison.LessOrEqual => left <= right,
            Comparison.Greater => left > right,
            Comparison.GreaterOrEqual => left >= right,
            _ => left != right,
        };
    }

    // A family by its intervals at the indices near x that its conditions leave.
    public static bool Contains(IntervalSet solutions, double x) =>
        solutions.Intervals.Any(interval => interval.Index is not { } k
            ? Contains(interval, x)
            : Near(interval, x).Any(index => interval.Conditions.All(condition => Holds(condition, (k, index))) && Contains(interval, x, (k, index))));

    private static IEnumerable<int> Near(Interval family, double x)
    {
        double period = family.Period!.Evaluate(), lower = family.Lower!.Evaluate((family.Index!, 0));
        int index = (int)Math.Floor((x - lower) / period);
        return [index - 1, index, index + 1];
    }

    private static bool Holds(Condition condition, (string, double) index)
    {
        double difference = condition.Left.Evaluate(index) - condition.Right.Evaluate(index);
        return condition.Comparison switch
        {
            Comparison.Less => difference < 0,
            Comparison.LessOrEqual => difference <= 0,
            Comparison.Greater => difference > 0,
            Comparison.GreaterOrEqual => difference >= 0,
            Comparison.NotEqual => difference != 0,
            _ => difference == 0,
        };
    }

    private static bool Contains(Interval interval, double x, params (string, double)[] index) =>
        (interval.Lower is null || (interval.IncludesLower ? x >= interval.Lower.Evaluate(index) : x > interval.Lower.Evaluate(index)))
        && (interval.Upper is null || (interval.IncludesUpper ? x <= interval.Upper.Evaluate(index) : x < interval.Upper.Evaluate(index)));
}
