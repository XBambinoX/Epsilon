using Epsilon.Core;
using Epsilon.Solving;

namespace Epsilon.Tests.Solving;

public class InequalityTests
{
    private static IntervalSet Solved(string inequality, string variable = "x", Assumptions? assumptions = null) =>
        Inequality.Parse(inequality).Solve(variable, assumptions);

    private static string Printed(string inequality, string variable = "x", Assumptions? assumptions = null) =>
        Solved(inequality, variable, assumptions).Print();

    [Theory]
    [InlineData("x < 2", "(-inf, 2)")]
    [InlineData("x <= 2", "(-inf, 2]")]
    [InlineData("x > 2", "(2, inf)")]
    [InlineData("x >= 2", "[2, inf)")]
    [InlineData("2x - 1 < 3", "(-inf, 2)")]
    [InlineData("-2x + 1 >= 5", "(-inf, -2]")]
    [InlineData("x/3 > 1/2", "(3/2, inf)")]
    [InlineData("(pi - 3)*x <= 1", "(-inf, 1 / (π - 3)]")]
    [InlineData("3 - x < x", "(3/2, inf)")]
    [InlineData("x + a > 0", "(-a, inf)")]
    public void Linear_inequalities_are_rays(string inequality, string expected)
    {
        IntervalSet solutions = Solved(inequality);

        Assert.Equal(expected, solutions.Print());
        Assert.True(solutions.IsComplete);
        Assert.Single(solutions.Intervals);
        Assert.Empty(solutions.Intervals[0].Conditions);
    }

    [Fact]
    public void The_ends_of_an_interval()
    {
        Interval interval = Assert.Single(Solved("2x >= 3").Intervals);

        Assert.Equal("3/2", interval.Lower!.Print());
        Assert.True(interval.IncludesLower);
        Assert.Null(interval.Upper);
        Assert.False(interval.IncludesUpper);
        Assert.False(interval.IsPoint);
    }

    [Fact]
    public void Every_value_or_none()
    {
        Assert.True(Solved("x + 1 > x").IsEveryValue);
        Assert.Equal("(-inf, inf)", Printed("x + 1 > x"));
        Assert.Equal("(-inf, inf)", Printed("1 < 2"));

        Assert.True(Solved("x + 1 < x").IsEmpty);
        Assert.Equal("{}", Printed("x + 1 < x"));
        Assert.Equal("{}", Printed("2 <= 1"));
        Assert.Equal("{}", Printed("x != x"));
    }

    // Without the unknown, 1 < a holds for every x or for none, as a decides.
    [Fact]
    public void An_inequality_without_the_unknown_holds_under_a_condition()
    {
        IntervalSet solutions = Solved("1 < a");

        Assert.True(solutions.IsEveryValue);
        Assert.Equal("(-inf, inf) if a > 1", solutions.Print());
        Assert.Equal(Comparison.Greater, solutions.Intervals[0].Conditions[0].Comparison);
        Assert.Equal("(-inf, inf) if a >= 0", Printed("sqrt(a) >= 0"));
    }

    [Theory]
    [InlineData("x != 2", "(-inf, 2) U (2, inf)")]
    [InlineData("x^2 != 4", "(-inf, -2) U (-2, 2) U (2, inf)")]
    [InlineData("x^2 + 1 != 0", "(-inf, inf)")]
    [InlineData("x != a", "(-inf, a) U (a, inf)")]
    public void Not_equal_leaves_out_the_solutions_of_the_equation(string inequality, string expected)
    {
        Assert.Equal(expected, Printed(inequality));
    }

    // Single points stay points, apart from the intervals: a point next to one prints in braces.
    [Fact]
    public void Points()
    {
        Interval point = Assert.Single(Solved("x <= 0", assumptions: Assumptions.None.AssumeNonNegative("x")).Intervals);

        Assert.True(point.IsPoint);
        Assert.Equal("0", point.Lower!.Print());
        Assert.Equal(point.Lower, point.Upper);
        Assert.True(point.IncludesLower && point.IncludesUpper);
        Assert.Equal("{0}", point.Print());
        Assert.Equal("\\left\\{0\\right\\}", point.ToLatex());
    }

