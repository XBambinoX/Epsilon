using Epsilon.Calculus;
using Epsilon.Core;

namespace Epsilon.Tests.Calculus;

public class SymbolicIntegrationTests
{
    private static readonly double[] Points = [-2.7, -1.3, -0.6, 0.35, 0.8, 1.7, 3.1];

    private static string Integral(string integrand) => ExprParser.Parse(integrand).Integrate("x").Print();
    [Theory]
    [InlineData("5")]
    [InlineData("3*x^2 - 2*x + 1")]
    [InlineData("x^pi")]
    [InlineData("(3 - x)^(-1)")]
    [InlineData("x^(-3/2)")]
    [InlineData("nthroot(x, 3)^2")]
    [InlineData("1/nthroot(x, 3)")]
    [InlineData("nthroot(2*x + 1, 5)")]
    [InlineData("exp(x)^2")]
    [InlineData("1/exp(x)")]
    [InlineData("ln(2*x)")]
    [InlineData("ln(abs(x))")]
    [InlineData("tan(x)")]
    [InlineData("cot(x)")]
    [InlineData("sec(x)")]
    [InlineData("csc(x)")]
    [InlineData("tanh(x)")]
    [InlineData("coth(x)")]
    [InlineData("sech(x)")]
    [InlineData("csch(x)")]
    [InlineData("acos(x/2)")]
    [InlineData("atan(x)")]
    [InlineData("asinh(x)")]
    [InlineData("acosh(x)")]
    [InlineData("atanh(x/4)")]
    [InlineData("abs(2*x - 1)")]
    [InlineData("sign(x)")]
    [InlineData("min(x, 1)")]
    [InlineData("max(x, -x)")]
    [InlineData("cos(2*x)^2")]
    [InlineData("tan(x)^2")]
    [InlineData("csc(x)^2")]
    [InlineData("1/sin(x)")]
    [InlineData("sinh(x)^2")]
    [InlineData("sech(x)^2")]
    [InlineData("csc(x)*cot(x)")]
    [InlineData("sin(3*x)*cos(2*x)")]
    [InlineData("sin(x)*sin(2*x)")]
    [InlineData("cos(x)*cos(x + 1)")]
    [InlineData("(x + 1)^2*(x - 1)")]
    [InlineData("x^3/(x - 1)")]
    [InlineData("(x^4 + 1)/(x^2 + 2*x + 5)")]
    [InlineData("(x^2 + 1)/(x^2 - 1)")]
    [InlineData("1/(4 - x^2)")]
    [InlineData("(2*x + 3)/(x^2 + x + 1)")]
    [InlineData("1/(2*x^2 + 3)")]
    [InlineData("1/sqrt(4 - x^2)")]
    [InlineData("sqrt(x^2 - 1)")]
    [InlineData("(x + 2)/sqrt(9 - x^2)")]
    [InlineData("1/sqrt(x^2 + 2*x + 2)")]
    [InlineData("1/sqrt(x^2 + 2*x + 1)")]
    [InlineData("1/(x^2 + 1/2)")]
    [InlineData("1/(x^2 - 1/2)")]
    [InlineData("1/sqrt(1/2 - x^2)")]
    [InlineData("1/(x^2/2 + 1)^(1/2)")]
    [InlineData("2^x*3^x")]
    [InlineData("2^(x + 1)*3^(2*x)")]
    [InlineData("2^x/3^x")]
    [InlineData("sqrt(2^x)*3^x")]
    [InlineData("pi^x*2^x")]
    [InlineData("x*2^x*3^x")]
    [InlineData("exp(x)*2^x*sin(x)")]
    public void The_derivative_of_the_antiderivative_is_the_integrand(string integrand)
    {
        var f = ExprParser.Parse(integrand);
        var antiderivative = f.Integrate("x");

        int checkedPoints = 0;
        foreach (double x in Points)
        {
            double expected = f.Evaluate(("x", x));
            if (!double.IsFinite(expected))
                continue;

            Assert.Equal(expected, Derivative(antiderivative, x), 1e-6 * Math.Max(1, Math.Abs(expected)));
            checkedPoints++;
        }

        Assert.True(checkedPoints >= 2);
    }

    private static double Derivative(Expr antiderivative, double x)
    {
        try
        {
            return antiderivative.Differentiate("x").Evaluate(("x", x));
        }
        catch (NotSupportedException)
        {
            const double H = 1e-6;
            return (antiderivative.Evaluate(("x", x + H)) - antiderivative.Evaluate(("x", x - H))) / (2 * H);
        }
    }

