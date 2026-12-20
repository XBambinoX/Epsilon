using Epsilon.Core;

namespace Epsilon.Tests.Core;

public class PiecewiseSimplifyTests
{
    private static readonly Expr X = new Variable("x");
    private static readonly Expr Y = new Variable("y");

    private static string Simplified(string input, SimplifyMode mode = SimplifyMode.Generic, Assumptions? assumptions = null) =>
        ExprParser.Parse(input).Simplify(assumptions ?? Assumptions.None, mode).Print();

    private static void InBothModes(string input, string expected)
    {
        Assert.Equal(expected, Simplified(input));
        Assert.Equal(expected, Simplified(input, SimplifyMode.Strict));
    }

    [Theory]
    [InlineData("piecewise(1, 2 < 1, x, 1 < 2, 7)", "x")]
    [InlineData("piecewise(1, x > 1 & x < 1, 2)", "2")]
    [InlineData("piecewise(a, x < 1, b, x < 0, c)", "piecewise(a, x < 1, c)")]
    [InlineData("piecewise(x^2, x < 0, x, x >= 0)", "piecewise(x^2, x < 0, x)")]
    [InlineData("piecewise(1, x < y, 2, y < x, 3, x = y, 4)", "piecewise(1, x < y, 2, y < x, 3)")]
    [InlineData("piecewise(1, x^2 < -1, 0)", "0")]
    [InlineData("piecewise(1, x = x, 2)", "1")]
    [InlineData("piecewise(1, x < 3, 2, x < pi, 3, x < sqrt(2), 4)", "piecewise(1, x < 3, 2, x < π, 4)")]
    public void Branches_that_cannot_be_reached_go(string input, string expected) => InBothModes(input, expected);

    [Theory]
    [InlineData("piecewise(abs(x), x > 0, y)", "piecewise(x, x > 0, y)")]
    [InlineData("piecewise(abs(x), x <= 0, y)", "piecewise(-x, x <= 0, y)")]
    [InlineData("piecewise(y, x < 0, sqrt(x^2))", "piecewise(y, x < 0, x)")]
    [InlineData("piecewise(abs(x - 1), x < 1, y)", "piecewise(-x + 1, x < 1, y)")]
    [InlineData("piecewise(sign(2x - y), y < 2x, x)", "piecewise(1, y < 2x, x)")]
    [InlineData("piecewise(max(x, 1), x > 1, min(x, 1) + y)", "piecewise(x, x > 1, x + y)")]
    [InlineData("piecewise(x^2 + 1, x = 2, x)", "piecewise(5, x = 2, x)")]
    [InlineData("piecewise(exp(ln(x)), x > 0, 0)", "piecewise(x, x > 0, 0)")]
    [InlineData("piecewise(piecewise(1, x > 0, 2), x > 1, 3)", "piecewise(1, x > 1, 3)")]
    [InlineData("piecewise(piecewise(1, 0 < x < 2, 2), x > 1, 3)", "piecewise(piecewise(1, x < 2, 2), x > 1, 3)")]
    public void A_value_is_simplified_under_its_conditions(string input, string expected) => InBothModes(input, expected);

    [Theory]
    [InlineData("piecewise(1, x < 0, 1, 0 <= x < 1, 2)", "piecewise(1, x < 1, 2)")]
    [InlineData("piecewise(1, x < 0, 1, x > 0)", "piecewise(1, x != 0)")]
    [InlineData("piecewise(1, x > 0, 1, x = 0, 2)", "piecewise(1, x >= 0, 2)")]
    [InlineData("piecewise(x, x < 0, y, x < 1, y)", "piecewise(x, x < 0, y)")]
    [InlineData("piecewise(x, x > 0, abs(x))", "abs(x)")]
    [InlineData("piecewise(0, x = 0, x)", "x")]
    [InlineData("piecewise(0, x != 0, 0)", "0")]
    [InlineData("piecewise(a, x < 0, piecewise(b, x < 1, c))", "piecewise(a, x < 0, b, x < 1, c)")]
    [InlineData("piecewise(x, x > 0, -x)", "piecewise(x, x > 0, -x)")]
    public void Equal_neighbours_are_one(string input, string expected) => InBothModes(input, expected);

