using Epsilon.Calculus;
using Epsilon.Core;

namespace Epsilon.Tests.Calculus;

public class NumericIntegrationTests
{
    private const double Inf = double.PositiveInfinity;
    private const double SineIntegralOf1 = 0.946083070367183;
    private const double SineIntegralOf2 = 1.6054129768026948;
    private const double CosineIntegralOf1 = 0.33740392290096813;

    private static double Integrate(string integrand, double a, double b, double tolerance = 1e-10) =>
        ExprParser.Parse(integrand).Integrate(a, b, tolerance);

    private static InvalidOperationException Fails(string integrand, double a, double b, double tolerance = 1e-10) =>
        Assert.Throws<InvalidOperationException>(() => Integrate(integrand, a, b, tolerance));

    [Fact]
    public void Smooth_integrands_to_full_precision()
    {
        Assert.Equal(1.0 / 3, Integrate("x^2", 0, 1), 1e-15);
        Assert.Equal(2, Integrate("sin(x)", 0, Math.PI), 1e-15);
        Assert.Equal(Math.E - 1, Integrate("exp(x)", 0, 1), 1e-15);
        Assert.Equal(2 * Math.PI, Integrate("2*pi", 0, 1), 1e-14);
        Assert.Equal(0.78343051071213440705, Integrate("x^x", 0, 1), 1e-15);
    }

    [Fact]
    public void Infinite_limits()
    {
        Assert.Equal(Math.PI, Integrate("1/(1 + x^2)", -Inf, Inf), 1e-14);
        Assert.Equal(Math.PI, Integrate("1/(1 + (x - 1000)^2)", -Inf, Inf), 1e-13);
        Assert.Equal(1, Integrate("exp(-x)", 0, Inf), 1e-15);
        Assert.Equal(1, Integrate("exp(x)", -Inf, 0), 1e-15);
        Assert.Equal(1, Integrate("1/x^2", 1, Inf), 1e-15);
        Assert.Equal(0.5, Integrate("cos(x)*exp(-x)", 0, Inf), 1e-15);
        Assert.Equal(0, Integrate("0", -Inf, Inf));
    }

    // Halved 30 times, these got down to [0, 9e290] and threw.
    [Fact]
    public void Very_long_finite_intervals()
    {
        Assert.Equal(Math.Sqrt(Math.PI) / 2, Integrate("exp(-x^2)", 0, 1e300), 1e-15);
        Assert.Equal(Math.Sqrt(Math.PI), Integrate("exp(-x^2)", -1e300, 1e300), 1e-14);
        Assert.Equal(Math.PI / 2, Integrate("1/(1 + x^2)", 0, 1e308), 1e-14);
        Assert.Equal(2, Integrate("x^(-1.5)", 1, 1e300), 1e-14);
        Assert.Equal(1, Integrate("1/x^2", -1e300, -1), 1e-14);
        Assert.Equal(-0.5772156649015329, Integrate("ln(x)*exp(-x)", 0, 1e300), 1e-15);
        Assert.Equal(300 * Math.Log(10), Integrate("1/x", 1, 1e300), 1e-12);
    }

    [Fact]
    public void Gaussian_integrals()
    {
        const string Normal = "exp(-x^2/2)/sqrt(2*pi)";
        Assert.Equal(Math.Sqrt(Math.PI), Integrate("exp(-x^2)", -Inf, Inf), 1e-15);
        Assert.Equal(Math.Sqrt(Math.PI) / 2, Integrate("exp(-x^2)", 0, Inf), 1e-15);
        Assert.Equal(Math.Sqrt(Math.PI) / 2, Integrate("x^2*exp(-x^2)", -Inf, Inf), 1e-15);
        Assert.Equal(0, Integrate("x*exp(-x^2)", -Inf, Inf), 1e-15);
        Assert.Equal(0.74682413281242702540, Integrate("exp(-x^2)", 0, 1), 1e-15);

        Assert.Equal(1, Integrate(Normal, -Inf, Inf), 1e-15);
        Assert.Equal(0.68268949213708589717, Integrate(Normal, -1, 1), 1e-15);
        Assert.Equal(0.95449973610364158560, Integrate(Normal, -2, 2), 1e-15);
        Assert.Equal(0.99730020393673981094, Integrate(Normal, -3, 3), 1e-15);
        Assert.Equal(0.024997895148220435, Integrate(Normal, 1.96, Inf), 1e-16);

        Assert.Equal(10000 * Math.Sqrt(2 * Math.PI), Integrate("exp(-x^2/(2*10000^2))", -Inf, Inf), 1e-10);
        Assert.Equal(Math.Sqrt(Math.PI) / 1000, Integrate("exp(-1000000*x^2)", -Inf, Inf), 1e-17);
    }

