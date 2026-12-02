using Epsilon.Core;
using Epsilon.Solving;

namespace Epsilon.Tests.Solving;

public class PolynomialInequalityTests
{
    private static IntervalSet Solved(string inequality, Assumptions? assumptions = null) =>
        Inequality.Parse(inequality).Solve("x", assumptions);

    private static string Printed(string inequality, Assumptions? assumptions = null) => Solved(inequality, assumptions).Print();

    [Theory]
    [InlineData("x^2 - 1 < 0", "(-1, 1)")]
    [InlineData("x^2 - 1 <= 0", "[-1, 1]")]
    [InlineData("x^2 - 1 > 0", "(-inf, -1) U (1, inf)")]
    [InlineData("x^2 - 1 >= 0", "(-inf, -1] U [1, inf)")]
    [InlineData("x^2 - 5x + 6 <= 0", "[2, 3]")]
    [InlineData("x^2 < 2", "(-sqrt(2), sqrt(2))")]
    [InlineData("x^2 + 1 > 0", "(-inf, inf)")]
    [InlineData("x^2 + 1 < 0", "{}")]
    [InlineData("x^3 - x > 0", "(-1, 0) U (1, inf)")]
    [InlineData("x^4 - 5x^2 + 4 < 0", "(-2, -1) U (1, 2)")]
    [InlineData("x*(x - 1)*(x - 2)*(x - 3) >= 0", "(-inf, 0] U [1, 2] U [3, inf)")]
    [InlineData("2x^2 + 3x > 2", "(-inf, -2) U (1/2, inf)")]
    [InlineData("x^2 > x", "(-inf, 0) U (1, inf)")]
    public void Polynomials_change_sign_at_their_roots(string inequality, string expected)
    {
        IntervalSet solutions = Solved(inequality);

        Assert.Equal(expected, solutions.Print());
        Assert.True(solutions.IsComplete);
    }

    // A root of even multiplicity doesn't change the sign: with <= or >= it is a point of its own.
    [Theory]
    [InlineData("x^2 >= 0", "(-inf, inf)")]
    [InlineData("x^2 > 0", "(-inf, 0) U (0, inf)")]
    [InlineData("x^2 <= 0", "{0}")]
    [InlineData("x^2 < 0", "{}")]
    [InlineData("x^2*(x - 1) >= 0", "{0} U [1, inf)")]
    [InlineData("x^2*(x - 1) > 0", "(1, inf)")]
    [InlineData("(x - 1)^2*(x + 2) <= 0", "(-inf, -2] U {1}")]
    [InlineData("x^2*(x^2 - 1)^2 <= 0", "{-1, 0, 1}")]
    [InlineData("-(x - 3)^2 >= 0", "{3}")]
    [InlineData("(x^2 - 2)^2 <= 0", "{-sqrt(2), sqrt(2)}")]
    [InlineData("x^2*(x - 1)^2*(x - 2) <= 0", "(-inf, 2]")]
    [InlineData("(x + 1)^2*(x - 1) < 0", "(-inf, -1) U (-1, 1)")]
    public void Roots_of_even_multiplicity_are_points(string inequality, string expected)
    {
        Assert.Equal(expected, Printed(inequality));
    }

    [Fact]
    public void A_point_is_an_interval_with_one_end()
    {
        IntervalSet solutions = Solved("x^2*(x - 1) >= 0");

        Assert.Equal(2, solutions.Intervals.Count);
        Interval point = solutions.Intervals[0];
        Assert.True(point.IsPoint);
        Assert.Equal("0", point.Lower!.Print());
        Assert.Equal(point.Lower, point.Upper);
        Assert.False(solutions.Intervals[1].IsPoint);
        Assert.Equal("\\left\\{0\\right\\} \\cup \\left[1, \\infty\\right)", solutions.ToLatex());
    }

