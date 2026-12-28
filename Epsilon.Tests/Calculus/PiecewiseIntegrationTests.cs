using Epsilon.Calculus;
using Epsilon.Core;

namespace Epsilon.Tests.Calculus;

public class PiecewiseIntegrationTests
{
    private const double Inf = double.PositiveInfinity;

    private static string Integral(string integrand) => ExprParser.Parse(integrand).Integrate("x").Print();

    private static string Integral(string integrand, string a, string b) =>
        ExprParser.Parse(integrand).IntegrateExact("x", ExprParser.Parse(a), ExprParser.Parse(b)).Print();

    // F(b) - F(a) across the points where the cases meet is right only without jumps there.
    [Theory]
    [InlineData("piecewise(x^2, x < 1, 2*x - 1)")]
    [InlineData("piecewise(1 - x^2, x^2 < 1, 0)")]
    [InlineData("piecewise(exp(x), exp(x) < 2, 2)")]
    [InlineData("piecewise(x*exp(x), x < 1, ln(x))")]
    [InlineData("piecewise(ln(x), x > 0, 0)")]
    [InlineData("piecewise(1/sqrt(x), x > 0, 0)")]
    [InlineData("piecewise(floor(x), x > 0, 0)")]
    [InlineData("piecewise(tan(x), -1 < x < 1, 0)")]
    [InlineData("piecewise(x, abs(x) = x, 3)")]
    [InlineData("x*piecewise(x^2, x < 1, 3)")]
    [InlineData("piecewise(x^2, x < 1, 3) + piecewise(1, x > 2, 0)")]
    [InlineData("exp(piecewise(x, x < 1, 1))")]
    [InlineData("abs(x)*piecewise(exp(x), x > 0, exp(2*x))")]
    [InlineData("piecewise(piecewise(1, x < 1/2, 2), x < 3/4, 3)")]
    [InlineData("piecewise(1, piecewise(x, x < 0, 2*x) < 1, 0)")]
    [InlineData("exp(-abs(x))*cos(x)")]
    [InlineData("x^2*abs(x + 2)")]
    [InlineData("max(x^2 - 1, x)*exp(x)")]
    [InlineData("1/(2 + abs(x) + abs(x - 1))")]
    [InlineData("sign(max(x, 0))*x")]
    [InlineData("max(abs(2*x + 1), sign(ln(x + 5)))")]
    public void The_antiderivative_gives_the_definite_integrals(string integrand)
    {
        var f = ExprParser.Parse(integrand);
        var antiderivative = f.Integrate("x");
        double[] points = [-2.7, -1.3, -0.4, 0.35, 0.8, 1.7, 3.1];

        for (int i = 0; i + 1 < points.Length; i++)
            Assert.Equal(f.Integrate("x", points[i], points[i + 1]),
                antiderivative.Evaluate(("x", points[i + 1])) - antiderivative.Evaluate(("x", points[i])), 1e-9);
    }

    [Theory]
    [InlineData("piecewise(x^2, x < 1, 2*x - 1)", "piecewise(x^3 / 3, x < 1, x^2 - x + 1/3)")]
    [InlineData("piecewise(1, x > 0, -1)", "piecewise(-x, x < 0, x)")]
    [InlineData("piecewise(1 - x^2, x^2 < 1, 0)", "piecewise(0, x < -1, -x^3 / 3 + x + 2/3, x < 1, 4/3)")]
    [InlineData("piecewise(exp(x), exp(x) < 2, 2)", "piecewise(exp(x), x < ln(2), 2x - 2ln(2) + 2)")]
    public void Without_jumps_where_the_cases_meet(string integrand, string integral) => Assert.Equal(integral, Integral(integrand));

    [Theory]
    [InlineData("piecewise(x^2, x > 0, 10, x = 0, 0)", "piecewise(0, x < 0, x^3 / 3)")]
    [InlineData("piecewise(5, x = 1, x)", "x^2 / 2")]
    [InlineData("piecewise(1, x != 0)", "x")]
    [InlineData("piecewise(floor(x), x != floor(x))", "x * floor(x) - (floor(x) + 1) * floor(x) / 2")]
    [InlineData("piecewise(x, x^2/2 != floor(x^2/2), 7)", "x^2 / 2")]
    public void Single_points_dont_count(string integrand, string integral) => Assert.Equal(integral, Integral(integrand));