    // The nodes of an infinite piece far out are too sparse for a peak of width 1, and every
    // value there is 0: these came out 0 before the peaks of exponentials became breakpoints.
    // Next to 1e6 x itself is rounded to 1.2e-10, which sets the accuracy there.
    [Fact]
    public void A_Gaussian_far_from_0_is_split_at_its_peak()
    {
        Assert.Equal(Math.Sqrt(Math.PI), Integrate("exp(-(x - 200)^2)", -Inf, Inf), 1e-14);
        Assert.Equal(Math.Sqrt(Math.PI), Integrate("exp(-(x - 1000)^2)", -Inf, Inf), 1e-13);
        Assert.Equal(Math.Sqrt(Math.PI), Integrate("e^(-(x + 500)^2)", -Inf, Inf), 1e-13);
        Assert.Equal(1, Integrate("exp(-(x - 1e6)^2/(2*3^2))/(3*sqrt(2*pi))", -Inf, Inf), 1e-11);
    }

    // These came out 0 before the zeros of the arguments became breakpoints. A product of two
    // logistic steps, where exp(u) is 1, integrates to w / (1 - e^(-a w)).
    [Fact]
    public void Peaks_and_steps_of_hyperbolic_functions_far_from_0_are_split_at()
    {
        Assert.Equal(0.2, Integrate("sech(10*(x - 1000))^2", -Inf, Inf), 1e-13);
        Assert.Equal(0.2, Integrate("sech(10*(x - 1000))^2", 0, 1e6), 1e-13);
        Assert.Equal(Math.PI / 10, Integrate("1/cosh(10*(x + 1000))", -Inf, 0), 1e-13);
        Assert.Equal(0.2, Integrate("1 - tanh(10*(x - 1000))^2", -Inf, Inf), 1e-13);
        Assert.Equal(1, Integrate("(tanh(10*(x - 1000)) - tanh(10*(x - 1001)))/2", -Inf, Inf), 1e-13);
        Assert.Equal(1 / (1 - Math.Exp(-10)), Integrate("1/((1 + exp(-10*(x - 1000)))*(1 + exp(10*(x - 1001))))", -Inf, Inf), 1e-12);
        Assert.Equal(Math.PI / 2000, Integrate("sech(x^2 - 1e6)", 0, Inf), 1e-13);
    }

    [Fact]
    public void Reversed_limits_negate_and_equal_limits_give_zero()
    {
        Assert.Equal(-1.0 / 3, Integrate("x^2", 1, 0), 1e-15);
        Assert.Equal(-1, Integrate("exp(-x)", Inf, 0), 1e-15);
        Assert.Equal(0, Integrate("1/x", 2, 2));
    }

    // The distance to a singular end is exact down to the smallest double: these lost up to 4e-7 before.
    [Fact]
    public void Singularities_at_the_limits()
    {
        Assert.Equal(-1, Integrate("ln(x)", 0, 1), 1e-15);
        Assert.Equal(-4, Integrate("ln(x)/sqrt(x)", 0, 1), 1e-14);
        Assert.Equal(2, Integrate("ln(x)^2", 0, 1), 1e-14);
        Assert.Equal(10, Integrate("x^(-0.9)", 0, 1), 1e-13);
        Assert.Equal(Math.Sqrt(Math.PI), Integrate("exp(-x)/sqrt(x)", 0, Inf), 1e-14);
    }

    // Shifted to the end symbolically, (1 - x) next to 1 is the distance itself, and
    // 1 - x^2 expands to 2d - d^2.
    [Fact]
    public void Singularities_at_nonzero_limits()
    {
        Assert.Equal(2, Integrate("(1 - x)^(-1/2)", 0, 1), 1e-14);
        Assert.Equal(Math.PI, Integrate("1/sqrt(1 - x^2)", -1, 1), 1e-13);
        Assert.Equal(Math.PI, Integrate("1/sqrt(x*(1 - x))", 0, 1), 1e-14);
        Assert.Equal(-Math.PI / 2 * Math.Log(2), Integrate("ln(cos(x))", 0, Math.PI / 2), 1e-14);
    }