    [Fact]
    public void Powers_with_exact_exponents_and_the_logarithm_of_abs()
    {
        Assert.Equal("x^2 / 2", Integral("x"));
        Assert.Equal("x^3 - x^2 + x", Integral("3*x^2 - 2*x + 1"));
        Assert.Equal("2x^(3/2) / 3", Integral("sqrt(x)"));
        Assert.Equal("-1 / x", Integral("1/x^2"));
        Assert.Equal("(2x + 1)^6 / 12", Integral("(2*x + 1)^5"));
        Assert.Equal("ln(abs(x))", Integral("1/x"));
        Assert.Equal("ln(abs(2x - 1)) / 2", Integral("1/(2*x - 1)"));
    }

    [Fact]
    public void Real_roots_stay_real_for_negative_arguments()
    {
        var antiderivative = ExprParser.Parse("nthroot(x, 3)").Integrate("x");

        Assert.Equal("3x * nthroot(x, 3) / 4", antiderivative.Print());
        Assert.Equal(12, antiderivative.Evaluate(("x", -8)), 1e-14);
        Assert.Equal(-2, antiderivative.Differentiate("x").Evaluate(("x", -8)), 1e-14);
        Assert.Equal("3nthroot(x, 3)^2 / 2", Integral("1/nthroot(x, 3)"));
    }

    // The antiderivatives are continuous, so F(b) - F(a) holds across the jumps, which the core
    // can't differentiate to check. The values are sums of the steps over [-3.7, 4.2].
    [Theory]
    [InlineData("floor(x)", -2)]
    [InlineData("ceiling(x)", 5.9)]
    [InlineData("round(x)", 2)]
    [InlineData("round(-x)", -2)]
    [InlineData("floor(2*x + 1)", 7.9)]
    [InlineData("3*ceiling(x/2)", 14.7)]
    public void Steps_of_a_linear_argument_have_continuous_antiderivatives(string integrand, double exact)
    {
        var antiderivative = ExprParser.Parse(integrand).Integrate("x");

        Assert.Equal(exact, antiderivative.Evaluate(("x", 4.2)) - antiderivative.Evaluate(("x", -3.7)), 1e-13);
    }

    [Fact]
    public void Elementary_functions_of_a_linear_argument()
    {
        Assert.Equal("-exp(-3x) / 3", Integral("exp(-3*x)"));
        Assert.Equal("e^(2x) / 2", Integral("e^(2*x)"));
        Assert.Equal("2^x / ln(2)", Integral("2^x"));
        Assert.Equal("x * ln(x) - x", Integral("ln(x)"));
        Assert.Equal("sin(3x + 1) / 3", Integral("cos(3*x + 1)"));
        Assert.Equal("-ln(abs(cos(x)))", Integral("tan(x)"));
        Assert.Equal("ln(abs(sec(x) + tan(x)))", Integral("sec(x)"));
        Assert.Equal("atan(sinh(x))", Integral("sech(x)"));
        Assert.Equal("x * asin(x) + sqrt(-x^2 + 1)", Integral("asin(x)"));
        Assert.Equal("x * abs(x) / 2", Integral("abs(x)"));
        Assert.Equal("abs(x)", Integral("sign(x)"));
    }

    // Itself over the sum of the rates, the logarithms of rational bases taken together.
    [Fact]
    public void Products_of_exponentials()
    {
        Assert.Equal("2^x * 3^x / ln(6)", Integral("2^x*3^x"));
        Assert.Equal("2^x / (ln(2/3) * 3^x)", Integral("2^x/3^x"));
        Assert.Equal("exp(x) * 2^x / (ln(2) + 1)", Integral("2^x*exp(x)"));
        Assert.Equal("x * 2^x * 3^x / ln(6) - 2^x * 3^x / ln(6)^2", Integral("x*2^x*3^x"));
        Assert.Throws<NotSupportedException>(() => Integral("(-2)^x*3^x"));
    }

    [Fact]
    public void Squares_reciprocals_and_products_of_trigonometric_functions()
    {
        Assert.Equal("x / 2 - sin(2x) / 4", Integral("sin(x)^2"));
        Assert.Equal("tan(x)", Integral("sec(x)^2"));
        Assert.Equal("tan(x)", Integral("1/cos(x)^2"));
        Assert.Equal("sec(x)", Integral("sec(x)*tan(x)"));
        Assert.Equal("-cos(2x) / 4", Integral("sin(x)*cos(x)"));
    }

