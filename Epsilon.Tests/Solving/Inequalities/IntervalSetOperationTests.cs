using Epsilon.Core;
using Epsilon.Solving;

namespace Epsilon.Tests.Solving;

public class IntervalSetOperationTests
{
    private static IntervalSet Solved(string inequality) => Inequality.Parse(inequality).Solve("x");

    private static string Intersected(string first, string second, Assumptions? assumptions = null) =>
        Solved(first).Intersect(Solved(second), assumptions).Print();

    private static string United(string first, string second, Assumptions? assumptions = null) =>
        Solved(first).Union(Solved(second), assumptions).Print();

    [Theory]
    [InlineData("x^2 < 4", "x > 1", "(1, 2)")]
    [InlineData("x^2 > 1", "x < 3", "(-inf, -1) U (1, 3)")]
    [InlineData("x^2 >= 1", "x^2 <= 4", "[-2, -1] U [1, 2]")]
    [InlineData("x^2 - 2 < 0", "x > 1", "(1, sqrt(2))")]
    [InlineData("x != 0", "x^2 <= 1", "[-1, 0) U (0, 1]")]
    [InlineData("(x - 1)/(x + 2) >= 0", "x^2 < 9", "(-3, -2) U [1, 3)")]
    [InlineData("x^2*(x - 1) >= 0", "x <= 0", "{0}")]
    [InlineData("x^2*(x^2 - 1)^2 <= 0", "x >= 0", "{0, 1}")]
    [InlineData("x <= 1", "x >= 1", "{1}")]
    [InlineData("x < 1", "x >= 1", "{}")]
    [InlineData("x < 1", "x > 1", "{}")]
    [InlineData("x^2 < 0", "x > 1", "{}")]
    [InlineData("x + 1 > x", "x^2 > 1", "(-inf, -1) U (1, inf)")]
    public void The_values_in_both(string first, string second, string expected)
    {
        Assert.Equal(expected, Intersected(first, second));
        Assert.Equal(expected, Intersected(second, first));
        Assert.True(Solved(first).Intersect(Solved(second)).IsComplete);
    }

    [Theory]
    [InlineData("x < -1", "x > 1", "(-inf, -1) U (1, inf)")]
    [InlineData("x <= 1", "x >= 1", "(-inf, inf)")]
    [InlineData("x < 1", "x > 1", "(-inf, 1) U (1, inf)")]
    [InlineData("x < 1", "x <= 1", "(-inf, 1]")]
    [InlineData("x < 0", "x^2 <= 1", "(-inf, 1]")]
    [InlineData("x < 0", "x^2 <= 0", "(-inf, 0]")]
    [InlineData("x^2 < 1", "x^2*(x^2 - 1)^2 <= 0", "[-1, 1]")]
    [InlineData("x^2 > 4", "x^2 < 1", "(-inf, -2) U (-1, 1) U (2, inf)")]
    [InlineData("x^2 >= 4", "x^2*(x^2 - 1)^2 <= 0", "(-inf, -2] U {-1, 0, 1} U [2, inf)")]
    [InlineData("x^2 - 5x + 6 <= 0", "x^2 - 9x + 20 <= 0", "[2, 3] U [4, 5]")]
    [InlineData("x^2 - 5x + 6 <= 0", "x^2 - 7x + 12 <= 0", "[2, 4]")]
    [InlineData("x^2 - 5x + 6 < 0", "x^2 - 7x + 12 < 0", "(2, 3) U (3, 4)")]
    [InlineData("x^2 < 0", "x > 1", "(1, inf)")]
    [InlineData("x^2 < 0", "x^2 < 0", "{}")]
    public void The_values_in_either(string first, string second, string expected)
    {
        Assert.Equal(expected, United(first, second));
        Assert.Equal(expected, United(second, first));
    }

    [Fact]
    public void Every_value_or_none()
    {
        Assert.True(Solved("x <= 1").Union(Solved("x >= 1")).IsEveryValue);
        Assert.True(Solved("x < 1").Intersect(Solved("x > 1")).IsEmpty);
        Assert.True(Solved("x^2 >= 0").Intersect(Solved("x^2 + 1 > 0")).IsEveryValue);
    }

    [Fact]
    public void A_point_joined_to_an_interval_becomes_its_end()
    {
        Interval interval = Assert.Single(Solved("x < 0").Union(Solved("x^2 <= 0")).Intervals);

        Assert.False(interval.IsPoint);
        Assert.Null(interval.Lower);
        Assert.Equal("0", interval.Upper!.Print());
        Assert.True(interval.IncludesUpper);
    }