    // These came out 8.747 for 9, off by 0.4%, and 5.99998 for 6.
    [Fact]
    public void Singularities_inside_the_interval()
    {
        Assert.Equal(9, Integrate("abs(x)^(-2/3)", -1, 8), 1e-14);
        Assert.Equal(2 * Math.Sqrt(0.3) + 2 * Math.Sqrt(0.7), Integrate("abs(x - 0.3)^(-1/2)", 0, 1), 1e-14);
        Assert.Equal(6, Integrate("abs(x)^(-2/3)", -1, 1), 1e-14);
        Assert.Equal(6, Integrate("1/sqrt(abs(x))", -1, 4), 1e-14);
        Assert.Equal(2 * SineIntegralOf1, Integrate("sin(x)/x", -1, 1), 1e-15);
    }

    [Fact]
    public void Kinks_and_jumps()
    {
        Assert.Equal(2.5, Integrate("abs(x)", -1, 2), 1e-15);
        Assert.Equal(0.25, Integrate("min(x, 1 - x)", 0, 1), 1e-15);
        Assert.Equal(17.0 / 6, Integrate("max(x, x^2)", 0, 2), 1e-14);
        Assert.Equal(1.0 / 3, Integrate("sign(x - 1/3)", 0, 1), 1e-15);
        Assert.Equal(4.5, Integrate("floor(x)", 0, 3.5), 1e-14);
        Assert.Equal(2, Integrate("round(x)", 0, 2), 1e-14);
        Assert.Equal(49.5, Integrate("floor(100*x)", 0, 1), 1e-12);
    }

    // The 200 steps root finding takes by default missed most of the 318 zeros of sin(x) on
    // [0, 1000]: the first took 24 s, and the second threw.
    [Fact]
    public void Kinks_and_jumps_of_an_oscillation_on_a_long_interval()
    {
        double rest = 1000 - 318 * Math.PI;
        Assert.Equal(636 + 1 - Math.Cos(rest), Integrate("abs(sin(x))", 0, 1000), 1e-12);
        Assert.Equal(rest, Integrate("sign(sin(x))", 0, 1000), 1e-12);
        Assert.Equal((2 * 3183 + 1 - Math.Cos(10000 - 3183 * Math.PI)) / 10000, Integrate("abs(sin(10000*x))", 0, 1), 1e-13);
    }

    [Fact]
    public void A_sharp_peak_is_found_by_halving_the_interval()
    {
        Assert.Equal(2000 * Math.Atan(1000), Integrate("1/(x^2 + 1e-6)", -1, 1), 1e-10);
        Assert.Equal(1000 * (Math.Atan(877) + Math.Atan(1123)), Integrate("1/((x - 0.123)^2 + 1e-6)", -1, 1), 1e-10);
    }

    // Half-lines split again and again out to where the integrand is 1e-16 of the integral: the
    // last piece got 2^-30 of the share of the tolerance, and these threw. The integrals of |f|
    // are 50 and 64.
    [Fact]
    public void A_slowly_decaying_tail_is_split_until_it_is_negligible()
    {
        Assert.Equal(50 - 0.01 / 8.0002, Integrate("sin(x)^2*exp(-x/100)", 0, Inf), 5e-9);
        Assert.Equal(50 - 0.01 / 8.0002, Integrate("sin(x)^2*exp(x/100)", -Inf, 0), 5e-9);
        Assert.Equal(0.01 / 1.0001, Integrate("cos(x)*exp(-x/100)", 0, Inf), 6e-9);
    }