    // The constant starts from 0 again after a gap and after an infinite or a not real value.
    [Theory]
    [InlineData("piecewise(x, 0 < x < 1)", "piecewise(x^2 / 2, 0 <= x <= 1)")]
    [InlineData("piecewise(1/x, x > 0)", "piecewise(ln(x), x > 0)")]
    [InlineData("piecewise(x, x < 0, x^2, 1 < x < 2, 3, x > 2)", "piecewise(x^2 / 2, x <= 0, x^3 / 3, 1 <= x < 2, 3x - 10/3, x >= 2)")]
    [InlineData("piecewise(1/x, x > 0, 5)", "piecewise(5x, x <= 0, ln(x))")]
    [InlineData("piecewise(sqrt(x), x < -5, 7)", "piecewise(2x^(3/2) / 3, x < -5, 7x)")]
    [InlineData("piecewise(x, x > piecewise(1, x > -5), 7)", "piecewise(7x, -5 <= x < 1, x^2 / 2 + 13/2, x >= 1)")]
    public void Across_gaps(string integrand, string integral) => Assert.Equal(integral, Integral(integrand));

    [Theory]
    [InlineData("piecewise(x, x < a, 0)", "piecewise(x^2 / 2, x < a, a^2 / 2)")]
    [InlineData("piecewise(1, a < x < a + 1, 0)", "piecewise(0, x < a, x - a, x < a + 1, 1)")]
    [InlineData("piecewise(ln(x - a), x > a, 0)", "piecewise(0, x <= a, a - x + ln(x - a) * (x - a))")]
    [InlineData("piecewise(x, n > 0, x^2)", "piecewise(x^2 / 2, n > 0, x^3 / 3)")]
    [InlineData("piecewise(piecewise(ln(x), n > 0, x), x > 0, 0)", "piecewise(0, x <= 0, x * ln(x) - x, n > 0, x^2 / 2)")]
    [InlineData("piecewise(i*x, x < 1, 1)", "piecewise(i * x^2 / 2, x < 1, x + i / 2 - 1)")]
    public void With_symbols(string integrand, string integral) => Assert.Equal(integral, Integral(integrand));

    [Theory]
    [InlineData("exp(-abs(x))", "piecewise(exp(x), x < 0, -exp(-x) + 2)")]
    [InlineData("sign(x)*exp(x)", "piecewise(-exp(x), x < 0, exp(x) - 2)")]
    [InlineData("max(x, 1)*exp(x)", "piecewise(exp(x), x < 1, x * exp(x) - exp(x) + exp(1))")]
    [InlineData("min(x, 1/x)", "piecewise(x^2 / 2, x < -1, ln(-x) + 1/2, x < 0, x^2 / 2, x < 1, ln(x) + 1/2)")]
    [InlineData("exp(-abs(x - a))", "piecewise(exp(x - a), x < a, -exp(a - x) + 2)")]
    public void Abs_sign_min_and_max_by_cases(string integrand, string integral) => Assert.Equal(integral, Integral(integrand));

    [Theory]
    [InlineData("abs(x)", "x * abs(x) / 2")]
    [InlineData("sign(x)", "abs(x)")]
    [InlineData("x*abs(x)", "abs(x)^3 / 3")]
    [InlineData("min(x, 1)", "(x^2 / 2 + x - abs(x - 1) * (x - 1) / 2) / 2")]
    public void Without_cases_where_there_is_a_form_without_them(string integrand, string integral) => Assert.Equal(integral, Integral(integrand));

    [Theory]
    [InlineData("abs(sin(x))", "abs(sin(x))")]
    [InlineData("exp(-abs(a*x))", "exp(-abs(a * x))")]
    [InlineData("exp(-x^2)*sign(x)", "exp(-x^2) * sign(x)")]
    [InlineData("abs(x + i)*exp(x)", "abs(x + i) * exp(x)")]
    public void Where_the_cases_dont_help_the_message_has_the_integrand(string integrand, string printed) => Assert.Equal(
        $"No antiderivative of {printed} by x was found.", Assert.Throws<NotSupportedException>(() => Integral(integrand)).Message);

    [Theory]
    [InlineData("piecewise(1, a < x < b, 0)")]
    [InlineData("piecewise(1, sin(x) > 0, 0)")]
    [InlineData("piecewise(1, x^5 - x + 1 > 0, 0)")]
    [InlineData("piecewise(2, x >= -2, sqrt(x), x^5 - x + 1 >= 0, x)")]
    public void Where_the_cases_arent_split_throws(string integrand) => Assert.EndsWith(
        " by x was found: where its cases meet, or in what order, isn't known.",
        Assert.Throws<NotSupportedException>(() => Integral(integrand)).Message);

    [Fact]
    public void A_case_without_an_antiderivative_throws() => Assert.Equal("No antiderivative of exp(-x^2) by x was found.",
        Assert.Throws<NotSupportedException>(() => Integral("piecewise(exp(-x^2), x > 0, 0)")).Message);

