using Epsilon.Core;
using Epsilon.Solving;

namespace Epsilon.Tests.Solving;

public class ParametricInequalityTests
{
    private static IntervalSet Solved(string inequality, string variable = "x", Assumptions? assumptions = null) =>
        Inequality.Parse(inequality).Solve(variable, assumptions);

    private static string Printed(string inequality) => Solved(inequality).Print();

    [Theory]
    [InlineData("a*x > b", "(b / a, inf) if a > 0; (-inf, b / a) if a < 0; (-inf, inf) if a = 0 and b < 0")]
    [InlineData("x/a > 1", "(a, inf) if a > 0; (-inf, a) if a < 0")]
    [InlineData("a*(x - 1) >= 0", "[1, inf) if a > 0; (-inf, 1] if a < 0; (-inf, inf) if a = 0")]
    [InlineData("a^2*x > 0", "(0, inf) if a != 0")]
    [InlineData("x*a^2 >= a", "[1 / a, inf) if a != 0; (-inf, inf) if a = 0")]
    [InlineData("1/x > a", "(-inf, 1 / a) U (0, inf) if a < 0; (0, 1 / a) if a > 0; (0, inf) if a = 0")]
    [InlineData("x + a > 0", "(-a, inf)")]
    public void A_slope_of_unknown_sign_splits_into_cases(string inequality, string expected) =>
        Assert.Equal(expected, Printed(inequality));

    // The case decides the sign of a - 1 that a > 1 sets, though no assumption on a can say it.
    [Fact]
    public void The_conditions_of_a_case_decide_inside_it() =>
        Assert.Equal("(1 / (a - 1), inf) if a > 1; (-inf, 1 / (a - 1)) if a < 1", Printed("(a - 1)*x > 1"));

    // Roots that come together at the edge of a case stay in it: (-sqrt(a), sqrt(a)) is empty at
    // a = 0, [-sqrt(a), sqrt(a)] is {0}, as x^2 < 0 and x^2 <= 0 have it.
    [Theory]
    [InlineData("x^2 < a", "(-sqrt(a), sqrt(a)) if a >= 0")]
    [InlineData("x^2 <= a", "[-sqrt(a), sqrt(a)] if a >= 0")]
    [InlineData("x^2 != a", "(-inf, -sqrt(a)) U (-sqrt(a), sqrt(a)) U (sqrt(a), inf) if a >= 0; (-inf, inf) if a < 0")]
    [InlineData("x^2 - a^2 < 0", "(-a, a) if a >= 0; (a, -a) if a < 0")]
    [InlineData("(x - a)*(x - b) <= 0", "[a, b] if a <= b; [b, a] if a > b")]
    [InlineData("(x - a)*(x - b) < 0", "(a, b) if a <= b; (b, a) if a > b")]
    [InlineData("x^2 + b*x + c < 0", "((-b - sqrt(b^2 - 4c)) / 2, (-b + sqrt(b^2 - 4c)) / 2) if b^2 >= 4c")]
    [InlineData("x^2 - 2*a*x + a^2 - 1 <= 0", "[a - 1, a + 1]")]
    [InlineData("x^2 + a^2 > 0", "(-inf, 0) U (0, inf) if a = 0; (-inf, inf) if a != 0")]
    [InlineData("a*x^2 + x > 0", "(-inf, -1 / a) U (0, inf) if a > 0; (0, -1 / a) if a < 0; (0, inf) if a = 0")]
    [InlineData("x^4 - a > 0", "(-inf, -nthroot(a, 4)) U (nthroot(a, 4), inf) if a >= 0; (-inf, inf) if a < 0")]
    [InlineData("x^4 - a*x^2 < 0", "(-sqrt(a), 0) U (0, sqrt(a)) if a >= 0")]
    [InlineData("x^3 - a*x >= 0", "[-sqrt(a), 0] U [sqrt(a), inf) if a >= 0; [0, inf) if a < 0")]
    [InlineData("x^2*(x - a) <= 0", "(-inf, a] if a >= 0; (-inf, a] U {0} if a < 0")]
    [InlineData("x^3 > a", "(nthroot(a, 3), inf)")]
    public void Polynomials_are_solved_as_their_roots_come(string inequality, string expected) =>
        Assert.Equal(expected, Printed(inequality));