    // What one set leaves unsolved stays unsolved, unless the other set decides it alone.
    [Fact]
    public void Unsolved_parts()
    {
        IntervalSet unsolved = Solved("x^5 - x - 1 > 0");

        IntervalSet both = unsolved.Intersect(Solved("x < 0"));
        Assert.False(both.IsComplete);
        Assert.Empty(both.Intervals);
        Assert.Equal("x^5 - x - 1 > 0", Assert.Single(both.Unsolved).Print());

        IntervalSet either = Solved("x < 0").Union(unsolved);
        Assert.False(either.IsComplete);
        Assert.Equal("(-inf, 0) U ...", either.Print());

        Assert.True(Solved("x^2 < 0").Intersect(unsolved).IsEmpty);
        Assert.True(unsolved.Intersect(Solved("x^2 < 0")).IsEmpty);
        Assert.True(Solved("x^2 >= 0").Union(unsolved).IsEveryValue);
        Assert.Single(unsolved.Intersect(unsolved).Unsolved);
    }

    [Fact]
    public void Ends_with_parameters_are_ordered_by_assumptions()
    {
        Assumptions positive = Assumptions.None.AssumePositive("a");

        Assert.Equal("(-a, 1)", Intersected("x + a > 0", "x < 1", positive));
        Assert.Equal("(-a, inf)", United("x + a > 0", "x > 0", positive));
        Assert.Equal("(0, inf)", Intersected("x + a > 0", "x > 0", positive));
    }

    // Without them, two ends that can't be ordered split the values into the cases that order them,
    // where ends that come together leave the same values in one of them: [a, b] is {a} at a = b.
    [Theory]
    [InlineData("x + a > 0", "x < 1", "(-a, 1) if a > -1")]
    [InlineData("x > a", "x < b", "(a, b) if a < b")]
    [InlineData("x >= a", "x <= b", "[a, b] if a <= b")]
    [InlineData("x > a", "x >= 0", "(a, inf) if a >= 0; [0, inf) if a < 0")]
    [InlineData("x^2 < a", "x > b", "(-sqrt(a), sqrt(a)) if a >= 0 and b <= -sqrt(a); (b, sqrt(a)) if a >= 0 and b > -sqrt(a) and b < sqrt(a)")]
    public void Ends_that_cant_be_ordered_split_into_the_cases_that_order_them(string first, string second, string expected)
    {
        IntervalSet both = Solved(first).Intersect(Solved(second));

        Assert.True(both.IsComplete);
        Assert.Equal(expected, both.Print());
    }

    // A union is the intervals themselves, whether or not they overlap.
    [Fact]
    public void A_union_with_ends_that_cant_be_ordered()
    {
        IntervalSet either = Solved("x + a > 0").Union(Solved("x < 1"));

        Assert.True(either.IsComplete);
        Assert.Equal("(-a, inf) U (-inf, 1)", either.Print());
    }

    [Fact]
    public void Conditions_on_the_parameters()
    {
        Assert.Equal("(0, inf) if a > 1", Intersected("1 < a", "x > 0"));
        Assert.Equal("{}", Intersected("1 < a", "a < 0"));
        Assert.True(Solved("1 < a").Intersect(Solved("a < 0")).IsEmpty);
        Assert.Equal("(-inf, inf) if a > 1 and a < 2", Intersected("1 < a", "a < 2"));
        Assert.Equal("(-inf, inf) if a > 1", Intersected("1 < a", "a > 0"));

        // Different conditions aren't joined; an unconditional (-inf, inf) takes in everything.
        Assert.Equal("(-inf, inf) if a > 1; (-inf, inf) if a < 0", United("1 < a", "a < 0"));
        Assert.Equal("(-inf, inf)", United("1 < a", "x^2 >= 0"));
        Assert.Equal("{}", Intersected("1 < a", "x^2 < 0"));
    }