    [Theory]
    [InlineData("piecewise(1, 2x < 4, 0)", "piecewise(1, x < 2, 0)")]
    [InlineData("piecewise(1, -x < 0, 0)", "piecewise(1, x > 0, 0)")]
    [InlineData("piecewise(1, 0 <= 2x < 4, 0)", "piecewise(1, 0 <= x < 2, 0)")]
    [InlineData("piecewise(1, x^2 - 4 < 0, 0)", "piecewise(1, x^2 < 4, 0)")]
    [InlineData("piecewise(1, x + 1 < y + 1, 0)", "piecewise(1, x < y, 0)")]
    [InlineData("piecewise(1, x > 0 & x > 1, 0)", "piecewise(1, x > 1, 0)")]
    [InlineData("piecewise(1, x >= 0 & x != 0, 0)", "piecewise(1, x > 0, 0)")]
    [InlineData("piecewise(1, x >= 0 & x <= 0, 2)", "piecewise(1, x = 0, 2)")]
    [InlineData("piecewise(1, x < 0, 2, x != 0, 3)", "piecewise(1, x < 0, 2, x > 0, 3)")]
    [InlineData("piecewise(1, 3 > x, 0)", "piecewise(1, 3 > x, 0)")]
    [InlineData("piecewise(1, 2x + 3y < 1, 0)", "piecewise(1, 2x + 3y < 1, 0)")]
    [InlineData("piecewise(1, x < 0, 2, 0 <= x < 1, 3)", "piecewise(1, x < 0, 2, 0 <= x < 1, 3)")]
    public void Conditions_take_their_shortest_form(string input, string expected) => InBothModes(input, expected);

    [Theory]
    [InlineData("piecewise(0, x != 0)")]
    [InlineData("piecewise(1, x = 0, sin(x) / x)")]
    [InlineData("piecewise(0, y = 0, y / x)")]
    [InlineData("piecewise(1, x > 1 & x < 1)")]
    [InlineData("piecewise(1, 1 / 0 > x, 1)")]
    [InlineData("piecewise(y, sqrt(-3) != 1, 2)")]
    [InlineData("piecewise(y, sqrt(-3) != 1, y)")]
    public void Conditions_that_matter_stay(string input) => InBothModes(input, input);

    [Fact]
    public void Generic_takes_the_sides_of_a_condition_as_defined_and_strict_does_not()
    {
        Assert.Equal("1", Simplified("piecewise(1, sqrt(x) >= 0, 2)"));
        Assert.Equal("piecewise(1, sqrt(x) >= 0, 2)", Simplified("piecewise(1, sqrt(x) >= 0, 2)", SimplifyMode.Strict));

        Assert.Equal("y", Simplified("piecewise(y, ln(x) < 1, y)"));
        Assert.Equal("piecewise(y, ln(x) < 1, y)", Simplified("piecewise(y, ln(x) < 1, y)", SimplifyMode.Strict));

        // Inside x < -1 the second condition has no value, so the two branches are not one.
        const string undefinedBetween = "piecewise(y, x < -1, y, sqrt(x) > -1, 2)";
        Assert.Equal("y", Simplified(undefinedBetween));
        Assert.Equal(undefinedBetween, Simplified(undefinedBetween, SimplifyMode.Strict));
    }

    [Fact]
    public void What_a_branch_needs_is_not_needed_by_the_whole()
    {
        Assert.Equal("0 / x + piecewise(1 / x, x > 1, 2)", Simplified("piecewise(1/x, x > 1, 2) + 1/x - 1/x", SimplifyMode.Strict));
        Assert.Equal("0", Simplified("0 * piecewise(x, x < 0, y)", SimplifyMode.Strict));
    }

