using Epsilon.Core;
using Epsilon.Solving;

namespace Epsilon.Tests.Solving;

public class NumericInequalityTests
{
    private static NumericIntervalSet Solved(string inequality) => Inequality.Parse(inequality).SolveNumerically();

    private static NumericIntervalSet Solved(string inequality, double from, double to) => Inequality.Parse(inequality).SolveNumerically(from, to);

    [Theory]
    [InlineData("x^5 - x - 1 > 0", "(1.1673039782614187, inf)")]
    [InlineData("x^5 - x - 1 <= 0", "(-inf, 1.1673039782614187]")]
    [InlineData("x^2 - 2 < 0", "(-1.4142135623730951, 1.4142135623730951)")]
    [InlineData("x^3 - 2 > 0", "(1.2599210498948732, inf)")]
    [InlineData("x^5 - 3*x + 1 >= 0", "[-1.3887919844072543, 0.3347341419433527] U [1.2146480426984618, inf)")]
    [InlineData("(x^5 - x - 1)/(x - 2) > 0", "(-inf, 1.1673039782614187) U (2, inf)")]
    [InlineData("(x^5 - x - 1)^2 > 0", "(-inf, 1.1673039782614187) U (1.1673039782614187, inf)")]
    [InlineData("(x^5 - x - 1)^2 <= 0", "{1.1673039782614187}")]
    [InlineData("abs(x^3 - x - 1) < 1/2", "(1.1914878839531187, 1.4311271443936893)")]
    [InlineData("sqrt(x) < 2 - x", "[0, 1)")]
    [InlineData("x^2 + 1 > 0", "(-inf, inf)")]
    [InlineData("x^2 + 1 < 0", "{}")]
    [InlineData("x^2 <= 0", "{0}")]
    public void Solutions_on_the_whole_line(string inequality, string expected) =>
        Assert.Equal(expected, Solved(inequality).Print());

    [Theory]
    [InlineData("x - cos(x) > 0", -10, 10, "(0.7390851332151607, 10]")]
    [InlineData("x - cos(x) > 0", double.NegativeInfinity, double.PositiveInfinity, "(0.7390851332151607, inf)")]
    [InlineData("x^5 - x - 1 > 0", 2, 10, "[2, 10]")]
    [InlineData("x^5 - x - 1 > 0", double.NegativeInfinity, 1, "{}")]
    [InlineData("ln(x) > 1/x", 0, 5, "(1.7632228343518968, 5]")]
    [InlineData("exp(x) > x + 2", -5, 5, "[-5, -1.8414056604369606) U (1.1461932206205827, 5]")]
    [InlineData("sin(x) > 0", 0, 10, "(0, 3.141592653589793) U (6.283185307179586, 9.42477796076938)")]
    [InlineData("cos(x) >= 1", -10, 10, "{-6.283185307179586, 0, 6.283185307179586}")]
    [InlineData("tan(x) > 1", 0, 10, "(0.7853981633974483, 1.5707963267948966) U (3.9269908169872414, 4.71238898038469) U (7.0685834705770345, 7.853981633974483)")]
    [InlineData("sqrt(4 - x^2) > x - 1", -3, 3, "[-2, 1.8228756555322954)")]
    [InlineData("1/x > 0", -1, 1, "(0, 1]")]
    public void Solutions_in_a_range(string inequality, double from, double to, string expected) =>
        Assert.Equal(expected, Solved(inequality, from, to).Print());

    // 2 * π is just above 2 * Math.PI, too close to tell from it.
    [Fact]
    public void An_end_at_the_end_of_the_range_is_in_it() =>
        Assert.Equal("[0, 3.141592653589793] U {6.283185307179586}", Solved("sin(x) >= 0", 0, 2 * Math.PI).Print());

    [Fact]
    public void A_family_is_too_many_intervals_to_list_on_the_whole_line()
    {
        NumericIntervalSet set = Solved("sin(x) > 0");

        Assert.False(set.IsComplete);
        Assert.Empty(set.Intervals);
        Assert.Equal("sin(x) > 0", Assert.Single(set.Unsolved).Print());
        Assert.Equal("...", set.Print());
        Assert.Equal("...", Solved("sin(x) > 0", 0, double.PositiveInfinity).Print());
    }

    [Fact]
    public void A_family_in_a_range_is_listed_up_to_a_million_intervals()
    {
        NumericIntervalSet set = Solved("sin(x) > 1/2", 0, 1e6);

        Assert.True(set.IsComplete);
        Assert.Equal(159155, set.Intervals.Count);
        Assert.Equal(Math.PI / 6, set.Intervals[0].Lower);
        Assert.Equal(5 * Math.PI / 6 + 2 * Math.PI * 159154, set.Intervals[^1].Upper, 1e-8);

        NumericIntervalSet more = Solved("sin(x) > 0", 0, 1e7);
        Assert.False(more.IsComplete);
        Assert.Equal("sin(x) > 0", Assert.Single(more.Unsolved).Print());
    }

    [Fact]
    public void What_the_whole_line_leaves_unsolved_is_scanned_for_in_a_range()
    {
        Assert.Equal("...", Solved("x - cos(x) > 0").Print());
        Assert.Equal(
            "(-5.679207796314404, -3.499063819907758) U (0, 3.499063819907758) U (5.679207796314404, 20]",
            Solved("sin(x) + x/10 > 0", -20, 20).Print());
    }