    // The last three threw: beyond 711 they are inf/inf or 0 * inf, but their terms are 0 from
    // 355 or 745 on. Where the terms haven't died out, a value that isn't real still throws.
    [Fact]
    public void Under_and_overflow_far_out_cut_tails_short()
    {
        Assert.Equal(Math.Exp(-1), Integrate("exp(-1/x)/x^2", 0, 1), 1e-15);
        Assert.Equal(2, Integrate("x^2*exp(-x)", 0, Inf), 1e-14);
        Assert.Equal(Math.PI / Math.Sqrt(2), Integrate("cosh(x)/cosh(2*x)", -Inf, Inf), 1e-14);
        Assert.Equal(Math.PI / 4, Integrate("sinh(x)/sinh(2*x)", 0, Inf), 1e-15);
        Assert.Equal(1, Integrate("x^100*exp(-x)", 0, Inf) / 9.332621544394415e157, 1e-14);

        Assert.Equal("The integrand is not a real number at x = 1001.", Fails("sqrt(1000 - x)*exp(-x/10)", 0, Inf).Message);
    }

    // These came out finite: 38.01, 32.2, 7e-15, 2.3e12 and 2e14; tan(x) on [0, 2] was -4.31.
    [Theory]
    [InlineData("1/x", 0, 1, "x = 0")]
    [InlineData("1/x", 1, Inf, "infinity")]
    [InlineData("1/x", -1, 1, "x = 0")]
    [InlineData("sin(x)", 0, Inf, "infinity")]
    [InlineData("1", -Inf, Inf, "-infinity")]
    [InlineData("1/x^2", -1, 1, "x = 0")]
    [InlineData("tan(x)", 0, 2, "x = 1.5707963267948966")]
    [InlineData("tan(x)", 0, Math.PI / 2, "x = 1.5707963267948966")]
    [InlineData("x^(-0.999)", 0, 1, "x = 0")]
    public void Divergent_integrals_throw(string integrand, double a, double b, string where) =>
        Assert.Equal($"The integral diverges at {where}, or converges there too slowly for double precision.",
            Fails(integrand, a, b).Message);

    // These are 0 far out, where a power of x overflows, and came out as 355.5, 355.5 and 237.4.
    [Theory]
    [InlineData("1/sqrt(x^2 + 1)", 0, Inf, "infinity")]
    [InlineData("1/sqrt(x^2 + 1)", -Inf, 0, "-infinity")]
    [InlineData("1/nthroot(x^3 + 1, 3)", 0, Inf, "infinity")]
    public void A_divergent_integrand_that_rounds_to_0_far_out_throws(string integrand, double a, double b, string where) =>
        Assert.Equal($"The integral diverges at {where}, or converges there too slowly for double precision.",
            Fails(integrand, a, b).Message);

    [Fact]
    public void Divergence_is_found_at_any_tolerance()
    {
        Fails("1/x", 0, 1, tolerance: 0.99);
        Fails("tan(x)", 0, 2, tolerance: 0.9);
    }

    // These took up to 43 s and threw, or were reported divergent as sin(x)/x was.
    [Fact]
    public void Oscillating_integrands_towards_an_infinity()
    {
        Assert.Equal(Math.PI / (2 * Math.E), Integrate("cos(x)/(1 + x^2)", 0, Inf), 1e-15);
        Assert.Equal(Math.PI / Math.E, Integrate("cos(x)/(1 + x^2)", -Inf, Inf), 1e-15);
        Assert.Equal(Math.PI / (2 * Math.E), Integrate("x*sin(x)/(1 + x^2)", 0, Inf), 1e-15);
        Assert.Equal(Math.Sin(1) - CosineIntegralOf1, Integrate("sin(x)/x^2", 1, Inf), 1e-15);
        Assert.Equal(2 + Math.Sin(1) - CosineIntegralOf1, Integrate("(2 + sin(x))/x^2", 1, Inf), 1e-14);
        Assert.Equal(0.5, Integrate("cos(x)*exp(-x)", 0, Inf), 1e-15);
        Assert.Equal(0.42443638350202229593, Integrate("sin(x)*exp(-x^2)", 0, Inf), 1e-15);
    }