    [Theory]
    [InlineData("x * piecewise(0, x != 0)", "piecewise(0, x != 0)")]
    [InlineData("0 * piecewise(x, x < 0)", "piecewise(0, x < 0)")]
    [InlineData("1 + piecewise(x, x > 0) - piecewise(y, y < 1)", "piecewise(x - y + 1, x > 0 & y < 1)")]
    [InlineData("sin(piecewise(x, x > 0))^2", "piecewise(sin(x)^2, x > 0)")]
    [InlineData("piecewise(x, x > 0) / piecewise(x, x > 0)", "piecewise(1, x > 0)")]
    [InlineData("piecewise(piecewise(1, x < 1, 2, x > 1), x > 0, 3, x < 0)", "piecewise(1, 0 < x < 1, 2, x > 1, 3, x < 0)")]
    [InlineData("piecewise(piecewise(1, x < 1), x > 0, 3)", "piecewise(piecewise(1, x < 1), x > 0, 3)")]
    [InlineData("piecewise(piecewise(1, x > 0, 0), x != 0)", "piecewise(1, x > 0, 0, x < 0)")]
    [InlineData("piecewise(piecewise(1, x > 0, 0), y > 0)", "piecewise(piecewise(1, x > 0, 0), y > 0)")]
    [InlineData("piecewise(1/0, x < 0, 1, x > 0)", "piecewise(1, x > 0)")]
    [InlineData("piecewise(piecewise(x / y, y != 0, x / 0), x > 0, 3, x < -1)", "piecewise(piecewise(x / y, y != 0, x / 0), x > 0, 3, x < -1)")]
    [InlineData("0 + piecewise(x, piecewise(1, y > 0) < x, 2)", "piecewise(x, piecewise(1, y > 0) < x, 2)")]
    public void A_condition_goes_to_the_top(string input, string expected) => InBothModes(input, expected);

    [Theory]
    [InlineData("2max(x, 0) * piecewise(1, x > 0, 0, x < 0)", "piecewise(2x, x > 0, 0, x < 0)")]
    [InlineData("piecewise(1, x > 0, 0) + 1", "piecewise(2, x > 0, 1)")]
    [InlineData("x + piecewise(1, x > 0, 0)", "x + piecewise(1, x > 0, 0)")]
    [InlineData("piecewise(1, x > 0, 2) * piecewise(3, y > 0, 4)", "piecewise(1, x > 0, 2) * piecewise(3, y > 0, 4)")]
    public void The_rest_of_a_product_or_sum_goes_into_the_cases_where_that_is_shorter(string input, string expected) =>
        InBothModes(input, expected);

    [Theory]
    [InlineData("piecewise(1, min(x, 1) > 0, 2)", "piecewise(1, x > 0, 2)")]
    [InlineData("piecewise(1, max(x, 0) <= 0, 2)", "piecewise(1, x <= 0, 2)")]
    [InlineData("piecewise(1, max(x, 0) = 0, 2)", "piecewise(1, max(x, 0) = 0, 2)")]
    [InlineData("piecewise(1, x > 0 & x < 1 & y != 2, 2)", "piecewise(1, 0 < x < 1 & y != 2, 2)")]
    public void Conditions_on_min_max_and_both_sides_of_an_interval(string input, string expected) => InBothModes(input, expected);

    // Generic lost the gap between the cases as soon as they were inside something that cancels.
    [Theory]
    [InlineData("0*piecewise(piecewise(2, x > 4), x > 0, x)", "piecewise(piecewise(0, x > 4), x > 0, 0)")]
    [InlineData("0*sin(piecewise(x, x > 0, 1, x < -1))", "piecewise(0, x > 0, 0, x < -1)")]
    [InlineData("0*max(y, piecewise(x, x > 0, 1, x < -1))", "piecewise(0, x > 0, 0, x < -1)")]
    [InlineData("0*piecewise(1, piecewise(x, x > 3) > 4, x)", "piecewise(0, piecewise(x, x > 3) > 4, 0)")]
    [InlineData("0/exp(piecewise(x, x > 0, 1, x < -1))", "piecewise(0, x > 0, 0, x < -1)")]
    [InlineData("piecewise(x, x > 0, 1, x < -1) - piecewise(x, x > 0, 1, x < -1)", "piecewise(0, x > 0, 0, x < -1)")]
    [InlineData("sin(piecewise(x, x > 0, 1, x < -1))^2 + cos(piecewise(x, x > 0, 1, x < -1))^2", "piecewise(1, x > 0, 1, x < -1)")]
    [InlineData("2^piecewise(x, x > 0, 1, x < -1)*2^(-piecewise(x, x > 0, 1, x < -1))", "piecewise(1, x > 0, 1, x < -1)")]
    [InlineData("exp(piecewise(x, x > 0, 1, x < -1))/exp(piecewise(x, x > 0, 1, x < -1))",
        "exp(piecewise(x, x > 0, 1, x < -1)) / exp(piecewise(x, x > 0, 1, x < -1))")]
    [InlineData("sign(piecewise(x, x > 0, 1, x < -1)^2 + 1)", "sign(piecewise(x, x > 0, 1, x < -1)^2 + 1)")]
    [InlineData("sin(piecewise(x, x > 0, 1, x < -1)) - sin(piecewise(x, x > 0, 1, x < -1)) + piecewise(x, x > 0, 1, x < -1)",
        "piecewise(x, x > 0, 1, x < -1)")]
    public void Where_no_case_holds_there_is_no_value_after_cancelling(string input, string expected) => InBothModes(input, expected);