    [Fact]
    public void An_assumption_on_the_sign_leaves_values_out()
    {
        Assumptions positive = Assumptions.None.Assume("t", signing: Signing.Positive);

        Assert.Equal("(0, 1.1673039782614187)", Inequality.Parse("t^5 - t - 1 < 0").SolveNumerically("t", positive).Print());
        Assert.Equal("(0, 1.1673039782614187)", Inequality.Parse("t^5 - t - 1 < 0").SolveNumerically("t", -2, 2, positive).Print());
    }

    [Fact]
    public void Ends_are_the_roots_the_equation_has()
    {
        double root = Equation.Parse("x^7 - 3*x^2 + 1 = 0").SolveNumerically().Values[1];
        NumericIntervalSet set = Solved("x^7 - 3*x^2 + 1 < 0");

        Assert.Equal(root, set.Intervals[1].Lower);
        Assert.False(set.Intervals[1].IncludesLower);
    }

    [Fact]
    public void Wrong_input()
    {
        Assert.Throws<InvalidOperationException>(() => Inequality.Parse("x + y > 0").SolveNumerically());
        Assert.Throws<InvalidOperationException>(() => Inequality.Parse("x + y > 0").SolveNumerically("x"));
        Assert.Throws<InvalidOperationException>(() => Inequality.Parse("a*x > 1").SolveNumerically("x", 0, 1));
        Assert.Throws<ArgumentException>(() => Solved("x > 0", 1, 1));
        Assert.Throws<ArgumentException>(() => Solved("x > 0", 2, 1));
        Assert.Throws<ArgumentException>(() => Solved("x > 0", double.NaN, 1));
        Assert.Throws<ArgumentNullException>(() => Inequality.Parse("x > 0").SolveNumerically(null!));
    }

    [Fact]
    public void The_set_and_its_intervals()
    {
        NumericIntervalSet set = Solved("x^2 - 2 >= 0");

        Assert.Equal("x", set.Variable);
        Assert.True(set.IsComplete);
        Assert.False(set.IsEmpty);
        Assert.False(set.IsEveryValue);
        Assert.True(set.Contains(-2));
        Assert.True(set.Contains(Math.Sqrt(2)));
        Assert.False(set.Contains(0));

        NumericInterval below = set.Intervals[0];
        Assert.Equal(double.NegativeInfinity, below.Lower);
        Assert.False(below.IncludesLower);
        Assert.True(below.IncludesUpper);
        Assert.False(below.IsPoint);
        Assert.Equal("(-inf, -1.4142135623730951]", below.ToString());

        Assert.True(Solved("x^2 + 1 > 0").IsEveryValue);
        Assert.True(Solved("x^2 + 1 < 0").IsEmpty);
        NumericInterval point = Assert.Single(Solved("x^2 <= 0").Intervals);
        Assert.True(point.IsPoint);
        Assert.True(point.Contains(0));
        Assert.Equal("{0}", point.Print());
    }

    [Fact]
    public void Points_next_to_one_another_print_in_one_brace() =>
        Assert.Equal("{-1, 1} U [2, inf)", Solved("(x^2 - 1)^2 * (x - 2) >= 0").ToString());

    // Away from the ends, the set has the values the inequality holds at.
    [Theory]
    [InlineData("x^5 - x - 1 > 0", -3, 3)]
    [InlineData("x^5 - 3*x + 1 <= 0", -3, 3)]
    [InlineData("(x^5 - x - 1)/(x^2 - 2) >= 0", -3, 3)]
    [InlineData("abs(x^3 - x - 1) < 1/2", -3, 3)]
    [InlineData("x - cos(x) > 0", -5, 5)]
    [InlineData("x*sin(x) > 1", 0, 20)]
    [InlineData("sin(x)^2 < 1/4", -7, 7)]
    [InlineData("exp(x) > x + 2", -5, 5)]
    [InlineData("ln(x) > 1/x", 0, 5)]
    [InlineData("sin(1/x) > 0", 0.1, 1)]
    [InlineData("tan(x) >= 1", -5, 5)]
    [InlineData("sqrt(4 - x^2) > x - 1", -3, 3)]
    [InlineData("cos(x) != 0", -7, 7)]
    [InlineData("sin(x) > 1/2", -1e5, 1e5)]
    public void Agrees_with_the_inequality(string text, double from, double to)
    {
        Inequality inequality = Inequality.Parse(text);
        NumericIntervalSet set = inequality.SolveNumerically(from, to);
        Assert.True(set.IsComplete);

        double[] ends = [.. set.Intervals.SelectMany(interval => new[] { interval.Lower, interval.Upper }).Order()];
        for (double x = from; x <= to; x += (to - from) / 997)
        {
            int next = Array.BinarySearch(ends, x - 1e-9);
            if ((next < 0 ? ~next : next) is var i && i < ends.Length && ends[i] <= x + 1e-9)
                continue;
            double left = inequality.Left.Evaluate(("x", x)), right = inequality.Right.Evaluate(("x", x));
            bool holds = double.IsFinite(left) && double.IsFinite(right) && Meets(left - right, inequality.Comparison);
            if (holds != set.Contains(x))
                Assert.Fail($"{text} at {x}: holds {holds}, in {set}");
        }
    }

    private static bool Meets(double difference, Comparison comparison) => comparison switch
    {
        Comparison.Less => difference < 0,
        Comparison.LessOrEqual => difference <= 0,
        Comparison.Greater => difference > 0,
        Comparison.GreaterOrEqual => difference >= 0,
        _ => difference != 0,
    };
}
