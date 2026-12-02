using Epsilon.Core;
using Epsilon.Solving;

namespace Epsilon.Tests.Solving;

public class FunctionInequalityTests
{
    private static IntervalSet Solved(string inequality) => Inequality.Parse(inequality).Solve("x");

    private static string Printed(string inequality) => Solved(inequality).Print();

    // Where the inequality is undefined is never in it: the domain ends are points of the chart too,
    // in it as their condition says, which the value there, as 1e-16 for 2cos(2 * π / 9), may not.
    [Theory]
    [InlineData("sqrt(x) < 2", "[0, 4)")]
    [InlineData("sqrt(x) > -1", "[0, inf)")]
    [InlineData("sqrt(x) >= 0", "[0, inf)")]
    [InlineData("sqrt(x) <= 0", "{0}")]
    [InlineData("sqrt(x) < 0", "{}")]
    [InlineData("sqrt(x + 2) > x", "[-2, 2)")]
    [InlineData("sqrt(x) != 1", "[0, 1) U (1, inf)")]
    [InlineData("1/sqrt(x) > 1", "(0, 1)")]
    [InlineData("sqrt(1 - x^2) >= 0", "[-1, 1]")]
    [InlineData("sqrt(x^2 - 1) < 1", "(-sqrt(2), -1] U [1, sqrt(2))")]
    [InlineData("sqrt(x - 1) + sqrt(3 - x) > 1", "[1, 3]")]
    [InlineData("x^(1/3) > 1", "(1, inf)")]
    [InlineData("nthroot(x, 3) > -1", "(-1, inf)")]
    [InlineData("sqrt(x^3 - 3x + 1) + 1 > 0", "[2cos(10 * π / 9), 2cos(4 * π / 9)] U [2cos(2 * π / 9), inf)")]
    public void Roots(string inequality, string expected)
    {
        IntervalSet solutions = Solved(inequality);

        Assert.Equal(expected, solutions.Print());
        Assert.True(solutions.IsComplete);
    }

    [Theory]
    [InlineData("ln(x) < 1", "(0, e)")]
    [InlineData("ln(x) >= 0", "[1, inf)")]
    [InlineData("ln(x^2 - 1) > 0", "(-inf, -sqrt(2)) U (sqrt(2), inf)")]
    [InlineData("ln(1/x - 1) > 0", "(0, 1/2)")]
    [InlineData("exp(x) > 2", "(ln(2), inf)")]
    [InlineData("exp(x) > 0", "(-inf, inf)")]
    [InlineData("exp(-x^2) < 1", "(-inf, 0) U (0, inf)")]
    [InlineData("2^x < 8", "(-inf, 3)")]
    [InlineData("x*exp(x) > 0", "(0, inf)")]
    [InlineData("x*ln(x) <= 0", "(0, 1]")]
    public void Exponentials_and_logarithms(string inequality, string expected)
    {
        Assert.Equal(expected, Printed(inequality));
    }

    [Theory]
    [InlineData("abs(x - 1) < 2", "(-1, 3)")]
    [InlineData("abs(x) >= 1", "(-inf, -1] U [1, inf)")]
    [InlineData("abs(x^2 - 4) <= 0", "{-2, 2}")]
    [InlineData("abs(x) > x", "(-inf, 0)")]
    [InlineData("abs(x - 1) > abs(x + 1)", "(-inf, 0)")]
    [InlineData("abs(x^2 - 1) < 3", "(-2, 2)")]
    public void Absolute_values(string inequality, string expected)
    {
        Assert.Equal(expected, Printed(inequality));
    }

    // Where the equation holds on a whole stretch, as abs(x) = x for x >= 0, the absolute values
    // are taken off on the stretches where their insides keep a sign.
    [Theory]
    [InlineData("abs(x) >= x", "(-inf, inf)")]
    [InlineData("abs(x) <= x", "[0, inf)")]
    [InlineData("abs(x) != x", "(-inf, 0)")]
    [InlineData("abs(x - 1) + abs(x + 1) <= 2", "[-1, 1]")]
    [InlineData("abs(x - 1) + abs(x + 1) > 2", "(-inf, -1) U (1, inf)")]
    [InlineData("abs(x - 1) + abs(x + 1) < 4", "(-2, 2)")]
    [InlineData("abs(abs(x) - 1) < 1/2", "(-3/2, -1/2) U (1/2, 3/2)")]
    [InlineData("abs(x^2 - 1) > x^2 - 1", "(-1, 1)")]
    [InlineData("x*abs(x) > 1", "(1, inf)")]
    [InlineData("abs(x) + abs(x - 2) >= 2", "(-inf, inf)")]
    public void Absolute_values_by_the_sign_of_their_insides(string inequality, string expected)
    {
        IntervalSet solutions = Solved(inequality);

        Assert.Equal(expected, solutions.Print());
        Assert.True(solutions.IsComplete);
    }