    // Where a root meets a pole, the two cancel: x != 1 is all that is left of (x - 1) / (x - 1) >= 0.
    [Theory]
    [InlineData("(x - a)/(x - 1) >= 0", "(-inf, a] U (1, inf) if a < 1; (-inf, 1) U (1, inf) if a = 1; (-inf, 1) U [a, inf) if a > 1")]
    [InlineData("(x - a)/(x - b) <= 0", "[a, b) if a < b; (b, a] if a > b")]
    [InlineData("1/(x - a) > 1", "(a, a + 1)")]
    public void A_root_at_a_pole_is_a_case_of_its_own(string inequality, string expected) =>
        Assert.Equal(expected, Printed(inequality));

    [Fact]
    public void Each_root_takes_the_conditions_it_is_real_under()
    {
        IntervalSet solutions = Solved("y^2 <= 1 - x^2", "y");
        Assert.Equal("[-sqrt(-x^2 + 1), sqrt(-x^2 + 1)] if x >= -1 and x <= 1", solutions.Print());

        // The conditions, solved for x, are where the disk is.
        IReadOnlyList<Condition> conditions = Assert.Single(solutions.Intervals).Conditions;
        IntervalSet disk = conditions.Select(condition => new Inequality(condition).Solve("x")).Aggregate((a, b) => a.Intersect(b));
        Assert.Equal("[-1, 1]", disk.Print());
    }

    [Theory]
    [InlineData("sqrt(x) < a", "[0, a^2) if a >= 0")]
    [InlineData("sqrt(x) <= a", "[0, a^2] if a >= 0")]
    [InlineData("sqrt(x) > a", "(a^2, inf) if a >= 0; [0, inf) if a < 0")]
    [InlineData("sqrt(x) != a", "[0, a^2) U (a^2, inf) if a >= 0; [0, inf) if a < 0")]
    [InlineData("sqrt(x - a) < b", "[a, b^2 + a) if b >= 0")]
    [InlineData("exp(x) > a", "(ln(a), inf) if a > 0; (-inf, inf) if a <= 0")]
    [InlineData("exp(x) <= a", "(-inf, ln(a)] if a > 0")]
    [InlineData("exp(x - a) > b", "(a + ln(b), inf) if b > 0; (-inf, inf) if b <= 0")]
    [InlineData("ln(x) < a", "(0, exp(a))")]
    [InlineData("ln(x) >= a", "[exp(a), inf)")]
    [InlineData("abs(x) < a", "(-a, a) if a >= 0")]
    [InlineData("abs(x) >= a", "(-inf, -a] U [a, inf) if a > 0; (-inf, inf) if a <= 0")]
    [InlineData("abs(x) != a", "(-inf, -a) U (-a, a) U (a, inf) if a >= 0; (-inf, inf) if a < 0")]
    [InlineData("abs(x - a) < b", "(a - b, a + b) if b >= 0")]
    [InlineData("abs(x) < -a^2", "{}")]
    [InlineData("exp(x) > -a^2", "(-inf, inf)")]
    [InlineData("sqrt(x)/a < 1", "[0, a^2) if a > 0; [0, inf) if a < 0")]
    [InlineData("(a - 1)*ln(x) > 0", "(1, inf) if a > 1; (0, 1) if a < 1")]
    [InlineData("sqrt(x^2 - a) < 1", "(-sqrt(a + 1), -sqrt(a)] U [sqrt(a), sqrt(a + 1)) if a >= 0; (-sqrt(a + 1), sqrt(a + 1)) if a < 0 and a >= -1")]
    [InlineData("abs(x^2 - a) < 1", "(-sqrt(a + 1), -sqrt(a - 1)) U (sqrt(a - 1), sqrt(a + 1)) if a >= 1; (-sqrt(a + 1), sqrt(a + 1)) if a < 1 and a >= -1")]
    public void A_root_logarithm_exponential_or_absolute_value_is_undone_in_cases(string inequality, string expected) =>
        Assert.Equal(expected, Printed(inequality));