    [Fact]
    public void Generic_drops_what_a_case_needs_but_not_its_condition()
    {
        Assert.Equal("0", Simplified("0*piecewise(ln(x), x > 3, ln(y))"));
        Assert.Equal("piecewise(0, x > 3, 0 * ln(y))", Simplified("0*piecewise(ln(x), x > 3, ln(y))", SimplifyMode.Strict));
        Assert.Equal("piecewise(0, x > 3, 0, x < 1)", Simplified("0*piecewise(ln(y), x > 3, sqrt(y), x < 1)"));
    }

    [Theory]
    [InlineData("piecewise(1, x > 1, 2)", "2")]
    [InlineData("piecewise(1, x < 1, 2)", "1")]
    [InlineData("piecewise(1, x = 0, 2)", "1")]
    [InlineData("piecewise(1, x < 0, 2, x > 0, 3)", "3")]
    [InlineData("piecewise(1, x != 0)", "piecewise(1, x != 0)")]
    [InlineData("piecewise(y, y > x, x)", "piecewise(y, y > x, x)")]
    public void A_variable_assumed_to_be_zero_decides_conditions(string input, string expected)
    {
        Assumptions zero = Assumptions.None.Assume("x", signing: Signing.Zero);
        Assert.Equal(expected, Simplified(input, SimplifyMode.Generic, zero));
        Assert.Equal(expected, Simplified(input, SimplifyMode.Strict, zero));
    }

    [Fact]
    public void Assumptions_decide_conditions()
    {
        Assumptions natural = Assumptions.None.AssumeNatural("n");
        Assert.Equal("x^(n + 1) / (n + 1)", Simplified("piecewise(x^(n+1)/(n+1), n != -1, ln(x))", SimplifyMode.Generic, natural));
        Assert.Equal("1", Simplified("piecewise(1, n >= 1, 2)", SimplifyMode.Strict, natural));
        Assert.Equal("piecewise(1, n > 1, 2)", Simplified("piecewise(1, n > 1, 2)", SimplifyMode.Strict, natural));

        Assumptions positive = Assumptions.None.AssumePositive("x").AssumePositive("y");
        Assert.Equal("1", Simplified("piecewise(1, x*y + x > -1, 2)", SimplifyMode.Strict, positive));
        Assert.Equal("piecewise(x, x < 1, 2x)", Simplified("piecewise(abs(x), 0 < x < 1, x + abs(x))", SimplifyMode.Strict, positive));
        Assert.Equal("1", Simplified("piecewise(1, x >= 0, 2)", SimplifyMode.Generic, Assumptions.None.AssumeNonNegative("x")));
        Assert.Equal("-x", Simplified("abs(x)", SimplifyMode.Generic, Assumptions.None.AssumeNonPositive("x")));
    }

    // After the last branch goes, the value that took its place is compared with the one before.
    [Fact]
    public void A_branch_is_compared_with_what_is_left_after_it()
    {
        Assert.Equal("piecewise(min(0, y), x = 5, 0)", Simplified("piecewise(min(0, y), x = 5, 0, y <= 0, min(0, y))"));
        Assert.Equal("abs(x)", Simplified("piecewise(x, x > 1, x, x > 0, abs(x))"));
    }

    [Theory]
    [InlineData("max(x, x + 1)", "x + 1")]
    [InlineData("min(x, x + 1)", "x")]
    [InlineData("max(x, x)", "x")]
    [InlineData("min(pi, 3)", "3")]
    [InlineData("max(x, 1)", "max(x, 1)")]
    public void Min_and_max_compare_their_sides(string input, string expected) => InBothModes(input, expected);

    [Fact]
    public void Has_the_sign_its_values_have()
    {
        Assert.Equal("piecewise(1, x < 0, 2)", Simplified("abs(piecewise(1, x < 0, 2))"));
        Assert.Equal("-1", Simplified("sign(piecewise(-1, x < 0, -2))"));
        Assert.Equal("sign(piecewise(1, x < 0, y))", Simplified("sign(piecewise(1, x < 0, y))"));
    }

