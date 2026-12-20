using Epsilon.Core;

namespace Epsilon.Tests.Core;

public class PiecewiseDerivativeTests
{
    private static readonly Expr X = new Variable("x");
    private static readonly Expr Y = new Variable("y");

    private static string Derivative(string input) => ExprParser.Parse(input).Differentiate("x").Print();

    [Theory]
    [InlineData("floor(x)", "piecewise(0, x != floor(x))")]
    [InlineData("ceiling(x)", "piecewise(0, x != floor(x))")]
    [InlineData("round(x)", "piecewise(0, x + 1/2 != floor(x + 1/2))")]
    [InlineData("sign(x)", "piecewise(0, x != 0)")]
    [InlineData("sign(x^2 + 1)", "0")]
    [InlineData("floor(y)", "0")]
    [InlineData("x * floor(x)", "piecewise(floor(x), x != floor(x))")]
    [InlineData("x - floor(x)", "piecewise(1, x != floor(x))")]
    [InlineData("floor(x)^2", "piecewise(0, x != floor(x))")]
    [InlineData("sin(x) * sign(x)", "piecewise(cos(x) * sign(x), x != 0)")]
    public void Steps_are_constant_between_their_jumps(string input, string expected) => Assert.Equal(expected, Derivative(input));

    [Theory]
    [InlineData("max(x, 1)", "piecewise(1, x > 1, 0, x < 1)")]
    [InlineData("min(x, y)", "piecewise(1, x < y, 0, x > y)")]
    [InlineData("min(x, x + 1)", "1")]
    [InlineData("x * max(x, 0)", "piecewise(2x, x > 0, 0, x < 0)")]
    [InlineData("max(x, 0)^2", "piecewise(2x, x > 0, 0, x < 0)")]
    [InlineData("ln(max(x, 1))", "piecewise(1 / x, x > 1, 0, x < 1)")]
    [InlineData("max(min(x, 1), 0)", "piecewise(1, 0 < x < 1, 0, x > 1, 0, x < 0)")]
    [InlineData("max(sin(x), cos(x))", "piecewise(cos(x), sin(x) > cos(x), -sin(x), cos(x) > sin(x))")]
    public void Min_and_max_follow_the_side_they_take(string input, string expected) => Assert.Equal(expected, Derivative(input));

    [Theory]
    [InlineData("piecewise(x^2, x < 0, x)", "piecewise(2x, x < 0, 1, x > 0)")]
    [InlineData("piecewise(x^2, x <= 0, x)", "piecewise(2x, x < 0, 1, x > 0)")]
    [InlineData("piecewise(x, x >= 0)", "piecewise(1, x > 0)")]
    [InlineData("piecewise(10, x = 0, x^2)", "piecewise(2x, x != 0)")]
    [InlineData("piecewise(sin(x), x != 0, 5)", "piecewise(cos(x), x != 0)")]
    [InlineData("piecewise(x, 0 <= x < 1, 2 - x, 1 <= x < 2, 0)", "piecewise(1, 0 < x < 1, -1, 1 < x < 2, 0, x != 0 & x != 1 & x != 2)")]
    [InlineData("piecewise(x, x < 1, x^2, x < 2, x^3, x < 3, 0)", "piecewise(1, x < 1, 2x, 1 < x < 2, 3x^2, 2 < x < 3, 0, x > 3)")]
    [InlineData("piecewise(x^(n+1)/(n+1), n != -1, ln(x))", "piecewise(x^n, n != -1, 1 / x)")]
    [InlineData("piecewise(floor(x), x < 0, x^2)", "piecewise(0, x < 0 & x != floor(x), 2x, x > 0)")]
    public void Cases_are_differentiated_one_by_one_and_not_where_they_meet(string input, string expected) =>
        Assert.Equal(expected, Derivative(input));

    // Where one formula of the argument is constant the step doesn't jump, whatever the constant.
    [Theory]
    [InlineData("floor(max(x, 0))", "piecewise(0, x != floor(x))")]
    [InlineData("max(max(x, 0), 0)", "piecewise(1, x > 0, 0, x < 0)")]
    [InlineData("sign(x + abs(x))", "piecewise(0, x != 0)")]
    [InlineData("floor(piecewise(ln(x), x > 1, 0))", "piecewise(0, x > 1 & ln(x) != floor(ln(x)), 0, x < 1)")]
    public void A_function_constant_on_an_interval_has_a_derivative_there(string input, string expected) =>
        Assert.Equal(expected, Derivative(input));