    // A point where the inequality is undefined is never in it, even where the sign stays.
    [Theory]
    [InlineData("(x - 1)/(x + 2) >= 0", "(-inf, -2) U [1, inf)")]
    [InlineData("(x - 1)/(x + 2) < 0", "(-2, 1)")]
    [InlineData("1/x > 1", "(0, 1)")]
    [InlineData("1/x < 0", "(-inf, 0)")]
    [InlineData("1/x^2 > 0", "(-inf, 0) U (0, inf)")]
    [InlineData("1/x^2 <= 0", "{}")]
    [InlineData("x/x > 0", "(-inf, 0) U (0, inf)")]
    [InlineData("(x^2 - 1)/(x - 1) >= 0", "[-1, 1) U (1, inf)")]
    [InlineData("1/(x - 1) <= 1/(x + 1)", "(-1, 1)")]
    [InlineData("x + 1/x >= 2", "(0, inf)")]
    [InlineData("x^2/(x - 1)^2 <= 0", "{0}")]
    [InlineData("1/x != 1", "(-inf, 0) U (0, 1) U (1, inf)")]
    [InlineData("1/(1/x) > 0", "(0, inf)")]
    [InlineData("(x - 1)/(x - 1) >= 1", "(-inf, 1) U (1, inf)")]
    [InlineData("(x - 1)/(x - 1) > 1", "{}")]
    [InlineData("x^2*(x - 1) != 0", "(-inf, 0) U (0, 1) U (1, inf)")]
    public void Rational_functions_also_change_sign_where_they_are_undefined(string inequality, string expected)
    {
        Assert.Equal(expected, Printed(inequality));
    }

    [Fact]
    public void Irrational_ends()
    {
        Assert.Equal("(-sqrt(π), sqrt(π))", Printed("x^2 < pi"));
        Assert.Equal("(-inf, 1 - sqrt(2)] U [sqrt(2) + 1, inf)", Printed("x^2 - 2x - 1 >= 0"));
        Assert.Equal("[nthroot(2, 3), inf)", Printed("x^3 >= 2"));
    }

    // Three real roots of a cubic, given by cosines, ordered by their values.
    [Fact]
    public void A_cubic_with_three_real_roots()
    {
        IntervalSet solutions = Solved("x^3 - 3x + 1 < 0");

        Assert.Equal(2, solutions.Intervals.Count);
        Assert.Null(solutions.Intervals[0].Lower);
        Assert.Equal(-1.8793852415718169, solutions.Intervals[0].Upper!.Evaluate(), 12);
        Assert.Equal(0.3472963553338607, solutions.Intervals[1].Lower!.Evaluate(), 12);
        Assert.Equal(1.532088886237956, solutions.Intervals[1].Upper!.Evaluate(), 12);
    }

    [Fact]
    public void A_sign_assumed_for_the_unknown_cuts_the_intervals()
    {
        Assumptions positive = Assumptions.None.AssumePositive("x");

        Assert.Equal("(0, 1)", Printed("x^2 - 1 < 0", positive));
        Assert.Equal("(1, inf)", Printed("x^2 - 1 > 0", positive));
        Assert.Equal("(0, 1) U (2, inf)", Printed("(x + 3)*(x - 1)*(x - 2) > 0", positive));
        Assert.Equal("{}", Printed("x^2 <= 0", positive));
        Assert.Equal("{0}", Printed("x^2 <= 0", Assumptions.None.AssumeNonNegative("x")));
    }

    [Fact]
    public void Roots_without_a_formula_leave_it_unsolved()
    {
        IntervalSet solutions = Solved("x^5 - x - 1 > 0");

        Assert.False(solutions.IsComplete);
        Assert.Equal("x^5 - x - 1 > 0", Assert.Single(solutions.Unsolved).Print());
    }

    // Every listed set agrees with the inequality itself at points all over the line.
    [Theory]
    [InlineData("x^3 - 6x^2 + 11x - 6 >= 0")]
    [InlineData("(x^2 - 4)*(x + 1)^2 < 0")]
    [InlineData("(x^2 - 2)/(x^3 - x) <= 0")]
    [InlineData("x^4 - 10x^2 + 9 > 0")]
    [InlineData("(3x - 1)/(x^2 + x + 1) >= x")]
    [InlineData("x^2*(x - 5)^3/(x + 4)^2 < 0")]
    public void The_intervals_are_where_the_inequality_holds(string text)
    {
        Inequality inequality = Inequality.Parse(text);
        IntervalSet solutions = inequality.Solve("x");
        Assert.True(solutions.IsComplete);

        for (double x = -7.03; x <= 7; x += 0.1)
        {
            double left = inequality.Left.Evaluate(("x", x)), right = inequality.Right.Evaluate(("x", x));
            if (!double.IsFinite(left) || !double.IsFinite(right))
                continue;
            bool holds = inequality.Comparison switch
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