    [Theory]
    [InlineData("piecewise(x^2, x < 1, 3)", "0", "2", "10/3")]
    [InlineData("piecewise(x^2, x < 1, 3)", "2", "0", "-10/3")]
    [InlineData("piecewise(1, x^2 < 2, 0)", "0", "5", "sqrt(2)")]
    [InlineData("piecewise(1, abs(x - 3) < 1/1000, 0)", "0", "10", "1/500")]
    [InlineData("piecewise(sin(x), sin(x) > 0, 0)", "0", "10", "4")]
    [InlineData("piecewise(1, sin(x) > 0, 0)", "0", "1000", "1000 - 159 * π")]
    [InlineData("piecewise(1/sqrt(x), x > 0, 0)", "-1", "1", "2")]
    [InlineData("piecewise(7, x = 1, x)", "0", "2", "2")]
    [InlineData("piecewise(x, x > 0)", "0", "1", "1/2")]
    [InlineData("x*piecewise(1, n > 0, 2)", "0", "1", "piecewise(1/2, n > 0, 1)")]
    [InlineData("piecewise(piecewise(ln(x), n > 0, x), x > 0, 0)", "-1", "1", "piecewise(-1, n > 0, 1/2)")]
    [InlineData("piecewise(i*x, x < 1, 1)", "0", "2", "1 + i / 2")]
    [InlineData("max(x, 1)*exp(x)", "0", "2", "exp(1) + exp(2) - 1")]
    [InlineData("abs(x^2 - 2)", "0", "2", "(8sqrt(2) - 4) / 3")]
    [InlineData("abs(ln(x))", "0", "2", "2ln(2)")]
    [InlineData("abs(sin(x))", "0", "100", "cos(100) + 63")]
    [InlineData("max(sin(x), 0)", "0", "4*pi", "4")]
    [InlineData("exp(-abs(x))", "0", "c", "piecewise(exp(c), c < 0, -exp(-c) + 2) - 1")]
    public void Definite_integrals(string integrand, string a, string b, string integral) => Assert.Equal(integral, Integral(integrand, a, b));

    // Each case has its own integral: exp(-x^2) one from the table, and in the sum each term.
    [Theory]
    [InlineData("piecewise(exp(-x), x > 0, 0)", -Inf, Inf, "1")]
    [InlineData("piecewise(exp(-x^2), x > 0, 0)", -Inf, Inf, "sqrt(π) / 2")]
    [InlineData("piecewise(sin(x)/x, x != 0, 1)", 0, Inf, "π / 2")]
    [InlineData("exp(-x^2) + piecewise(1, 0 < x < 1, 0)", -Inf, Inf, "sqrt(π) + 1")]
    [InlineData("exp(-x^2) + piecewise(1, 0 < x < 1, 0)", Inf, -Inf, "-sqrt(π) - 1")]
    [InlineData("piecewise(exp(-x), x > c, 0)", -Inf, Inf, "exp(-c)")]
    [InlineData("exp(-abs(x))", -Inf, Inf, "2")]
    [InlineData("exp(-abs(x))*cos(x)", -Inf, Inf, "1")]
    [InlineData("exp(-x^2) + exp(-abs(x))", -Inf, Inf, "sqrt(π) + 2")]
    public void Over_infinite_intervals(string integrand, double a, double b, string integral) =>
        Assert.Equal(integral, ExprParser.Parse(integrand).IntegrateExact("x", a, b).Print());

    [Fact]
    public void Symbols_in_the_limits_and_the_conditions()
    {
        Assert.Equal("piecewise(c^3 / 3, c < 1, 3c - 8/3)", Integral("piecewise(x^2, x < 1, 3)", "0", "c"));

        var f = ExprParser.Parse("piecewise(x, x < n, 1)");
        var integral = f.IntegrateExact("x", -1, 2);
        foreach (double n in new[] { -2.5, 0.5, 3 })
            Assert.Equal(f.Substitute("n", n).Integrate("x", -1, 2), integral.Evaluate(("n", n)), 1e-12);
    }

    [Fact]
    public void Undefined_or_infinite_between_the_limits_throws()
    {
        Assert.Equal("The integral of piecewise(x, x > 0) from -1 to 1 doesn't exist: the integrand isn't defined from -1 to 0.",
            Assert.Throws<InvalidOperationException>(() => Integral("piecewise(x, x > 0)", "-1", "1")).Message);
        Assert.Equal("The integral of 1 / x from 0 to 1 diverges at x = 0.",
            Assert.Throws<InvalidOperationException>(() => Integral("piecewise(1/x, x > 0, 0)", "-1", "1")).Message);
    }
}