    [Theory]
    [InlineData("floor(sign(x)/2 + 3/10)", "piecewise(0, x != 0)")]
    [InlineData("min(floor(x), 1/2)", "piecewise(0, x != floor(x))")]
    [InlineData("piecewise(x^2, floor(x) = 2, x)", "piecewise(2x, floor(x) = 2 & x != floor(x), 1, x != floor(x))")]
    public void A_jump_inside_an_argument_or_a_condition_counts(string input, string expected) => Assert.Equal(expected, Derivative(input));

    // Not x != 0 & ln(x) != 1 after the first branch: that has no value for x < 0, where f is 0.
    [Fact]
    public void A_condition_without_a_value_behind_a_guard_loses_no_points()
    {
        Assert.Equal("piecewise(-1 / x^2, x > 0 & ln(x) < 1, 0, x < 0, 0, ln(x) > 1)", Derivative("piecewise(1/x, x > 0 & ln(x) < 1, 0)"));
        Assert.Equal("piecewise(1, sqrt(x) < 1 & x < 2, 0, x > 2, 0, sqrt(x) > 1)", Derivative("piecewise(x, sqrt(x) < 1 & x < 2, 0)"));
    }

    [Fact]
    public void Can_be_differentiated_again()
    {
        Assert.Equal("piecewise(2, x < 0, 0, x > 0)", ExprParser.Parse("piecewise(x^2, x < 0, x)").Differentiate("x").Differentiate("x").Print());
        Assert.Equal("piecewise(0, x != floor(x))", ExprParser.Parse("floor(x)").Differentiate("x").Differentiate("x").Print());
    }

    [Fact]
    public void A_function_defined_at_one_point_has_no_derivative() =>
        Assert.Equal(double.NaN, ExprParser.Parse("piecewise(5, x = 0)").Differentiate("x").Evaluate(0));

    [Fact]
    public void Random_functions_have_the_slope_of_their_graph()
    {
        const double step = 1e-6;
        int compared = 0;
        for (int seed = 0; seed < 500; seed++)
        {
            var random = new Random(seed);
            Expr f = Value(random, random.Next(1, 4));
            Expr slope = f.Differentiate("x");
            Assert.Equal(slope, slope.Simplify());

            foreach (double x in new[] { -2, -1, -0.5, 0, 0.5, 1, 2, random.NextDouble() * 4 - 2, random.NextDouble() * 4 - 2 })
            {
                double At(double at) => f.Evaluate(("x", at), ("y", 0.71));
                double expected = slope.Evaluate(("x", x), ("y", 0.71));
                if (!double.IsFinite(expected) || !double.IsFinite(At(x)))
                    continue;

                compared++;
                foreach (double actual in new[] { (At(x + step) - At(x)) / step, (At(x) - At(x - step)) / step })
                    Assert.True(!double.IsFinite(actual) || Math.Abs(actual - expected) < 1e-2 * Math.Max(1, Math.Abs(expected)),
                        $"seed {seed}, x = {x}: {expected}, the graph has {actual}\n{f.Print()}\n{slope.Print()}");
            }
        }
        Assert.True(compared > 2000);
    }

    private static Expr Value(Random random, int depth)
    {
        if (depth == 0)
            return random.Next(6) switch { 0 => Y, 1 => new Constant(new Rational(random.Next(-4, 5), 2)), _ => X };

        Expr Next() => Value(random, depth - 1);
        return random.Next(13) switch
        {
            0 => new Floor(Next()),
            1 => new Ceiling(Next()),
            2 => new Round(Next()),
            3 => new Sign(Next()),
            4 or 5 => new Min(Next(), Next()),
            6 or 7 => new Max(Next(), Next()),
            8 => Next() + Next(),
            9 => Next() * Next(),
            10 => new Sin(Next()),
            _ => new Piecewise(
                [.. Enumerable.Range(0, random.Next(1, 4)).Select(_ => new PiecewiseBranch(
                    Next(), [.. Enumerable.Range(0, random.Next(1, 3)).Select(_ => new Condition(Next(), (Comparison)random.Next(6), Next()))]))],
                random.Next(4) == 0 ? null : Next()),
        };
    }

    [Fact]
    public void Long_and_deeply_nested_functions_take_no_exponential_time()
    {
        Expr steps = new Piecewise([.. Enumerable.Range(0, 300).Select(k => ((Expr)(k * X), X < k))], 0);
        Assert.Equal(7, steps.Differentiate("x").Evaluate(6.5));

        Expr nested = X;
        for (int i = 1; i <= 40; i++)
            nested = new Piecewise([(1, new Min(nested, X + i) < i)], X);
        Assert.Equal(0, nested.Differentiate("x").Evaluate(0.5));
    }
}