    [Fact]
    public void The_assumptions_on_the_parameters_leave_their_cases()
    {
        Assert.Equal("(-sqrt(a), sqrt(a))", Solved("x^2 < a", assumptions: Assumptions.None.AssumePositive("a")).Print());
        Assert.Equal("{}", Solved("x^2 < a", assumptions: Assumptions.None.AssumeNegative("a")).Print());
        Assert.Equal("(b / a, inf) if a > 0; (-inf, b / a) if a < 0", Solved("a*x > b", assumptions: Assumptions.None.AssumeNonZero("a")).Print());
    }

    // The ray of the sign splits the cases further where it can't be ordered with their ends.
    [Fact]
    public void A_sign_assumed_for_the_unknown_takes_the_cases_that_order_it()
    {
        Assumptions positive = Assumptions.None.AssumePositive("x");

        Assert.Equal("(0, sqrt(a)) if a >= 0", Solved("x^2 < a", assumptions: positive).Print());
        Assert.Equal("(-a, inf) if a <= 0; (0, inf) if a > 0", Solved("x + a > 0", assumptions: positive).Print());
        Assert.Equal(
            "(b / a, inf) if a > 0 and b >= 0; (0, inf) if a > 0 and b < 0; (0, b / a) if a < 0 and b < 0; (0, inf) if a = 0 and b < 0",
            Solved("a*x > b", assumptions: positive).Print());
    }

    [Theory]
    [InlineData("sin(x) > a")]
    [InlineData("x^5 - a*x - 1 > 0")]
    [InlineData("x^a > 1")]
    public void What_isnt_solved_stays_unsolved(string inequality)
    {
        IntervalSet solutions = Solved(inequality);

        Assert.Equal("...", solutions.Print());
        Assert.Equal(Inequality.Parse(inequality).Print(), Assert.Single(solutions.Unsolved).Print());
    }

    // For each value of the parameters, the intervals of the cases it is in are where the inequality
    // holds: at the ends of the cases too, where roots come together.
    [Theory]
    [InlineData("a*x > b")]
    [InlineData("1/x > a")]
    [InlineData("x^2 < a")]
    [InlineData("x^2 != a")]
    [InlineData("x^2 - a^2 < 0")]
    [InlineData("(x - a)*(x - b) <= 0")]
    [InlineData("(x - a)^2*(x - b) >= 0")]
    [InlineData("a*x^2 + b*x + 1 > 0")]
    [InlineData("x^4 - a*x^2 < 0")]
    [InlineData("(x - a)/(x - 1) >= 0")]
    [InlineData("(x - a)/((x - b)*(x - 1)) > 0")]
    [InlineData("(x^2 - a)/(x - b) >= 0")]
    [InlineData("sqrt(x - a) < b")]
    [InlineData("sqrt(x) > a")]
    [InlineData("exp(x) != a")]
    [InlineData("ln(x) < a")]
    [InlineData("abs(x - a) >= b")]
    [InlineData("a*exp(x) > 1")]
    [InlineData("sqrt(x^2 - a) < 1")]
    [InlineData("abs(x^2 - a) < 1")]
    public void The_cases_are_where_the_inequality_holds(string text)
    {
        Inequality inequality = Inequality.Parse(text);
        IntervalSet solutions = inequality.Solve("x");
        Assert.True(solutions.IsComplete, solutions.Print());
        Agrees(solutions, (a, b, x) => Holds(inequality, a, b, x), text);
    }