    [Fact]
    public void Quadratic_denominators()
    {
        Assert.Equal("atan(x)", Integral("1/(1 + x^2)"));
        Assert.Equal("atan(x / 2) / 2", Integral("1/(x^2 + 4)"));
        Assert.Equal("atan((x + 1) / 2) / 2", Integral("1/(x^2 + 2*x + 5)"));
        Assert.Equal("ln(abs((x - 1) / (x + 1))) / 2", Integral("1/(x^2 - 1)"));
        Assert.Equal("-1 / (x + 1)", Integral("1/(x^2 + 2*x + 1)"));
        Assert.Equal("ln(x^2 + 1) / 2", Integral("x/(x^2 + 1)"));
        Assert.Equal("ln(abs((x - sqrt(2)) / (x + sqrt(2)))) / (2sqrt(2))", Integral("1/(x^2 - 2)"));
    }

    // Around the vertex, with the fraction of the shift cleared.
    [Fact]
    public void Quadratics_with_a_fractional_vertex()
    {
        Assert.Equal("2atan((2x + 1) / sqrt(3)) / sqrt(3)", Integral("1/(x^2 + x + 1)"));
        Assert.Equal("ln(abs((2x - sqrt(5) + 1) / (2x + sqrt(5) + 1))) / sqrt(5)", Integral("1/(x^2 + x - 1)"));
        Assert.Equal("asinh((2x + 1) / sqrt(3))", Integral("1/sqrt(x^2 + x + 1)"));
        Assert.Equal("asin((2x + 1) / sqrt(5))", Integral("1/sqrt(1 - x - x^2)"));
    }

    // 1/sqrt(1/2) as sqrt(2) rather than 2/sqrt(2), and 1/sqrt(2) as a quotient.
    [Fact]
    public void Roots_of_fractions_in_quadratics()
    {
        Assert.Equal("sqrt(2) * atan(sqrt(2) * x)", Integral("1/(x^2 + 1/2)"));
        Assert.Equal("atan(x / sqrt(2)) / sqrt(2)", Integral("1/(x^2 + 2)"));
        Assert.Equal("atan(sqrt(2) * x) / sqrt(2)", Integral("1/(2*x^2 + 1)"));
        Assert.Equal("ln(abs((2x - sqrt(2)) / (2x + sqrt(2)))) / sqrt(2)", Integral("1/(x^2 - 1/2)"));
        Assert.Equal("asinh(sqrt(2) * x)", Integral("1/sqrt(x^2 + 1/2)"));
        Assert.Equal("asin(sqrt(2) * x)", Integral("1/sqrt(1/2 - x^2)"));
    }

    [Fact]
    public void Square_roots_of_quadratics()
    {
        Assert.Equal("asin(x)", Integral("1/sqrt(1 - x^2)"));
        Assert.Equal("asinh(x)", Integral("1/sqrt(x^2 + 1)"));
        Assert.Equal("ln(abs(x + sqrt(x^2 - 1)))", Integral("1/sqrt(x^2 - 1)"));
        Assert.Equal("x * sqrt(-x^2 + 1) / 2 + asin(x) / 2", Integral("sqrt(1 - x^2)"));
        Assert.Equal("sqrt(x^2 + 1)", Integral("x/sqrt(x^2 + 1)"));
    }

    [Fact]
    public void Polynomials_are_divided_and_products_expanded()
    {
        Assert.Equal("x^3 / 3 + x^2 / 2", Integral("x*(x + 1)"));
        Assert.Equal("x^2 / 2 + ln(abs(x))", Integral("(x^2 + 1)/x"));
        Assert.Equal("x + 2ln(abs(x - 1))", Integral("(x + 1)/(x - 1)"));
        Assert.Equal("x / 2 - 3ln(abs(2x + 3)) / 4", Integral("x/(2*x + 3)"));
        Assert.Equal("x - atan(x)", Integral("x^2/(x^2 + 1)"));
    }

    [Fact]
    public void Agrees_with_the_numeric_integral()
    {
        foreach (var (integrand, a, b) in new[] { ("sqrt(1 - x^2)", -1.0, 1.0), ("1/(x^2 + 2*x + 5)", -3.0, 2.0), ("x^3/(x - 1)", 2.0, 4.0), ("atan(x)", 0.0, 1.0) })
        {
            var f = ExprParser.Parse(integrand);
            var antiderivative = f.Integrate("x");
            double exact = antiderivative.Evaluate(("x", b)) - antiderivative.Evaluate(("x", a));

            Assert.Equal(f.Integrate(a, b), exact, 1e-12);
        }
    }

