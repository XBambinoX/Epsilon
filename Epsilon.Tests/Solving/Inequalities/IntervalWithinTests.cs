using Epsilon.Core;
using Epsilon.Solving;

namespace Epsilon.Tests.Solving;

public class IntervalWithinTests
{
    private static IntervalSet Solved(string inequality, Assumptions? assumptions = null) => Inequality.Parse(inequality).Solve("x", assumptions);

    private static string Within(string inequality, string from, string to) =>
        Solved(inequality).Within(ExprParser.Parse(from), ExprParser.Parse(to)).Print();

    [Theory]
    [InlineData("cos(x) > 0", "0", "10", "[0, π / 2) U (3 * π / 2, 5 * π / 2)")]
    [InlineData("sin(x) >= 0", "0", "2*pi", "[0, π] U {2 * π}")]
    [InlineData("sin(x) > 0", "0", "2*pi", "(0, π)")]
    [InlineData("cos(x) >= 1", "-10", "10", "{-2 * π, 0, 2 * π}")]
    [InlineData("sin(x) != 0", "-7", "7", "[-7, -2 * π) U (-2 * π, -π) U (-π, 0) U (0, π) U (π, 2 * π) U (2 * π, 7]")]
    [InlineData("tan(x) > 1", "-pi", "pi", "(-3 * π / 4, -π / 2) U (π / 4, π / 2)")]
    [InlineData("cos(x) > 0", "1", "3/2", "[1, 3/2]")]
    [InlineData("cos(x) < 0", "1", "3/2", "{}")]
    public void The_intervals_of_a_family_in_the_range_are_listed(string inequality, string from, string to, string expected) =>
        Assert.Equal(expected, Within(inequality, from, to));

    [Theory]
    [InlineData("x^2 < 4", "0", "10", "[0, 2)")]
    [InlineData("x^2 >= 0", "0", "1", "[0, 1]")]
    [InlineData("x >= 1", "0", "1", "{1}")]
    [InlineData("x > 5", "0", "1", "{}")]
    [InlineData("sin(x) > 2", "0", "1", "{}")]
    public void Single_intervals_are_cut_to_the_range(string inequality, string from, string to, string expected) =>
        Assert.Equal(expected, Within(inequality, from, to));

    // 2 * Math.PI is just off 2 * π, too close to tell apart, as for the solutions of equations.
    [Fact]
    public void An_end_too_close_to_one_of_the_range_to_tell_counts_as_at_it()
    {
        Assert.Equal("[0, π] U {2 * π}", Solved("sin(x) >= 0").Within(0, 2 * Math.PI).Print());
        Assert.Equal("(0, π)", Solved("sin(x) > 0").Within(0, 2 * Math.PI).Print());
        Assert.Equal("(-π / 2, 0]", Solved("cos(x) > 0").Within(-Math.PI / 2, 0).Print());
    }

    [Fact]
    public void Too_many_intervals_stay_a_family_with_bounds_on_its_index() =>
        Assert.Equal(
            "[0, π / 2); (-π / 2 + 2 * π * k, π / 2 + 2 * π * k) if k >= 1 and k <= 15915, k in Z",
            Solved("cos(x) > 0").Within(0, 100000).Print());

    [Fact]
    public void Conditions_on_the_parameters_stay() => Assert.Equal("[0, 1] if a > 1", Within("1 < a", "0", "1"));

    [Fact]
    public void What_wasnt_solved_stays_unsolved()
    {
        IntervalSet solutions = Solved("x^5 - x - 1 > 0").Within(0, 1);

        Assert.Equal("...", solutions.Print());
        Assert.Equal("x^5 - x - 1 > 0", Assert.Single(solutions.Unsolved).Print());
    }

    // They order the ends with parameters and keep the sign assumed for the unknown.
    [Fact]
    public void The_assumptions_the_inequality_was_solved_under_still_hold()
    {
        Assert.Equal("[0, 1]", Solved("x + a > 0", Assumptions.None.AssumePositive("a")).Within(0, 1).Print());
        Assert.Equal("(0, π / 2) U (3 * π / 2, 5 * π / 2)", Solved("cos(x) > 0", Assumptions.None.AssumePositive("x")).Within(-10, 10).Print());
    }

    [Fact]
    public void Ends_that_cant_be_ordered_split_into_the_cases_that_order_them()
    {
        Assert.Equal("(-a, 1] if a <= 0 and a > -1; [0, 1] if a > 0", Within("x + a > 0", "0", "1"));
        Assert.Equal("[0, sqrt(a)) if a > 0 and a <= 1; [0, 1] if a > 1", Within("x^2 < a", "0", "1"));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 0)]
    public void The_lower_end_comes_first(int from, int to) =>
        Assert.Throws<ArgumentException>(() => Solved("cos(x) > 0").Within(from, to));

    [Fact]
    public void An_end_is_a_number()
    {
        Assert.Throws<ArgumentException>(() => Solved("cos(x) > 0").Within(0, new Variable("a")));
        Assert.Throws<ArgumentNullException>(() => Solved("cos(x) > 0").Within(null!, 1));
        Assert.Throws<ArgumentNullException>(() => Solved("cos(x) > 0").Within(0, null!));
    }

    // Every listed set agrees with the inequality in the range, at points all over it.
    [Theory]
    [InlineData("cos(x) > 0")]
    [InlineData("sin(x) <= 1/2")]
    [InlineData("tan(x) > 1")]
    [InlineData("sin(x) != 0")]
    [InlineData("cos(x) >= 1")]
    [InlineData("sin(x)*cos(x/3) > 0")]
    [InlineData("x^2 - 2 < 0")]
    public void The_intervals_are_where_the_inequality_holds_in_the_range(string text)
    {
        Inequality inequality = Inequality.Parse(text);
        IntervalSet solutions = inequality.Solve("x").Within(-5, 12);
        Assert.True(solutions.IsComplete);
        Assert.All(solutions.Intervals, interval => Assert.Null(interval.Index));

        for (double x = -7.003; x <= 14; x += 0.01)
            Assert.True((x >= -5 && x <= 12 && Membership.Holds(inequality, x)) == Membership.Contains(solutions, x), $"{text} at x = {x}");
    }
}
