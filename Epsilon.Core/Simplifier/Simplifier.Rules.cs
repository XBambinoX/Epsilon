namespace Epsilon.Core;

public static partial class Simplifier
{
    // Sums never get here: SimplifySum handles a whole Add/Subtract chain at once.
    private static Expr ApplyRules(Expr expr, Assumptions assumptions, SimplifyMode mode, SimplifyCache cache)
    {
        Expr combinedProduct = CombineProductFactors(expr, assumptions, mode);
        if (!combinedProduct.Equals(expr))
            return combinedProduct.Canonicalize();

        switch (expr)
        {
            case Negate(Negate(var a)):
                return a;

            // -(a - b) = b - a: a minus in front of a sum goes into its terms.
            case Negate(var sum) when sum is Add or Subtract:
                return Negated(sum);

            // -(-2/y) = 2/y, -(-y/2) = y/2: the minus cancels the sign of the numerator.
            case Negate(Divide(var n, var d)) when ConstantFactor(n).Sign < 0:
                return -n / d;

            // Constant folding, 1 * x and equal-base merging for products are all done by
            // CombineProductFactors above; only 0 * x is deliberately left to this rule.
            case Multiply(var l, var r) when (IsZero(l) ? r : IsZero(r) ? l : null) is { } other && DefinedForDomain(other, assumptions, mode):
                return 0;

            case Divide(Constant a, Constant b) when !b.Value.IsZero:
                return a.Value / b.Value;

            case Divide(var n, var d) when WithoutCommonFactors(n, d, assumptions, mode, cache) is { } cancelled:
                return cancelled;

            case Divide(var n, var d) when WithoutPolynomialFactors(expr, n, d, assumptions, mode, cache) is { } divided:
                return divided;

            // 1/(1 + 1/x) = x/(x + 1), 1/((y^2/z^2 + 1) z) = z/(y^2 + z^2): a sum with fractions in
            // a denominator goes over its common denominator L, which moves up. The quotient wasn't
            // defined where L = 0, so Strict mode needs L provably nonzero.
            case Divide(var n, var d) when WithoutFractionsBelow(n, d, assumptions, mode) is { } cleared:
                return cleared;

            // 0 / d = 0 - enlarges the domain by the zeros of d, so Strict mode needs d provably
            // nonzero. Never applies to a literal 0/0, in either mode.
            case Divide(var n, var d) when IsZero(n) && NonZeroForDomain(d, assumptions, mode) && DefinedForDomain(d, assumptions, mode):
                return 0;

            case Divide(var n, var d) when IsOne(d):
                return n;

            case Divide(var n, var d) when InLowestTerms(n, d, assumptions, mode, cache) is { } reduced:
                return reduced;

            // 1/i = i^-1 = -i: an i in the denominator moves up with a minus sign, a/(b*i) = -a*i/b.
            case Divide(var a, var d) when WithoutImaginaryUnit(d) is { } rest:
                return IsOne(rest) ? -(a * Expr.I) : -(a * Expr.I) / rest;

            // i^2 = -1, and on with period 4: i^3 = -i, i^4 = 1, i^-1 = -i.
            case Power(ImaginaryUnit, Constant e) when e.Value.IsInteger:
                return ImaginaryUnitPower(e.Value.Numerator);

            // Exponent p/q: exact result only if b is a perfect q-th power, 8^(2/3) = 4.
            // NOT approximated via Math.Pow - an inexact root stays symbolic rather than
            // silently becoming a "precise-looking" but wrong Rational. Negative bases are
            // left alone too: Power is the principal value, unlike the real-valued NthRoot. So is
            // 0^(-1), a division by zero.
            case Power(Constant b, Constant e)
                when !(b.Value.IsZero && e.Value.Sign < 0) &&
                     System.Numerics.BigInteger.Abs(e.Value.Numerator) <= MaxExactRootPower &&
                     TryExactRoot(b.Value, e.Value.Denominator, out Rational rootValue):
                return rootValue.Pow((int)e.Value.Numerator);

            // b^(p/2) = b^((p-1)/2) * sqrt(b), for ExactValues to work out: 2^(3/2) = 2sqrt(2).
            case Power(Constant b, Constant e)
                when b.Value.Sign > 0 && e.Value.Denominator == 2 &&
                     System.Numerics.BigInteger.Abs(e.Value.Numerator) <= MaxExactRootPower:
                return b.Value.Pow((int)((e.Value.Numerator - 1) / 2)) * new Sqrt(b);

            case Power(var b, var e) when IsZero(e) && DefinedForDomain(b, assumptions, mode):
                return 1;

            case Power(var b, var e) when IsOne(e):
                return b;

            case Power(var b, var e) when IsZero(b) && e.IsProvablyPositive(assumptions) && DefinedForDomain(e, assumptions, mode):
                return 0;

            // u^(1/2) is written sqrt(u), so that one value has one form: sqrt(y) - y^(1/2) = 0.
            case Power(var b, Constant e) when e.Value == Half:
                return new Sqrt(b);

            case Power(Power(var b, var e1), var e2):
                return CollapsedPower(expr, b, e1, e2, assumptions, mode);

            // Gains a < 0. The two rules for a square and a root skip a^1, which would send a factor
            // into the cases of a Piecewise.
            case Power(Sqrt(var a), Constant e) when e.Value == 2 && NonNegativeForDomain(a, assumptions, mode):
                return a;

            case Sqrt(Power(var b, Constant e)) when e.Value == 2:
                return b.IsProvablyNonNegative(assumptions) ? b : new Abs(b);

            // sqrt(x)^3 = x^(3/2), on the same terms as (x^(1/2))^3.
            case Power(Sqrt(var b), var e2) when b is not Constant:
                return CollapsedPower(expr, b, Half, e2, assumptions, mode);

            // sqrt(sqrt(x)) = x^(1/4), sqrt(x^(3/2)) = x^(3/4): a root of a root, as (x^(1/2))^(1/2).
            case Sqrt(var a) when a is Sqrt(not Constant) or Power(not Constant, Constant { Value.IsInteger: false }):
                var (rootBase, rootExponent) = AsPower(a);
                return CollapsedPower(expr, rootBase, rootExponent, Half, assumptions, mode);

            // Still reachable: when CombineProductFactors may not add the exponents (Strict mode,
            // x^(1/2) * x^(1/2) would gain x < 0), the equal factors are squared as a whole instead.
            case Multiply(var b1, var b2) when b1.Equals(b2) && b1 is not Constant:
                return b1.Pow(2);

            case Multiply(Divide(var a, var b), Divide(var c, var d)):
                return a * c / (b * d);

            case Multiply(Divide(var a, var b), var c):
                return a * c / b;

            case Multiply(var c, Divide(var a, var b)):
                return c * a / b;

            case Divide(Divide(var a, var b), var c):
                return a / (b * c);

            // a / (b/c) = a*c / b; the left side is undefined where c = 0, the right side isn't.
            case Divide(var a, Divide(var b, var c)) when NonZeroForDomain(c, assumptions, mode):
                return a * c / b;

            case Divide(var n, var d) when QuotientOfPowers(n, d, assumptions, mode) is { } quotient:
                return quotient;

            // sin(x)^2 + cos(x)^2 = 1, sec(x)^2 - tan(x)^2 = 1, csc(x)^2 - cot(x)^2 = 1 and their
            // variants live in SimplifySum, where the whole sum is visible at once.

            // ln(exp(a)) = a, ln(exp(u) * R) = u + ln(R), ln(R / exp(u)) = ln(R) - u: exp(u) > 0 for
            // real u, so both sides are defined for the same R. ln(e / (e + 1)) = 1 - ln(e + 1).
            case Ln(var a) when ExponentialsOutside(a) is { } taken:
                return taken;

            // exp(ln(u)) = u, exp(c ln(u)) = u^c and exp(x + ln(y)) = exp(x) * y, where u, y > 0.
            case Exp or Power(EulerNumber, _) when WithoutLogarithms(expr.Children[^1], assumptions, mode) is { } product:
                return product;

            case Divide(var n, var d) when SineOverCosine(n, d) is { } ratio:
                return ratio;

            // Only where both are defined: sin(x) != 0 and cos(x) != 0.
            case Multiply(Cot(var x), Tan(var y))
                when x.Equals(y) && NonZeroForDomain(new Sin(x), assumptions, mode) && NonZeroForDomain(new Cos(x), assumptions, mode):
                return 1;

            // Exact perfect-square root; not a perfect square stays symbolic (falls through).
            case Sqrt(Constant c) when TryExactRoot(c.Value, 2, out Rational sqrtValue):
                return sqrtValue;

            // sqrt(4cosh(t)^2) = 2cosh(t), sqrt(x^4) = x^2: even powers leave the root where the
            // rest is known to be >= 0. Otherwise sqrt(-2x^2), defined at x = 0, would not be.
            case Sqrt(var a) when SquaresOutside(a, assumptions) is { } taken:
                return taken;

            // sqrt(pi/4) = sqrt(pi)/2, sqrt(8x) = 2sqrt(2x): the square factors of the number
            // leave the root; a denominator isn't moved into it, so sqrt(pi/2) stays.
            case Sqrt(var a) when a is not Constant && ExtractCoefficient(a) is var (c, rest) && SquareFactor(c) is { } square:
                Rational left = c / (square * square);
                Expr inside = left.Numerator.IsOne ? rest : new Rational(left.Numerator) * rest;
                return ExactValues.Times(square, new Sqrt(left.IsInteger ? inside : inside / new Rational(left.Denominator)));

            // Exact real n-th root; anything inexact stays symbolic (falls through).
            case NthRoot(Constant c, Constant n) when TryExactRealRoot(c.Value, n.Value, out Rational nthRootValue):
                return nthRootValue;

            // sin(pi/6) = 1/2, asin(1/2) = pi/6, sqrt(8) = 2sqrt(2), ln(1) = 0 and similar.
            case var _ when ExactValues.TryEvaluate(expr, out Expr? exact):
                return exact;

            // 1/(sqrt(3) + 2) = 2 - sqrt(3): a number over a + b sqrt(d) times the conjugate.
            case Divide(var n, var d)
                when QuadraticSurd.Of(n) is { } top && QuadraticSurd.Of(d) is { B.IsZero: false } bottom && top / bottom is { } quotient:
                return quotient.ToExpr();

            // (sqrt(2) - 1)(sqrt(2) + 1) = 1: products and powers of such numbers, where that is shorter.
            case Multiply(var l, var r) when (l is Add or Subtract || r is Add or Subtract) && ShorterSurd(expr) is { } worked:
                return worked;

            case Power(Add or Subtract, _) when ShorterSurd(expr) is { } worked:
                return worked;

            // ln(1/2) = -ln(2), ln(9) = 2ln(3), ln(4/9) = 2ln(2/3); ln(2/3) and ln(6) stay.
            case Ln(Constant c) when c.Value.Sign > 0 && LogarithmOfRational(c.Value) is { } log:
                return log;

            case Abs(var a) when QuadraticSurd.Of(a) is { } surd:
                return surd.Abs.ToExpr();

            case Abs(var a) when a.IsProvablyNonNegative(assumptions):
                return a;

            case Abs(var a) when a.IsProvablyNonPositive(assumptions):
                return -a;

            // abs(pi - 1) = pi - 1, sign(1 - pi) = -1: a number takes the sign of its value.
            case Abs(var a) when NumericSign(a) is { } sign:
                return sign > 0 ? a : -a;

            case Sign(var a) when (QuadraticSurd.Of(a)?.Sign ?? NumericSign(a)) is { } sign:
                return sign;

            case Sign(var a) when a.IsProvablyPositive(assumptions) && DefinedForDomain(a, assumptions, mode):
                return 1;

            case Sign(var a) when a.IsProvablyNegative(assumptions) && DefinedForDomain(a, assumptions, mode):
                return -1;

            case Floor(Constant c):
                return c.Value.Floor();

            case Ceiling(Constant c):
                return c.Value.Ceiling();

            case Round(Constant c):
                return c.Value.Round();

            case Min(var a, var b) when IsAtMost(a, b, new Context(assumptions, mode, cache)) is { } smaller:
                return smaller ? a : b;

            case Max(var a, var b) when IsAtMost(a, b, new Context(assumptions, mode, cache)) is { } smaller:
                return smaller ? b : a;

            case Variable x when assumptions.ValueOf(x) is { } value:
                return value;

            case UnaryExpr { Argument: UnaryExpr { Argument: var a } inner } when IsInverseOf(expr, inner, mode):
                return a;

            case Acosh(Cosh(var a)):
                return new Abs(a);

            // atan(tan(10)) = 10 - 3pi, asin(sin(c)) = (-1)^k (c - k pi), acos(cos(c)) = |c - 2m pi|.
            case Atan(Tan(var c)) when TryTurns(c, Math.PI, out long k, out _):
                return c - k * Expr.PI;

            case Asin(Sin(var c)) when TryTurns(c, Math.PI, out long k, out _):
                return k % 2 == 0 ? c - k * Expr.PI : k * Expr.PI - c;

            case Acos(Cos(var c)) when TryTurns(c, 2 * Math.PI, out long m, out double offset) && Math.Abs(offset) > TurnMargin:
                return offset > 0 ? c - 2 * m * Expr.PI : 2 * m * Expr.PI - c;

            // sin(-u) = -sin(u), cos(-u) = cos(u), also for a sum with only negative terms:
            // (-x - 1)^2 = (x + 1)^2. A sum with both signs keeps its form: sin(1 - x) stays.
            case UnaryExpr f when IsOdd(f) && HasNegativeSign(f.Argument):
                return -f.WithChildren([-f.Argument]);

            case UnaryExpr f when f is Cos or Sec or Cosh or Sech or Abs && HasNegativeSign(f.Argument):
                return f.WithChildren([-f.Argument]);

            case NthRoot(var a, Constant n) when IsOddInteger(n.Value) && HasNegativeSign(a):
                return -new NthRoot(-a, n);

            case Power(var b, Constant k) when k.Value.IsInteger && HasNegativeSign(b):
                return k.Value.Numerator.IsEven ? (-b).Pow(k) : -(-b).Pow(k);

            default:
                return expr;
        }
    }