    [Fact]
    public void Other_variables_are_constants()
    {
        Assert.Equal("a * x^2 / 2", Integral("a*x"));
        Assert.Equal("-cos(a * x) / a", Integral("sin(a*x)"));
        Assert.Equal("x * y^2 / 2", ExprParser.Parse("x*y").Integrate("y").Print());
        Assert.Equal("t * sin(x)", ExprParser.Parse("sin(x)").Integrate("t").Print());
    }

    [Theory]
    [InlineData("x^n", "piecewise(x^(n + 1) / (n + 1), n != -1, ln(abs(x)))")]
    [InlineData("1/x^n", "piecewise(x^(-n + 1) / (-n + 1), n != 1, ln(abs(x)))")]
    [InlineData("x^(2*n)", "piecewise(x^(2n + 1) / (2n + 1), n != -1/2, ln(abs(x)))")]
    [InlineData("(a*x + b)^n", "piecewise((a * x + b)^(n + 1) / (a * (n + 1)), n != -1, ln(abs(a * x + b)) / a)")]
    [InlineData("x*(x^2 + 1)^n", "piecewise((x^2 + 1)^(n + 1) / (2 * (n + 1)), n != -1, ln(x^2 + 1) / 2)")]
    [InlineData("sin(x)^n*cos(x)", "piecewise(sin(x)^(n + 1) / (n + 1), n != -1, ln(abs(sin(x))))")]
    [InlineData("x^n*(x^2 + 1)",
        "piecewise(x^(n + 1) / (n + 1) + x^(n + 3) / (n + 3), n != -1 & n != -3, x^2 / 2 + ln(abs(x)), n = -1, ln(abs(x)) - 1 / (2x^2))")]
    [InlineData("x^(n^2 - 2)", "piecewise(x^(n^2 - 1) / (n^2 - 1), n != -1 & n != 1, ln(abs(x)))")]
    [InlineData("x^a*x^b", "piecewise(x^(a + b + 1) / (a + b + 1), a + b != -1, ln(abs(x)))")]
    [InlineData("x^(a*n)/x", "piecewise(x^(a * n) / (a * n), a != 0 & n != 0, ln(abs(x)))")]
    [InlineData("nthroot(x, 3)^n", "piecewise(3nthroot(x, 3)^(n + 3) / (n + 3), n != -3, ln(abs(nthroot(x, 3)^3)))")]
    [InlineData("exp(a*x)", "exp(a * x) / a")]
    [InlineData("a^x", "a^x / ln(a)")]
    public void Where_the_power_rule_with_a_symbol_divides_by_0_is_a_case_of_its_own(string integrand, string integral) =>
        Assert.Equal(integral, Integral(integrand));

    [Theory]
    [InlineData("x^n*ln(x)")]
    [InlineData("x^2*(x + 1)^n")]
    [InlineData("(x^n + 1)^2")]
    [InlineData("x^(n^2 - 2)")]
    [InlineData("x^(a*n)/x + (x + a)^(n + 1/2)")]
    [InlineData("x*(2*x + 1)^(n + a)")]
    public void Powers_with_a_symbol_agree_with_the_numeric_integral(string integrand)
    {
        Expr f = ExprParser.Parse(integrand), antiderivative = f.Integrate("x");
        foreach (double a in new[] { 0, 2 })
        {
            foreach (double n in new[] { -5, -4, -3, -2, -1.5, -1, -0.5, 0, 1, 1.7 })
                Assert.Equal(f.Substitute("n", n).Substitute("a", a).Integrate("x", 0.5, 2),
                    antiderivative.Evaluate(("x", 2), ("n", n), ("a", a)) - antiderivative.Evaluate(("x", 0.5), ("n", n), ("a", a)), 1e-9);
        }
    }