    // A family in a single interval is the intervals wholly in it, as the family with its index
    // bounded or one by one where the interval is bounded, and the parts across its ends.
    [Theory]
    [InlineData("cos(x) > 0", "x^2 < 10", "(-π / 2, π / 2)")]
    [InlineData("cos(x) > 0", "x^2 < 100", "(-5 * π / 2, -3 * π / 2) U (-π / 2, π / 2) U (3 * π / 2, 5 * π / 2)")]
    [InlineData("cos(x) >= 1", "x^2 < 50", "{-2 * π, 0, 2 * π}")]
    [InlineData("sin(x) != 0", "x^2 <= 49", "[-7, -2 * π) U (-2 * π, -π) U (-π, 0) U (0, π) U (π, 2 * π) U (2 * π, 7]")]
    [InlineData("cos(x) > 0", "x > 1", "(1, π / 2); (-π / 2 + 2 * π * k, π / 2 + 2 * π * k) if k >= 1, k in Z")]
    [InlineData("cos(x) > 0", "x <= pi/2", "(-π / 2 + 2 * π * k, π / 2 + 2 * π * k) if k <= 0, k in Z")]
    [InlineData("sin(x) >= 0", "x >= 0", "[2 * π * k, π + 2 * π * k] if k >= 0, k in Z")]
    [InlineData("sin(x) >= 0", "x > 0", "(0, π]; [2 * π * k, π + 2 * π * k] if k >= 1, k in Z")]
    [InlineData("sin(x) > 0", "x < 0", "(2 * π * k, π + 2 * π * k) if k <= -1, k in Z")]
    [InlineData("cos(x) > 0", "x^2 >= 0", "(-π / 2 + 2 * π * k, π / 2 + 2 * π * k), k in Z")]
    [InlineData("sin(x) > 0", "x^2 < 0", "{}")]
    public void A_family_and_an_interval(string family, string single, string expected)
    {
        Assert.Equal(expected, Intersected(family, single));
        Assert.Equal(expected, Intersected(single, family));
    }

    // Over a common period, as one family or a few.
    [Theory]
    [InlineData("cos(x) > 0", "sin(x) > 0", "(2 * π * k, π / 2 + 2 * π * k), k in Z")]
    [InlineData("cos(x) > 0", "cos(x) >= 1", "{2 * π * k}, k in Z")]
    [InlineData("sin(x) >= 0", "sin(x) <= 0", "{π * k}, k in Z")]
    [InlineData("sin(x) > 0", "sin(x) < 0", "{}")]
    [InlineData("tan(x) > 1", "sin(x) > 0", "(π / 4 + 2 * π * k, π / 2 + 2 * π * k), k in Z")]
    [InlineData("cos(3x) > 0", "sin(2x) > 0", "(-5 * π / 6 + 2 * π * k, -π / 2 + 2 * π * k) U (2 * π * k, π / 6 + 2 * π * k), k in Z")]
    public void The_values_in_two_families(string first, string second, string expected)
    {
        Assert.Equal(expected, Intersected(first, second));
        Assert.Equal(expected, Intersected(second, first));
    }

    [Theory]
    [InlineData("cos(x) > 0", "cos(x) <= 0", "(-inf, inf)")]
    [InlineData("sin(x) > 0", "sin(x) < 0", "(π * k, π + π * k), k in Z")]
    [InlineData("cos(x) > 0", "sin(x) > 0", "(-π / 2 + 2 * π * k, π + 2 * π * k), k in Z")]
    [InlineData("sin(x) >= 0", "cos(x) >= 1", "[2 * π * k, π + 2 * π * k], k in Z")]
    [InlineData("cos(x) >= 1", "cos(x) <= -1", "{π * k}, k in Z")]
    [InlineData("cos(3x) > 0", "sin(2x) > 0", "(-π + 2 * π * k, -π / 2 + 2 * π * k) U (-π / 6 + 2 * π * k, π / 2 + 2 * π * k) U (π / 2 + 2 * π * k, 5 * π / 6 + 2 * π * k), k in Z")]
    [InlineData("cos(x) > 0", "x > 0", "(0, inf) U (-π / 2 + 2 * π * k, π / 2 + 2 * π * k), k in Z")]
    [InlineData("cos(x) > 0", "x^2 >= 0", "(-inf, inf)")]
    public void Families_in_either(string first, string second, string expected)
    {
        Assert.Equal(expected, United(first, second));
        Assert.Equal(expected, United(second, first));
    }

    [Fact]
    public void A_family_with_its_index_bounded()
    {
        IntervalSet positive = Inequality.Parse("cos(x) > 0").Solve("x", Assumptions.None.AssumePositive("x"));

        Assert.Equal("(0, π / 2) U (3 * π / 2, 5 * π / 2)", positive.Intersect(Solved("x < 10")).Print());
        Assert.Equal("(0, π / 2); (2 * π * k, π / 2 + 2 * π * k) if k >= 1, k in Z", positive.Intersect(Solved("sin(x) > 0")).Print());
        Assert.Equal(positive.Print(), positive.Intersect(positive).Print());
        Assert.Equal(positive.Print(), positive.Union(positive).Print());
    }