    [Fact]
    public void Integrals_that_converge_only_as_the_waves_cancel()
    {
        Assert.Equal(Math.PI / 2, Integrate("sin(x)/x", 0, Inf), 1e-15);
        Assert.Equal(Math.PI / 2, Integrate("sin(x)/x", -Inf, 0), 1e-15);
        Assert.Equal(Math.PI, Integrate("sin(x)/x", -Inf, Inf), 1e-15);
        Assert.Equal(Math.PI / 2, Integrate("sin(pi*x)/x", 0, Inf), 1e-15);
        Assert.Equal(Math.Sqrt(Math.PI / 2), Integrate("sin(x)/sqrt(x)", 0, Inf), 1e-15);
        Assert.Equal(Math.Sqrt(Math.PI / 2), Integrate("cos(x)/sqrt(x)", 0, Inf), 1e-15);
        Assert.Equal(Math.PI / 4, Integrate("sin(x)^3/x", 0, Inf), 1e-15);
        Assert.Equal(0, Integrate("sin(x)*cos(2*x)/x", 0, Inf), 1e-15);
        Assert.Equal(Math.PI / 2, Integrate("sin(x)*cos(2*x/3)/x", 0, Inf), 1e-15);
    }

    // The mean over a period and the parts of the rest by the harmonics: sin(x)^2 is
    // 1/2 - cos(2x)/2, and exp(cos(x)) sin(x) has every harmonic, with Bessel's I_k(1) in them.
    [Fact]
    public void Integrands_with_a_mean_and_harmonics()
    {
        Assert.Equal(Math.PI / 2, Integrate("sin(x)^2/x^2", 0, Inf), 1e-15);
        Assert.Equal(Math.Sin(1) * Math.Sin(1) + Math.PI / 2 - SineIntegralOf2, Integrate("sin(x)^2/x^2", 1, Inf), 1e-15);
        Assert.Equal(500 - 0.0005 / 4.000001, Integrate("sin(x)^2*exp(-x/1000)", 0, Inf), 1e-12);
        Assert.Equal(Math.PI / 2 * (1.2660658777520084 + 0.5651591039924850), Integrate("exp(cos(x))*sin(x)/x", 0, Inf), 1e-9);
    }

    // Far out x is rounded to more than the phase may be, so the phase is counted apart. The
    // nodes of the first period next to 1e8 are rounded to 1.5e-8, which leaves about 1e-8 of
    // the value, 4e-17. The exact values from the asymptotic series.
    [Fact]
    public void Oscillating_tails_far_from_0()
    {
        static double Tail(double x) =>
            Math.Cos(x) / x * (1 - 2 / (x * x) + 24 / Math.Pow(x, 4)) + Math.Sin(x) / (x * x) * (1 - 6 / (x * x));

        Assert.Equal(Tail(1e4), Integrate("sin(x)/x", 1e4, Inf), 1e-16);
        Assert.Equal(Tail(1e8), Integrate("sin(x)/x", 1e8, Inf), 1e-16);
    }

    // Split ever further out, the last of these took 3 minutes and the first 7 before they threw;
    // now they throw within a second. With a decaying exponential they converge all the same
    // (the first value from Simpson's rule, the second 1/(2 sqrt(2))).
    [Fact]
    public void An_oscillation_that_is_not_taken_apart()
    {
        Assert.Equal(0.2705135801622141, Integrate("sin(x^2)*exp(-x)", 0, Inf), 1e-14);
        Assert.Equal(Math.Sqrt(2) / 4, Integrate("sin(x)*sin(sqrt(2)*x)*exp(-x)", 0, Inf), 1e-15);

        foreach (string integrand in new[] { "sin(x^2)/x^2", "sin(x)*sin(sqrt(2)*x)/x^2" })
            Assert.StartsWith("The integrand oscillates towards an infinity in a way that isn't taken apart yet",
                Fails(integrand, 1, Inf).Message);
    }

    [Theory]
    [InlineData("sin(x)", 0)]
    [InlineData("x*sin(x)", 0)]
    [InlineData("cos(x)*ln(x)", 1)]
    [InlineData("sin(x)*(1 + 100/x)", 1)]
    [InlineData("sin(x)^2/x", 1)]
    [InlineData("(0.5 + sin(x))/x", 1)]
    public void Oscillating_integrals_that_diverge_throw(string integrand, double a) =>
        Assert.Equal("The integral diverges at infinity, or converges there too slowly for double precision.",
            Fails(integrand, a, Inf).Message);

    [Fact]
    public void An_integrand_that_is_not_real_throws()
    {
        Assert.Equal("The integrand is not a real number at x = -0.5.", Fails("sqrt(x)", -1, 1).Message);
        Assert.Equal("The integrand is not a real number at x = -0.5.", Fails("ln(x)", -1, 1).Message);
        Assert.Equal("The integrand is not a real number at x = 1.5.", Fails("sqrt(1 - x^2)", 0, 2).Message);
    }