    // Symbols are taken as other than 0, which makes a^2 positive.
    [Theory]
    [InlineData("1/(x^2 + a^2)", "atan(x / a) / a")]
    [InlineData("1/(x^2 - a^2)", "ln(abs((x - a) / (a + x))) / (2a)")]
    [InlineData("1/((x - a)*(x - b))", "ln(abs((x - a) / (x - b))) / (a - b)")]
    [InlineData("1/(a^2*x^2 + b^2)", "atan(a * x / b) / (a * b)")]
    [InlineData("1/(x^2 + a^2 + 1)", "atan(x / sqrt(a^2 + 1)) / sqrt(a^2 + 1)")]
    [InlineData("1/(a*x^2 + a)", "atan(x) / a")]
    [InlineData("1/(x^2 + a^2)^2", "(atan(x / a) / a + x / (a^2 + x^2)) / (2a^2)")]
    [InlineData("x^2/(x^2 + a^2)^2", "atan(x / a) / (2a) - x / (2 * (a^2 + x^2))")]
    [InlineData("x^3/(x^2 + a)^2", "a / (2 * (x^2 + a)) + ln(abs(x^2 + a)) / 2")]
    [InlineData("1/sqrt(a^2 - x^2)", "asin(x / abs(a))")]
    [InlineData("1/sqrt(x^2 + a^2)", "asinh(x / abs(a))")]
    [InlineData("1/sqrt(x^2 + b*x + c)", "ln(abs(b / 2 + x + sqrt(b * x + x^2 + c)))")]
    [InlineData("sqrt(a - x^2)", "a * asin(x / sqrt(a)) / 2 + x * sqrt(-x^2 + a) / 2")]
    [InlineData("x^3/sqrt(x^2 + a^2)", "(x^2 / 3 - 2a^2 / 3) * sqrt(a^2 + x^2)")]
    [InlineData("1/(x*sqrt(x^2 + a^2))", "ln(abs(x / (abs(a) + sqrt(a^2 + x^2)))) / abs(a)")]
    [InlineData("1/(a + b*exp(x))", "ln(abs(b * exp(x) / (a + b * exp(x)))) / a")]
    [InlineData("ln(x^2 + a^2)", "2a * atan(x / a) + x * ln(a^2 + x^2) - 2x")]
    [InlineData("1/(a^2*cos(x)^2 + b^2*sin(x)^2)", "atan(b * tan(x) / a) / (a * b)")]
    public void Quadratics_with_symbols_whose_sign_is_known(string integrand, string integral) =>
        Assert.Equal(integral, Integral(integrand));

    [Theory]
    [InlineData("1/(x^2 - 2*a*x + a^2)", "-1 / (x - a)")]
    [InlineData("1/(x^2 - 2*a*x + a^2)^(3/2)", "(a - x) / (2(a^2 - 2a * x + x^2)^(3/2))")]
    [InlineData("x*sqrt(x^2 - 2*a*x + a^2)", "(a * (x - a) / 2 + (x - a)^2 / 3) * sqrt(a^2 - 2a * x + x^2)")]
    [InlineData("x^2*sqrt(x^2 + 2*x + 1)", "((x + 1)^3 / 4 - 2(x + 1)^2 / 3 + (x + 1) / 2) * sqrt(x^2 + 2x + 1)")]
    public void Perfect_squares(string integrand, string integral) => Assert.Equal(integral, Integral(integrand));

    [Fact]
    public void Without_a_name_the_only_variable()
    {
        Assert.Equal("t^3 / 3", ExprParser.Parse("t^2").Integrate().Print());
        Assert.Throws<InvalidOperationException>(() => ExprParser.Parse("x*y").Integrate());
        Assert.Throws<InvalidOperationException>(() => ExprParser.Parse("5").Integrate());
    }

    // Non-elementary, a denominator whose roots can't be written, a step squared, a quadratic
    // whose sign isn't known, the root of a cubic, and real and imaginary parts without
    // elementary antiderivatives.
    [Theory]
    [InlineData("exp(x^2)")]
    [InlineData("1/(x^5 - x - 1)")]
    [InlineData("floor(x)^2")]
    [InlineData("1/(x^2 + a)")]
    [InlineData("sqrt(1 + x^3)")]
    [InlineData("exp(i*x^2)")]
    public void What_no_rule_fits_throws(string integrand) =>
        Assert.Equal($"No antiderivative of {ExprParser.Parse(integrand).Print()} by x was found.",
            Assert.Throws<NotSupportedException>(() => ExprParser.Parse(integrand).Integrate("x")).Message);