    // sin(x)/cos(x) = tan(x), cos(x)/sin(x) = cot(x), and the same for the squares.
    private static Expr? SineOverCosine(Expr n, Expr d) => (n, d) switch
    {
        (Sin(var x), Cos(var y)) when x.Equals(y) => new Tan(x),
        (Cos(var x), Sin(var y)) when x.Equals(y) => new Cot(x),
        (Power(var a, Constant { Value: var k }), Power(var b, Constant { Value: var m })) when k == 2 && m == 2 =>
            SineOverCosine(a, b)?.Pow(2),
        _ => null,
    };

    // Whether f(g(x)) = x: for real x, or where g is defined.
    private static bool IsInverseOf(Expr f, UnaryExpr g, SimplifyMode mode) => (f, g) switch
    {
        (Tan, Atan) or (Sinh, Asinh) or (Asinh, Sinh) or (Atanh, Tanh) => true,
        (Sin, Asin) or (Cos, Acos) or (Tanh, Atanh) => IsInside(g.Argument, -1, 1, mode),
        (Cosh, Acosh) => IsInside(g.Argument, 1, double.PositiveInfinity, mode),
        _ => false,
    };

    // Generic mode: anything but a number outside [low, high]; Strict mode: a number inside.
    private static bool IsInside(Expr a, double low, double high, SimplifyMode mode) =>
        FiniteValue(a) is { } value ? value >= low && value <= high : mode == SimplifyMode.Generic;

    private static bool IsOdd(UnaryExpr f) =>
        f is Sin or Tan or Cot or Csc or Sinh or Tanh or Coth or Csch or Asin or Atan or Asinh or Atanh or Sign;

    // -u, a negative number, a product with a negative coefficient, a quotient with one on top, or
    // a sum of only such terms (the minus that was distributed over it).
    private static bool HasNegativeSign(Expr u) =>
        ConstantFactor(u).Sign < 0 || u is Divide(var n, _) && ConstantFactor(n).Sign < 0 ||
        u is Add or Subtract && AllTermsNegative(u, negated: false);

    // As the terms CollectTerms gives, without building them: the left spine of a long sum in a
    // loop, and out at the first term that isn't negative.
    private static bool AllTermsNegative(Expr sum, bool negated)
    {
        for (; sum is Add or Subtract; sum = sum.Children[0])
            if (!AllTermsNegative(sum.Children[1], negated ^ (sum is Subtract)))
                return false;

        var (k, term) = ExtractCoefficient(sum);
        int sign = (term is Constant c ? k * c.Value : k).Sign;
        return (negated ? -sign : sign) < 0;
    }
}