    // The double nearest pi isn't pi: x next to it can't come closer to the singularity than
    // its rounding, which leaves about 1e-8 out of reach.
    [Fact]
    public void A_singularity_at_a_point_that_is_not_a_double_limits_the_accuracy()
    {
        const double Exact = 5.244115108584239;
        Assert.StartsWith("The integrand is singular next to x = 3.141592653589793, at a point that isn't a double",
            Fails("1/sqrt(sin(x))", 0, Math.PI).Message);

        Assert.Equal(Exact, Integrate("1/sqrt(sin(x))", 0, Math.PI, tolerance: 1e-6), 1e-7);
        Assert.StartsWith("The integrand is singular next to x = 1.189207115002721, at a point that isn't a double",
            Fails("1/sqrt(abs(x^4 - 2))", 0, 2).Message);
    }

    // sin(x) - 1/2 and x^3 - 2 are 0 at the doubles their roots are found at, which threw as
    // infinite there and as not converging. The values from substitutions that leave no
    // singularity, s^2 = t.
    [Fact]
    public void A_singularity_the_double_next_to_it_is_infinite_at_limits_the_accuracy()
    {
        Assert.StartsWith("The integrand is singular next to x = 0.5235987755982989, at a point that isn't a double",
            Fails("1/sqrt(abs(sin(x) - 0.5))", 0, 1).Message);
        Assert.StartsWith("The integrand is singular next to x = 1.2599210498948732, at a point that isn't a double",
            Fails("1/sqrt(abs(x^3 - 2))", 0, 2).Message);

        Assert.Equal(3.05086154427197, Integrate("1/sqrt(abs(sin(x) - 0.5))", 0, 1, tolerance: 1e-6), 1e-7);
        Assert.Equal(1.9704294899050203, Integrate("1/sqrt(abs(x^3 - 2))", 0, 2, tolerance: 1e-6), 1e-7);
        Assert.Equal(0.7081404903365391, Integrate("ln(abs(x^3 - 2))", 0, 2), 1e-13);
        Assert.Equal("The integral diverges at x = 1.2599210498948732, or converges there too slowly for double precision.",
            Fails("1/(x^3 - 2)", 0, 2).Message);
    }

    // Zeros of sines and cosines of linear arguments and roots of quadratics are exact points,
    // and next to them the integrand is shifted symbolically, sin(pi + d) to -sin(d): these threw
    // as singular at points that aren't doubles. The values from substitutions that leave no
    // singularity, s^2 = t for 1/sqrt(sin(t)).
    [Fact]
    public void Singularities_at_exact_points_that_are_not_doubles()
    {
        const double Lemniscate = 2.622057554292119;   // the integral of 1/sqrt(sin(x)) over [0, pi/2]
        Assert.Equal(Math.PI / 2 + Math.Acosh(Math.Sqrt(2)), Integrate("1/sqrt(abs(x^2 - 2))", 0, 2), 1e-13);
        Assert.Equal(Math.PI / 2 + Math.Asin(1 / Math.Sqrt(5)) + Math.Acosh(Math.Sqrt(5)), Integrate("1/sqrt(abs(x^2 - x - 1))", 0, 3), 1e-13);
        Assert.Equal(5.61161034744466, Integrate("abs(x^2 - 2)^(-1/3)", -3, 3), 1e-14);
        Assert.Equal(7.120606397869798, Integrate("1/sqrt(abs(sin(x)))", 0, 4), 1e-14);
        Assert.Equal(5.080771852413529, Integrate("1/sqrt(abs(sin(2*x + 1)))", 0, 3), 1e-14);
        Assert.Equal(Lemniscate + 2.4802275069959303, Integrate("1/sqrt(abs(cos(x)))", 0, 3), 1e-14);
        Assert.Equal(1669.6344353647983, Integrate("1/sqrt(abs(sin(x)))", 0, 1000), 1e-11);
        Assert.Equal(1000 - 318 * Math.PI, Integrate("sign(sin(x))", 0, 1000), 1e-14);
    }