    // Functions of a complex argument whose real and imaginary parts aren't written: atan, ln of an
    // imaginary part that varies, a real root, and powers of what isn't linear or meets the cut.
    [Theory]
    [InlineData("atan(i*x)")]
    [InlineData("ln(x + i*x)")]
    [InlineData("nthroot(x + i, 3)")]
    [InlineData("sqrt(x^2 + i)")]
    [InlineData("(i*x - 1)^(1/2)")]
    public void The_imaginary_unit_elsewhere_throws(string integrand) =>
        Assert.Equal($"No antiderivative of {ExprParser.Parse(integrand).Print()} by x was found: the imaginary unit is integrated only where the integrand splits into real and imaginary parts or is a power of a linear expression.",
            Assert.Throws<NotSupportedException>(() => ExprParser.Parse(integrand).Integrate("x")).Message);

    // With x real, the integrand is u + i v and each part is integrated by the rules of real
    // functions; these threw, since the rules alone gave ln|x + i| for 1/(x + i).
    [Theory]
    [InlineData("1/(x + i)")]
    [InlineData("1/(x^2 + i)")]
    [InlineData("exp(i*x)")]
    [InlineData("x^i")]
    [InlineData("x*exp(i*x)")]
    [InlineData("exp((1 + 2*i)*x)")]
    [InlineData("cos(x + i)")]
    [InlineData("1/(x - 2*i)^2")]
    [InlineData("(x + i)^3")]
    [InlineData("ln(x + i)")]
    [InlineData("abs(x + i)")]
    [InlineData("1/(x^2 + 2*i*x + 2)")]
    [InlineData("sec(x + i)")]
    [InlineData("csc(x - i)")]
    [InlineData("tanh(x + i)")]
    [InlineData("coth(x + i)")]
    [InlineData("tanh(i*x)")]
    [InlineData("tan(x + i)")]
    [InlineData("tan(2*x + i)")]
    [InlineData("cot(x - 2*i)")]
    public void The_real_and_imaginary_parts_are_integrated_apart(string integrand)
    {
        var f = ExprParser.Parse(integrand);
        var derivative = f.Integrate("x").Differentiate("x");

        foreach (double x in new[] { 0.4, 1.3, 2.7, 4.1 })
        {
            var at = new Dictionary<string, ComplexNumber> { ["x"] = x };
            ComplexNumber expected = f.EvaluateComplex(at);
            Assert.True((derivative.EvaluateComplex(at) - expected).Magnitude <= 1e-12 * Math.Max(1, expected.Magnitude));
        }

        Assert.Equal("ln(x^2 + 1) / 2 - i * atan(x)", Integral("1/(x + i)"));
        Assert.Equal("sin(x) - i * cos(x)", Integral("exp(i*x)"));
    }

    // On a line that misses the negative real axis, the cut of the principal power, the power rule
    // holds all along it: sqrt(x + i) as (2/3)(x + i)^(3/2), on both sides of 0. Their real and
    // imaginary parts would be nested roots.
    [Theory]
    [InlineData("sqrt(x + i)")]
    [InlineData("(x + i)^(-3/2)")]
    [InlineData("1/sqrt(2*x - 3*i)")]
    [InlineData("(i*x + 1)^(1/3)")]
    [InlineData("3*i*sqrt(x - i)")]
    [InlineData("sqrt(x + i) + 1/(x + i)")]
    public void Powers_of_a_complex_linear_expression(string integrand)
    {
        var f = ExprParser.Parse(integrand);
        var derivative = f.Integrate("x").Differentiate("x");

        foreach (double x in new[] { -3.1, -0.4, 0.7, 2.3 })
        {
            var at = new Dictionary<string, ComplexNumber> { ["x"] = x };
            ComplexNumber expected = f.EvaluateComplex(at);
            Assert.True((derivative.EvaluateComplex(at) - expected).Magnitude <= 1e-12 * Math.Max(1, expected.Magnitude));
        }

        Assert.Equal("2(x + i)^(3/2) / 3", Integral("sqrt(x + i)"));
    }

    [Fact]
    public void The_imaginary_unit_as_a_constant_factor_or_term()
    {
        Assert.Equal("i * x^2 / 2", Integral("i*x"));
        Assert.Equal("x^2 / 2 + i * x", Integral("x + i"));
        Assert.Equal("i * ln(abs(x))", Integral("i/x"));
        Assert.Equal("-x^2 / 2", Integral("i^2*x"));
    }

    [Fact]
    public void Null_arguments_throw()
    {
        Assert.Throws<ArgumentNullException>(() => ((Expr)null!).Integrate("x"));
        Assert.Throws<ArgumentNullException>(() => ((Expr)null!).Integrate());
        Assert.Throws<ArgumentNullException>(() => ExprParser.Parse("x").Integrate(null!));
    }
}