    [Theory]
    [InlineData("x + a > 0", "x < 1")]
    [InlineData("x > a", "x < b")]
    [InlineData("x >= a", "x <= b")]
    [InlineData("x^2 < a", "x > b")]
    [InlineData("x^2 <= a", "x^2 >= b")]
    [InlineData("(x - a)*(x - b) <= 0", "x > 0")]
    [InlineData("sqrt(x) < a", "x != b")]
    public void Intersections_in_cases_are_where_both_hold(string first, string second)
    {
        Inequality one = Inequality.Parse(first), other = Inequality.Parse(second);
        IntervalSet both = one.Solve("x").Intersect(other.Solve("x"));
        Assert.True(both.IsComplete, both.Print());
        Agrees(both, (a, b, x) => Holds(one, a, b, x) && Holds(other, a, b, x), first + " and " + second);
    }

    [Theory]
    [InlineData("a*x > b")]
    [InlineData("(x - a)*(x - b) <= 0")]
    [InlineData("x + a > 0")]
    [InlineData("x^2 > a")]
    public void A_sign_assumed_for_the_unknown_cuts_every_case(string text)
    {
        Inequality inequality = Inequality.Parse(text);
        IntervalSet solutions = inequality.Solve("x", Assumptions.None.AssumePositive("x"));
        Assert.True(solutions.IsComplete, solutions.Print());
        Agrees(solutions, (a, b, x) => x > 0 && Holds(inequality, a, b, x), text);
    }

    // For each value of the parameters, at points between quarters and at the quarters, where ends of the intervals are.
    private static void Agrees(IntervalSet solutions, Func<double, double, double, bool> holds, string text)
    {
        double[] values = [-2, -1, 0, 0.5, 1, 2];
        foreach (double a in values)
        {
            foreach (double b in values)
            {
                for (double x = -5.0025; x <= 5; x += 0.125)
                {
                    foreach (double at in (double[])[x, Math.Round(x * 4) / 4])
                        Assert.True(holds(a, b, at) == Contains(solutions, a, b, at), $"{text} at a = {a}, b = {b}, x = {at}: {solutions.Print()}");
                }
            }
        }
    }

    private static bool Holds(Inequality inequality, double a, double b, double x)
    {
        double left = inequality.Left.Evaluate(("a", a), ("b", b), ("x", x)), right = inequality.Right.Evaluate(("a", a), ("b", b), ("x", x));
        return double.IsFinite(left) && double.IsFinite(right) && Meets(left - right, inequality.Comparison);
    }

    private static bool Contains(IntervalSet solutions, double a, double b, double x) =>
        solutions.Intervals.Any(interval =>
            interval.Conditions.All(condition => Meets(condition.Left.Evaluate(("a", a), ("b", b)) - condition.Right.Evaluate(("a", a), ("b", b)), condition.Comparison))
            && (interval.Lower is null || Meets(x - interval.Lower.Evaluate(("a", a), ("b", b)), interval.IncludesLower ? Comparison.GreaterOrEqual : Comparison.Greater))
            && (interval.Upper is null || Meets(x - interval.Upper.Evaluate(("a", a), ("b", b)), interval.IncludesUpper ? Comparison.LessOrEqual : Comparison.Less)));

    // A difference rounding alone could give is 0: sqrt(2)^2 - 2 is.
    private static bool Meets(double difference, Comparison comparison)
    {
        if (Math.Abs(difference) < 1e-12)
            difference = 0;
        return comparison switch
        {
            Comparison.Less => difference < 0,
            Comparison.LessOrEqual => difference <= 0,
            Comparison.Greater => difference > 0,
            Comparison.GreaterOrEqual => difference >= 0,
            Comparison.NotEqual => difference != 0,
            _ => difference == 0,
        };
    }
}