    // Next to 1000 x is rounded to 2e-13, and a peak 1e-5 wide there lost 3e-10 to it. The first
    // threw as singular, the third as divergent, the fifth for an accuracy of 1.4e-5; the
    // Gaussian lost 4e-10 silently.
    [Fact]
    public void A_narrow_peak_next_to_a_rounded_x_is_measured_from_the_end()
    {
        Assert.Equal(Math.PI / 1e5, Integrate("1/(1 + 1e10*(x - 1000)^2)", -Inf, Inf), 1e-19);
        Assert.Equal(2 * Math.Atan(1e8) / 1e5, Integrate("1/(1 + 1e10*(x - 1000)^2)", 0, 2000), 1e-19);
        Assert.Equal(Math.PI / 1e10, Integrate("1/(1 + 1e20*(x - 1000)^2)", -Inf, Inf), 1e-24);
        Assert.Equal(Math.Sqrt(Math.PI / 1e10), Integrate("exp(-1e10*(x - 1000)^2)", -Inf, Inf), 1e-19);
        Assert.Equal(Math.Log(1e-9 / 1.000000001), Integrate("1/(x - 1.000000001)", 0, 1), 1e-13);
    }

    [Fact]
    public void A_short_piece_far_from_0_is_measured_from_its_ends()
    {
        const double OneSigma = 0.6826894921370859;
        Assert.Equal(OneSigma, Integrate("exp(-(x - 1e8)^2/(2*0.25))/(0.5*sqrt(2*pi))", 1e8 - 0.5, 1e8 + 0.5), 1e-15);
        Assert.Equal(OneSigma, Integrate("exp(-(x - 1e12)^2/2)/sqrt(2*pi)", 1e12 - 1, 1e12 + 1), 1e-15);
        Assert.Equal(1.0 / 3, Integrate("(x - 1e8)^2", 1e8, 1e8 + 1), 1e-15);
        Assert.Equal(Math.Sin(1), Integrate("cos(x - 1e8)", 1e8, 1e8 + 1), 1e-15);
    }

    // The interval is split where a polynomial turns, here where 1/(1 + 1e10 (x - 1000)^2) peaks:
    // on [-1e300, 1e300] the nodes passed by the peaks and gave 0, and on [0, 1e6] it was found
    // only where the grid of a scan for roots happened to bracket it. The turns of x^3 - 2 are looked
    // for within Cauchy's bound. Its value from Gauss-Legendre over pieces down to 1e-13 wide
    // around 2^(1/3), with (c + t)^3 - 2 = 3c^2 t + 3c t^2 + t^3.
    [Fact]
    public void A_narrow_peak_of_a_rational_function_is_found_on_an_interval_of_any_length()
    {
        Assert.Equal(Math.PI / 1e5, Integrate("1/(1 + 1e10*(x - 1000)^2)", -1e300, 1e300), 1e-19);
        Assert.Equal((Math.PI / 2 + Math.Atan(1e8)) / 1e5, Integrate("1/(1 + 1e10*(x - 1000)^2)", 0, 1e300), 1e-19);
        Assert.Equal((Math.Atan(1e5 * (1e6 - 1000)) + Math.Atan(1e8)) / 1e5, Integrate("1/(1 + 1e10*(x - 1000)^2)", 0, 1e6), 1e-19);
        Assert.Equal(Math.PI, Integrate("1/(1 + x^2)", -1e300, 1e300), 1e-14);
        Assert.Equal(Math.PI, Integrate("1/(1 + (x - 1000)^2)", -1e300, 1e300), 1e-13);
        Assert.Equal(6.596943886463162e-06, Integrate("1/(1 + 1e10*(x^3 - 2)^2)", 0, 1e6), 1e-16);
    }

    [Fact]
    public void A_region_too_irregular_to_converge_throws() =>
        Assert.StartsWith("The integral over [0, ", Fails("sin(1/x)", 0, 1).Message);

    [Fact]
    public void The_variable_by_name_or_the_only_one()
    {
        var f = ExprParser.Parse("exp(-t^2)");

        Assert.Equal(Math.Sqrt(Math.PI), f.Integrate("t", -Inf, Inf), 1e-15);
        Assert.Equal(f.Integrate("t", -Inf, Inf), f.Integrate(-Inf, Inf));
        Assert.Equal(2, ExprParser.Parse("3").Integrate("t", 0, 2.0 / 3), 1e-15);
    }