    [Theory]
    [InlineData(SimplifyMode.Generic)]
    [InlineData(SimplifyMode.Strict)]
    public void Random_cases_keep_their_values(SimplifyMode mode)
    {
        double[] points = [-2, -1, -0.5, 0, 0.5, 1, 2];
        for (int seed = 0; seed < 600; seed++)
        {
            Expr expr = RandomPiecewise(new Random(seed), depth: 2);
            Expr simplified = expr.Simplify(mode);
            Assert.Equal(simplified, simplified.Simplify(mode));

            foreach (double x in points)
            {
                foreach (double y in new double[] { -2, 0, 1 })
                {
                    double before = expr.Evaluate(("x", x), ("y", y)), after = simplified.Evaluate(("x", x), ("y", y));
                    Assert.True(before.Equals(after) || Math.Abs(before - after) < 1e-9,
                        $"seed {seed}, x = {x}, y = {y}: {before}, then {after}\n{expr.Print()}\n{simplified.Print()}");
                }
            }
        }
    }

    private static Expr RandomPiecewise(Random random, int depth)
    {
        Expr shared = Value(depth);
        PiecewiseBranch[] branches = [.. Enumerable.Range(0, random.Next(1, 4)).Select(_ =>
            new PiecewiseBranch(ValueOrShared(), [.. Enumerable.Range(0, random.Next(1, 3)).Select(_ => Compared())]))];
        return new Piecewise(branches, random.Next(5) == 0 ? null : ValueOrShared());

        Expr ValueOrShared() => random.Next(3) == 0 ? shared : Value(depth);

        Condition Compared()
        {
            Expr left = random.Next(6) == 0 ? Value(1) : Linear(), right = random.Next(3) == 0 ? Linear() : Number();
            return new Condition(left, (Comparison)random.Next(6), right);
        }

        Expr Number() => new Constant(new Rational(random.Next(-4, 5), random.Next(1, 3)));

        Expr Linear() => random.Next(5) switch { 0 => X, 1 => X - Number(), 2 => Number() * X + Number(), 3 => X - Y, _ => Y + Number() };

        Expr Value(int level) => level == 0
            ? random.Next(4) switch { 0 => Number(), 1 => Y, _ => X }
            : random.Next(10) switch
            {
                0 or 1 => new Abs(Value(level - 1)),
                2 => new Sign(Linear()),
                3 => new Min(Value(level - 1), Value(level - 1)),
                4 => new Max(Value(level - 1), Value(level - 1)),
                5 => new Sqrt(X.Pow(2)),
                6 => Value(level - 1) * Value(level - 1),
                7 => Value(level - 1) - Value(level - 1),
                _ => RandomPiecewise(random, level - 1),
            };
    }

    // Nested in a value, in a product and in a condition; tables; long sums and products.
    [Theory(Timeout = 10_000)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public async Task Deep_wide_and_long_ones_take_no_time(int shape)
    {
        Expr expr = shape switch
        {
            0 => Nested(k => inner => new Piecewise([(inner, X < -k)], Y)),
            1 => Nested(k => inner => new Piecewise([(k, new Variable($"x{k}") < 1)], Y * inner)),
            2 => Nested(k => inner => new Piecewise([(k, inner < Y)], X)),
            3 => Nested(k => inner => new Piecewise([(1, X < k)], new Constant(0) + inner)),
            4 => new Piecewise([.. Enumerable.Range(0, 1000).Select(k => (X * k, new Condition(X, Comparison.Equal, k)))], X),
            5 => new Piecewise([(1, LongSum() > 1)], new Abs(LongSum())),
            _ => new Piecewise([(1, Product() > 1)], new Abs(Product())),
        };

        await Task.Run(() => expr.Simplify());

        static Expr Nested(Func<int, Func<Expr, Expr>> level) =>
            Enumerable.Range(1, 200).Aggregate((Expr)new Constant(1), (inner, i) => level(201 - i)(inner));
        static Expr LongSum() => Enumerable.Range(1, 1000).Select(k => k * X.Pow(k)).Aggregate((a, b) => a + b);
        static Expr Product() => Enumerable.Range(1, 60).Select(k => (Expr)new Variable($"x{k}")).Aggregate((a, b) => a * b);
    }
}