    [Fact]
    public void A_sign_assumed_for_the_unknown_cuts_the_intervals()
    {
        Assert.Equal("(0, 2)", Printed("x < 2", assumptions: Assumptions.None.AssumePositive("x")));
        Assert.Equal("[0, 2]", Printed("x <= 2", assumptions: Assumptions.None.AssumeNonNegative("x")));
        Assert.Equal("{}", Printed("x < -1", assumptions: Assumptions.None.AssumePositive("x")));
        Assert.Equal("(-inf, -2) U (-2, 0)", Printed("x != -2", assumptions: Assumptions.None.AssumeNegative("x")));
        Assert.Equal("(-inf, 0) U (0, 3)", Printed("x < 3", assumptions: Assumptions.None.AssumeNonZero("x")));
    }

    [Fact]
    public void What_isnt_solved_yet_stays_unsolved()
    {
        IntervalSet solutions = Solved("x^5 - x - 1 > 0");

        Assert.False(solutions.IsComplete);
        Assert.False(solutions.IsEmpty);
        Assert.Empty(solutions.Intervals);
        Assert.Equal("x^5 - x - 1 > 0", Assert.Single(solutions.Unsolved).Print());
        Assert.Equal("...", solutions.Print());
    }

    [Fact]
    public void Latex()
    {
        Assert.Equal("\\left(-\\infty, -2\\right) \\cup \\left(-2, 2\\right) \\cup \\left(2, \\infty\\right)", Solved("x^2 != 4").ToLatex());
        Assert.Equal("\\left[\\frac{3}{2}, \\infty\\right)", Solved("2x >= 3").ToLatex());
        Assert.Equal("\\emptyset", Solved("1 > 2").ToLatex());
        Assert.Equal("(-\\infty, \\infty) \\text{ if } a > 1", Solved("1 < a").ToLatex().Replace("\\left", "").Replace("\\right", ""));
    }

    [Fact]
    public void Parse()
    {
        Inequality inequality = Inequality.Parse("x^2 - 1 <= 0");

        Assert.Equal(Comparison.LessOrEqual, inequality.Comparison);
        Assert.Equal("x^2 - 1", inequality.Left.Print());
        Assert.Equal("0", inequality.Right.Print());
        Assert.Equal("x^2 - 1 <= 0", inequality.Print());
        Assert.Equal(Comparison.NotEqual, Inequality.Parse("x != 1").Comparison);
        Assert.Equal(Comparison.Greater, Inequality.Parse("x>1").Comparison);
        Assert.Equal(Comparison.GreaterOrEqual, Inequality.Parse("x>=1").Comparison);
    }

    [Theory]
    [InlineData("x + 1")]
    [InlineData("x = 1")]
    [InlineData("x <= 1 = y")]
    [InlineData("0 < x < 1")]
    [InlineData("x ! 1")]
    [InlineData("x < ")]
    public void Malformed_inequalities_are_refused(string input)
    {
        Assert.Throws<FormatException>(() => Inequality.Parse(input));
    }

    [Theory]
    [InlineData("x < 2 + $", "Unexpected character '$' at position 8.")]
    [InlineData("x <= 2 + $", "Unexpected character '$' at position 9.")]
    [InlineData("0 < x < 1", "An inequality has one comparison, but there is another at position 6.")]
    public void Malformed_inequalities_throw_with_positions_in_the_whole_input(string input, string message)
    {
        Assert.Equal(message, Assert.Throws<FormatException>(() => Inequality.Parse(input)).Message);
    }

    [Fact]
    public void From_a_condition()
    {
        var condition = new Condition(1 - new Variable("x").Pow(2), Comparison.GreaterOrEqual, 0);
        var inequality = new Inequality(condition);

        Assert.Equal(Comparison.GreaterOrEqual, inequality.Comparison);
        Assert.Same(condition.Left, inequality.Left);
        Assert.Equal("(-2, 2)", new Inequality(new Variable("x").Pow(2) < 4).Solve().Print());
        Assert.Throws<ArgumentException>(() => new Inequality(new Condition(new Variable("x"), Comparison.Equal, 1)));
        Assert.Throws<ArgumentException>(() => new Inequality(new Variable("x"), Comparison.Equal, 1));
    }

    [Fact]
    public void The_only_variable_is_the_unknown()
    {
        Assert.Equal("(-inf, 2)", Inequality.Parse("t < 2").Solve().Print());
        Assert.Equal("t", Inequality.Parse("t < 2").Solve().Variable);
        Assert.Throws<InvalidOperationException>(() => Inequality.Parse("x < y").Solve());
    }
}