    [Theory]
    [InlineData("asin(x) > 0", "(0, 1]")]
    [InlineData("acos(x) <= pi/2", "[0, 1]")]
    [InlineData("atan(x) > 1", "(tan(1), inf)")]
    [InlineData("acosh(x) < 1", "[1, cosh(1))")]
    [InlineData("atanh(x) > 0", "(0, 1)")]
    [InlineData("sinh(x) <= 1", "(-inf, asinh(1)]")]
    [InlineData("sin(x) + 2 > 0", "(-inf, inf)")]
    [InlineData("sin(x) > 2", "{}")]
    public void Inverse_and_bounded_functions(string inequality, string expected)
    {
        Assert.Equal(expected, Printed(inequality));
    }

    // Functions that jump aren't charted; neither are those with roots the solver doesn't find,
    // nor ones with infinitely many roots that aren't periodic.
    [Theory]
    [InlineData("floor(x) > 1")]
    [InlineData("sign(x) > 0")]
    [InlineData("round(x) <= 2")]
    [InlineData("ceiling(x) < 0")]
    [InlineData("exp(x) > x + 2")]
    [InlineData("x * cos(x) > 0")]
    public void What_isnt_charted_stays_unsolved(string inequality)
    {
        IntervalSet solutions = Solved(inequality);

        Assert.False(solutions.IsComplete);
        Assert.Equal(inequality, Assert.Single(solutions.Unsolved).Print());
    }

    [Fact]
    public void A_sign_assumed_for_the_unknown_cuts_the_intervals()
    {
        Assert.Equal("(0, 1/2)", Inequality.Parse("ln(1/x - 1) > 0").Solve("x", Assumptions.None.AssumePositive("x")).Print());
        Assert.Equal("(0, 2)", Inequality.Parse("sqrt(x + 2) > x").Solve("x", Assumptions.None.AssumePositive("x")).Print());
    }

    // Every listed set agrees with the inequality itself at points all over the line.
    [Theory]
    [InlineData("sqrt(x + 2) > x")]
    [InlineData("sqrt(x^2 - 1) < 1")]
    [InlineData("ln(x^2 - 1) > 0")]
    [InlineData("ln(1/x - 1) > 0")]
    [InlineData("x*ln(x) <= 0")]
    [InlineData("abs(x^2 - 1) < 3")]
    [InlineData("abs(x - 1) > abs(x + 1)")]
    [InlineData("1/sqrt(x) > 1")]
    [InlineData("asin(x) > 0")]
    [InlineData("exp(x) - 3 >= 0")]
    [InlineData("abs(x - 1) + abs(x + 1) <= 2")]
    [InlineData("abs(abs(x) - 1) < 1/2")]
    [InlineData("abs(x^2 - 1) > x^2 - 1")]
    [InlineData("x*abs(x) > 1")]
    public void The_intervals_are_where_the_inequality_holds(string text)
    {
        Inequality inequality = Inequality.Parse(text);
        IntervalSet solutions = inequality.Solve("x");
        Assert.True(solutions.IsComplete);

        for (double x = -7.003; x <= 7; x += 0.01)
        {
            double left = inequality.Left.Evaluate(("x", x)), right = inequality.Right.Evaluate(("x", x));
            bool holds = double.IsFinite(left) && double.IsFinite(right) && inequality.Comparison switch
            {
                Comparison.Less => left < right,
                Comparison.LessOrEqual => left <= right,
                Comparison.Greater => left > right,
                _ => left >= right,
            };
            Assert.True(holds == Contains(solutions, x), $"{text} at x = {x}: holds {holds}");
        }
    }

    private static bool Contains(IntervalSet solutions, double x) =>
        solutions.Intervals.Any(interval =>
            (interval.Lower is null || (interval.IncludesLower ? x >= interval.Lower.Evaluate() : x > interval.Lower.Evaluate()))
            && (interval.Upper is null || (interval.IncludesUpper ? x <= interval.Upper.Evaluate() : x < interval.Upper.Evaluate())));
}