    // piecewise(1, 0 < x < 1, 0) over [-10, 10] was 0, and a jump at 1/3 threw.
    [Theory]
    [InlineData("piecewise(1, 0 < x < 1, 0)", -10, 10, 1)]
    [InlineData("piecewise(1, 1000 < x < 1001, 0)", -Inf, Inf, 1)]
    [InlineData("piecewise(1, x < 1/3, 2)", 0, 1, 5.0 / 3)]
    [InlineData("piecewise(x, x < sqrt(2), 0)", 0, 2, 1)]
    [InlineData("piecewise(1, x^2 < 2, 0)", 0, 5, 1.4142135623730951)]
    [InlineData("piecewise(1, abs(x - 3.0217) < 1/1000, 0)", 0, 10, 0.002)]
    [InlineData("piecewise(1, exp(x) > 2, 0)", 0, 1, 0.3068528194400547)]
    [InlineData("piecewise(1, sin(x) > 0, 0)", 0, 4 * Math.PI, 2 * Math.PI)]
    [InlineData("sin(piecewise(1, x < 1/3, 2))", 0, 1, 0.8866886128197533)]
    [InlineData("piecewise(piecewise(1, x < 1/2, 2), x < 3/4, 3)", 0, 1, 1.75)]
    [InlineData("piecewise(1/sqrt(x), x > 0, 0)", -1, 1, 2)]
    [InlineData("piecewise(exp(-x), x > 0, exp(x))", -Inf, Inf, 2)]
    [InlineData("piecewise(sin(x)/x, x != 0, 1)", -1, 1, 2 * SineIntegralOf1)]
    [InlineData("piecewise(7, x = 1, x)", 0, 2, 2)]
    public void Given_by_cases(string integrand, double a, double b, double integral) =>
        Assert.Equal(integral, Integrate(integrand, a, b), 1e-11);

    [Fact]
    public void Given_by_cases_and_undefined_between_the_limits()
    {
        Fails("piecewise(x, x > 0)", -1, 1);
        Fails("piecewise(x, x > 2, x, x < 1)", 0, 3);
        Fails("piecewise(1/x, x > 0, 0)", -1, 1);
    }

    // A derivative is undefined where a step jumps or two cases meet, and the integral of it is
    // what the function changes by between its jumps.
    [Theory]
    [InlineData("floor(x)", 0, 3, 0)]
    [InlineData("x*floor(x)", 0, 3, 3)]
    [InlineData("x*floor(x - 4)", -1, 1, -9)]
    [InlineData("round(x)*x", 0, 2, 2)]
    [InlineData("sign(x)", -1, 1, 0)]
    [InlineData("max(x, 1)", 0, 3, 2)]
    [InlineData("min(x^2, x)", 0, 2, 2)]
    [InlineData("max(sin(x), cos(x))", 0, 2, -0.09070257317431829)]
    [InlineData("min(x^3, cos(x))", 0, 1, 0.5403023058681398)]
    [InlineData("piecewise(x^2, x < 1, 3)", 0, 2, 1)]
    public void Of_derivatives_undefined_at_a_point(string expr, double a, double b, double integral) =>
        Assert.Equal(integral, ExprParser.Parse(expr).Differentiate("x").Integrate("x", a, b), 1e-11);

    [Fact]
    public void Arguments_are_checked()
    {
        var f = ExprParser.Parse("x^2");

        Assert.Throws<ArgumentException>(() => f.Integrate(double.NaN, 1));
        Assert.Throws<ArgumentException>(() => f.Integrate(0, double.NaN));
        foreach (double tolerance in new[] { 0, 1, -1e-10, double.NaN })
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Integrate(0, 1, tolerance));

        Assert.Throws<ArgumentException>(() => ExprParser.Parse("a*x").Integrate("x", 0, 1));
        Assert.Throws<InvalidOperationException>(() => ExprParser.Parse("a*x").Integrate(0, 1));
        Assert.Throws<ArgumentNullException>(() => ((Expr)null!).Integrate(0, 1));
        Assert.Throws<ArgumentNullException>(() => f.Integrate(null!, 0, 1));
    }
}