    // Where a family and an interval can't be ordered, or two families have no common period,
    // the family's bounds are one periodic condition: cos(x) > 0 for (-π / 2 + 2 * π * k, π / 2 + 2 * π * k).
    [Fact]
    public void A_family_that_cant_be_ordered_is_a_periodic_condition()
    {
        IntervalSet withParameter = Solved("cos(x) > 0").Intersect(Solved("x > a"));
        Assert.Equal("...", withParameter.Print());
        Assert.Equal(["cos(x) > 0", "x > a"], withParameter.Unsolved.Select(condition => condition.Print()));

        IntervalSet incommensurable = Solved("sin(x) > 0").Intersect(Solved("sin(pi*x) > 0"));
        Assert.False(incommensurable.IsComplete);
        Assert.Equal(["cos(x - π / 2) > 0", "cos(π * (x - 1/2)) > 0"], incommensurable.Unsolved.Select(condition => condition.Print()));
        Assert.Equal("cos(x + π / 2) >= -1/2", Solved("sin(x) <= 1/2").Intersect(Solved("x > a")).Unsolved[0].Print());
    }

    [Fact]
    public void Latex()
    {
        Assert.Equal("\\left(1, 2\\right)", Solved("x^2 < 4").Intersect(Solved("x > 1")).ToLatex());
        Assert.Equal("\\left(-\\infty, 1\\right]", Solved("x < 0").Union(Solved("x^2 <= 1")).ToLatex());
    }

    [Fact]
    public void Both_sets_are_of_one_unknown()
    {
        IntervalSet x = Solved("x > 0"), t = Inequality.Parse("t > 0").Solve("t");

        Assert.Equal(
            "Both sets must be of one unknown, but this one is of x and the other of t. (Parameter 'other')",
            Assert.Throws<ArgumentException>(() => x.Intersect(t)).Message);
        Assert.Throws<ArgumentException>(() => x.Union(t));
        Assert.Throws<ArgumentNullException>(() => x.Intersect(null!));
        Assert.Throws<ArgumentNullException>(() => x.Union(null!));
        Assert.Equal("t", t.Union(t).Variable);
    }

    // Every listed set agrees with both inequalities at points all over the line.
    [Theory]
    [InlineData("x^3 - 6x^2 + 11x - 6 >= 0", "x^2 < 5")]
    [InlineData("(x^2 - 4)*(x + 1)^2 < 0", "x != 0")]
    [InlineData("(x^2 - 2)/(x^3 - x) <= 0", "x^4 - 10x^2 + 9 > 0")]
    [InlineData("x^2*(x - 5)^3/(x + 4)^2 < 0", "(3x - 1)/(x^2 + x + 1) >= x")]
    [InlineData("x^2*(x^2 - 1)^2 <= 0", "x^2 - 1 >= 0")]
    [InlineData("x^2 - 5x + 6 <= 0", "x^2 - 7x + 12 <= 0")]
    [InlineData("cos(x) > 0", "x^2 < 30")]
    [InlineData("sin(x) >= 0", "x > 1")]
    [InlineData("cos(x) > 0", "sin(x) > 0")]
    [InlineData("cos(3x) > 0", "sin(2x) > 0")]
    [InlineData("tan(x) > 1", "sin(x) <= 1/2")]
    [InlineData("cos(x) >= 1", "sin(x)^2 < 1/4")]
    public void The_operations_agree_with_the_inequalities(string first, string second)
    {
        Inequality a = Inequality.Parse(first), b = Inequality.Parse(second);
        IntervalSet both = a.Solve("x").Intersect(b.Solve("x")), either = a.Solve("x").Union(b.Solve("x"));
        Assert.True(both.IsComplete && either.IsComplete);

        // The ends that are rational numbers, exact as doubles too, and points all over the line.
        IEnumerable<double> ends = new[] { a.Solve("x"), b.Solve("x") }.SelectMany(set => set.Intervals)
            .SelectMany(interval => new[] { interval.Lower, interval.Upper }).OfType<Constant>().Select(end => end.Evaluate());
        foreach (double x in ends.Concat(Enumerable.Range(0, 1401).Select(i => -7.003 + i * 0.01)))
        {
            bool inA = Membership.Holds(a, x), inB = Membership.Holds(b, x);
            Assert.True((inA && inB) == Membership.Contains(both, x), $"{first} and {second} at x = {x}");
            Assert.True((inA || inB) == Membership.Contains(either, x), $"{first} or {second} at x = {x}");
        }
    }
}
