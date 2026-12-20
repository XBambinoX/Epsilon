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
            case Negate(Constant c):
                return new Constant(-c.Value);

            case Negate(Negate(var a)):
                return a;

            // -(a - b) = b - a: a minus in front of a sum goes into its terms.
            case Negate(var sum) when sum is Add or Subtract:
                return Negated(sum);

            // -(-2/y) = 2/y, -(-y/2) = y/2: the minus cancels the sign of the numerator.
            case Negate(Divide(var n, var d)) when ConstantFactor(n).Sign < 0:
                return new Divide(new Negate(n), d);

            // Constant folding, 1 * x and equal-base merging for products are all done by
            // CombineProductFactors above; only 0 * x is deliberately left to this rule.
            case Multiply(var l, var r) when l.Equals(new Constant(0)) && DefinedForDomain(r, assumptions, mode) ||
                                             r.Equals(new Constant(0)) && DefinedForDomain(l, assumptions, mode):
                return new Constant(0);

            case Divide(var numerator, var denominator)
                when TryCancelCommonFactors(numerator, denominator, assumptions, mode, cache, out Expr? cancelled):
                return cancelled!;

            case Divide(var numerator, var denominator)
                when TryCancelPolynomialFactors(expr, numerator, denominator, assumptions, mode, cache, out Expr? divided):
                return divided!;

            case Divide(Constant a, Constant b) when !b.Value.IsZero:
                return new Constant(a.Value / b.Value);

            // 1/(1 + 1/x) = x/(x + 1), 1/((y^2/z^2 + 1) z) = z/(y^2 + z^2): a sum with fractions in
            // a denominator goes over its common denominator L, which moves up. The quotient wasn't
            // defined where L = 0, so Strict mode needs L provably nonzero.
            case Divide(var n, var d) when TryClearFractionsBelow(n, d, assumptions, mode, out Expr? cleared):
                return cleared!;

            // 0 / d = 0 - enlarges the domain by the zeros of d, so Strict mode needs d provably
            // nonzero. Never applies to a literal 0/0, in either mode.
            case Divide(Constant zero, var d)
                when zero.Value.IsZero && NonZeroForDomain(d, assumptions, mode) && DefinedForDomain(d, assumptions, mode):
                return new Constant(0);

            case Divide(var n, var d) when d.Equals(new Constant(1)):
                return n;

            case Divide(var numerator, var denominator)
                when TryReduceConstantFactors(numerator, denominator, assumptions, mode, cache, out Expr? reduced):
                return reduced!;

            // 1/i = i^-1 = -i: an i in the denominator moves up with a minus sign, a/(b*i) = -a*i/b.
            case Divide(var a, var d) when TryRemoveFactor(d, new ImaginaryUnit(), out Expr? rest):
                Expr moved = new Negate(new Multiply(a, new ImaginaryUnit()));
                return rest is null ? moved : new Divide(moved, rest);

            // Integer exponent: exact BigInteger power. 0^negative is undefined
            // (division by zero), so that combination is excluded and left symbolic.
            case Power(Constant b, Constant e)
                when e.Value.IsInteger && !(b.Value.IsZero && e.Value.Sign < 0):
                return new Constant(b.Value.Pow((int)e.Value.Numerator));

            // i^2 = -1, and on with period 4: i^3 = -i, i^4 = 1, i^-1 = -i.
            case Power(ImaginaryUnit, Constant e) when e.Value.IsInteger:
                return ImaginaryUnitPower(e.Value.Numerator);

            // Exponent p/q: exact result only if b is a perfect q-th power, 8^(2/3) = 4.
            // NOT approximated via Math.Pow - an inexact root stays symbolic rather than
            // silently becoming a "precise-looking" but wrong Rational. Negative bases are
            // left alone too: Power is the principal value, unlike the real-valued NthRoot.
            case Power(Constant b, Constant e)
                when !(b.Value.IsZero && e.Value.Sign < 0) &&
                     System.Numerics.BigInteger.Abs(e.Value.Numerator) <= MaxExactRootPower &&
                     TryExactRoot(b.Value, e.Value.Denominator, out Rational rootValue):
                return new Constant(rootValue.Pow((int)e.Value.Numerator));

            // b^(p/2) = b^((p-1)/2) * sqrt(b), for ExactValues to work out: 2^(3/2) = 2sqrt(2).
            case Power(Constant b, Constant e)
                when b.Value.Sign > 0 && e.Value.Denominator == 2 &&
                     System.Numerics.BigInteger.Abs(e.Value.Numerator) <= MaxExactRootPower:
                return new Multiply(
                    new Constant(b.Value.Pow((int)((e.Value.Numerator - 1) / 2))),
                    new Sqrt(b));

            case Power(var b, var e) when e.Equals(new Constant(0)) && DefinedForDomain(b, assumptions, mode):
                return new Constant(1);

            case Power(var b, var e) when e.Equals(new Constant(1)):
                return b;

            case Power(var b, var e)
                when b.Equals(new Constant(0)) && e.IsProvablyPositive(assumptions) && DefinedForDomain(e, assumptions, mode):
                return new Constant(0);

            // u^(1/2) is written sqrt(u), so that one value has one form: sqrt(y) - y^(1/2) = 0.
            case Power(var b, Constant e) when e.Value == Half:
                return new Sqrt(b);

            // sqrt(a)^2 = a; the left side is undefined for a < 0, so this enlarges the domain.
            case Power(Sqrt(var a), Constant e) when e.Value == 2 && NonNegativeForDomain(a, assumptions, mode):
                return a;

            case Power(Power(var b, var e1), var e2):
                return CollapsedPower(expr, b, e1, e2, assumptions, mode);

            // sqrt(x)^3 = x^(3/2), on the same terms as (x^(1/2))^3.
            case Power(Sqrt(var b), var e2) when b is not Constant:
                return CollapsedPower(expr, b, new Constant(Half), e2, assumptions, mode);

            // sqrt(sqrt(x)) = x^(1/4), sqrt(x^(3/2)) = x^(3/4): a root of a root, as (x^(1/2))^(1/2).
            case Sqrt(var a) when a is Sqrt(not Constant) or Power(not Constant, Constant { Value.IsInteger: false }):
                IsPower(a, out Expr rootBase, out Expr rootExponent);
                return CollapsedPower(expr, rootBase, rootExponent, new Constant(Half), assumptions, mode);

            // Still reachable: when CombineProductFactors may not add the exponents (Strict mode,
            // x^(1/2) * x^(1/2) would gain x < 0), the equal factors are squared as a whole instead.
            case Multiply(var b1, var b2) when b1.Equals(b2) && b1 is not Constant:
                return new Power(b1, new Constant(2));

            case Multiply(Divide(var a, var b), Divide(var c, var d)):
                return new Divide(new Multiply(a, c), new Multiply(b, d));

            case Multiply(Divide(var a, var b), var c) when c is not Divide:
                return new Divide(new Multiply(a, c), b);

            case Multiply(var c, Divide(var a, var b)) when c is not Divide:
                return new Divide(new Multiply(c, a), b);
                
            case Divide(Divide(var a, var b), var c):
                return new Divide(a, new Multiply(b, c));

            // a / (b/c) = a*c / b; the left side is undefined where c = 0, the right side isn't.
            case Divide(var a, Divide(var b, var c)) when NonZeroForDomain(c, assumptions, mode):
                return new Divide(new Multiply(a, c), b);

            // x^n / x^m = x^(n-m); here and below sqrt(x) counts as x^(1/2).
            case Divide(var n, var d)
                when IsPower(n, out Expr b1, out Expr e1) && IsPower(d, out Expr b2, out Expr e2) &&
                     b1.Equals(b2) && !e1.Equals(e2) &&
                     CanCancelPowers(b1, IsIntegerConstant(e1) && IsIntegerConstant(e2), assumptions, mode):
                return new Power(b1, new Subtract(e1, e2));

            // x^n / x = x^(n-1)
            case Divide(var n, var b2)
                when IsPower(n, out Expr b1, out Expr e1) && b1.Equals(b2) && CanCancelPowers(b1, IsIntegerConstant(e1), assumptions, mode):
                return new Power(b1, new Subtract(e1, new Constant(1)));

            // (x^n * c) / x = c * x^(n-1)
            case Divide(Multiply(var p, var c), var b2)
                when IsPower(p, out Expr b1, out Expr e1) && b1.Equals(b2) && CanCancelPowers(b1, IsIntegerConstant(e1), assumptions, mode):
                return new Multiply(c, new Power(b1, new Subtract(e1, new Constant(1))));

            // (c * x^n) / x = c * x^(n-1)
            case Divide(Multiply(var c, var p), var b2)
                when IsPower(p, out Expr b1, out Expr e1) && b1.Equals(b2) && CanCancelPowers(b1, IsIntegerConstant(e1), assumptions, mode):
                return new Multiply(c, new Power(b1, new Subtract(e1, new Constant(1))));

            // x / x^n = x^(1-n)
            case Divide(var b1, var d)
                when IsPower(d, out Expr b2, out Expr e2) && b1.Equals(b2) && CanCancelPowers(b1, IsIntegerConstant(e2), assumptions, mode):
                return new Power(b1, new Subtract(new Constant(1), e2));

            // sin(x)^2 + cos(x)^2 = 1, sec(x)^2 - tan(x)^2 = 1, csc(x)^2 - cot(x)^2 = 1 and their
            // variants live in SimplifySum, where the whole sum is visible at once.

            // ln(exp(a)) = a: exp(a) is always strictly positive for real a,
            // so ln is always defined on its result - no assumption needed.
            case Ln(Exp(var a)):
                return a;

            case Ln(Power(EulerNumber, var a)):
                return a;

            // ln(exp(u) * R) = u + ln(R), ln(R / exp(u)) = ln(R) - u: exp(u) > 0, so both sides
            // are defined for the same R. ln(e / (e + 1)) = 1 - ln(e + 1).
            case Ln(var a) when TryTakeExponentialsOut(a, out Expr? taken):
                return taken!;

            case Exp(Ln(var a)) when PositiveForDomain(a, assumptions, mode):
                return a;

            // exp(c ln(u)) = u^c, on the same terms as exp(ln(u)) = u.
            case Exp(var a) when IsLogarithmMultiple(a, out Expr? u, out Expr? c) && PositiveForDomain(u!, assumptions, mode):
                return new Power(u!, c!);

            case Power(EulerNumber, var a) when IsLogarithmMultiple(a, out Expr? u, out Expr? c) && PositiveForDomain(u!, assumptions, mode):
                return new Power(u!, c!);

            // exp(x + ln(y)) = exp(x) * y: the logarithms of a sum leave it on the same terms.
            // Undoes ln(exp(x) * y) = x + ln(y) inside exp(ln(exp(x) * y)), and
            // exp(x - ln(exp(x) + 1)) = exp(x) / (exp(x) + 1).
            case Exp(var a) when a is Add or Subtract && TryTakeLogarithmsOut(a, assumptions, mode, out Expr? product):
                return product!;

            case Power(EulerNumber, var a) when a is Add or Subtract && TryTakeLogarithmsOut(a, assumptions, mode, out Expr? product):
                return product!;

            // tan(x) = sin(x) / cos(x)
            case Divide(Sin(var x), Cos(var y)) when x.Equals(y):
                return new Tan(x);

            // cot(x) = cos(x) / sin(x)
            case Divide(Cos(var x), Sin(var y)) when x.Equals(y):
                return new Cot(x);

            // tan(x) * cot(x) = 1 only where both are defined: sin(x) != 0 and cos(x) != 0.
            case Multiply(Tan(var x), Cot(var y))
                when x.Equals(y) && NonZeroForDomain(new Sin(x), assumptions, mode) && NonZeroForDomain(new Cos(x), assumptions, mode):
                return new Constant(1);

            case Multiply(Cot(var x), Tan(var y))
                when x.Equals(y) && NonZeroForDomain(new Sin(x), assumptions, mode) && NonZeroForDomain(new Cos(x), assumptions, mode):
                return new Constant(1);

            // sin(x)^2 / cos(x)^2 = tan(x)^2
            case Divide(
                Power(Sin(var x1), Constant e1),
                Power(Cos(var x2), Constant e2))
                when e1.Value == 2 &&
                    e2.Value == 2 &&
                    x1.Equals(x2):
                return new Power(new Tan(x1), new Constant(2));

            // cos(x)^2 / sin(x)^2 = cot(x)^2
            case Divide(
                Power(Cos(var x1), Constant e1),
                Power(Sin(var x2), Constant e2))
                when e1.Value == 2 &&
                    e2.Value == 2 &&
                    x1.Equals(x2):
                return new Power(new Cot(x1), new Constant(2));

            // Exact perfect-square root; not a perfect square stays symbolic (falls through).
            case Sqrt(Constant c)
                when c.Value.Sign >= 0 && TryExactRoot(c.Value, 2, out Rational sqrtValue):
                return new Constant(sqrtValue);

            case Sqrt(Power(var b, Constant e)) when e.Value == 2:
                return b.IsProvablyNonNegative(assumptions)
                    ? b
                    : new Abs(b);

            // sqrt(4cosh(t)^2) = 2cosh(t), sqrt(x^4) = x^2: even powers leave the root where the
            // rest is known to be >= 0. Otherwise sqrt(-2x^2), defined at x = 0, would not be.
            case Sqrt(var a) when TryTakeSquaresOut(a, assumptions, out Expr? taken):
                return taken!;

            // sqrt(pi/4) = sqrt(pi)/2, sqrt(8x) = 2sqrt(2x): the square factors of the number
            // leave the root; a denominator isn't moved into it, so sqrt(pi/2) stays.
            case Sqrt(var a) when a is not Constant && ExtractCoefficient(a) is var (c, rest) && SquareFactor(c) is { } square:
                Rational left = c / (square * square);
                Expr inside = left.Numerator.IsOne ? rest : new Multiply(new Constant(new Rational(left.Numerator)), rest);
                Expr root = new Sqrt(left.Denominator.IsOne ? inside : new Divide(inside, new Constant(new Rational(left.Denominator))));
                Expr scaled = square.Numerator.IsOne ? root : new Multiply(new Constant(new Rational(square.Numerator)), root);
                return square.Denominator.IsOne ? scaled : new Divide(scaled, new Constant(new Rational(square.Denominator)));

            // Exact real n-th root; anything inexact stays symbolic (falls through).
            case NthRoot(Constant c, Constant n) when TryExactRealRoot(c.Value, n.Value, out Rational nthRootValue):
                return new Constant(nthRootValue);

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

            case Abs(Constant c):
                return new Constant(c.Value.Abs());

            case Abs(var a) when QuadraticSurd.Of(a) is { B.IsZero: false } surd:
                return surd.Abs.ToExpr();

            case Abs(var a) when a is Abs:
                return a;

            case Abs(var a) when a.IsProvablyNonNegative(assumptions):
                return a;

            case Abs(var a) when a.IsProvablyNonPositive(assumptions):
                return new Negate(a);

            case Sign(Constant c):
                return new Constant(c.Value.Sign);

            case Sign(var a) when QuadraticSurd.Of(a) is { B.IsZero: false } surd:
                return new Constant(surd.Sign);

            case Sign(var a) when a.IsProvablyPositive(assumptions) && DefinedForDomain(a, assumptions, mode):
                return new Constant(1);

            case Sign(var a) when a.IsProvablyNegative(assumptions) && DefinedForDomain(a, assumptions, mode):
                return new Constant(-1);

            // abs(pi - 1) = pi - 1, sign(1 - pi) = -1: a number takes the sign of its value.
            case Abs(var a) when NumericSign(a) is { } sign:
                return sign > 0 ? a : new Negate(a);

            case Sign(var a) when NumericSign(a) is { } sign:
                return new Constant(sign);

            case Floor(Constant c):
                return new Constant(c.Value.Floor());

            case Ceiling(Constant c):
                return new Constant(c.Value.Ceiling());

            case Round(Constant c):
                return new Constant(c.Value.Round());

            case Min(Constant a, Constant b):
                return new Constant(a.Value < b.Value ? a.Value : b.Value);

            case Max(Constant a, Constant b):
                return new Constant(a.Value > b.Value ? a.Value : b.Value);

            case Min(var a, var b) when IsAtMost(a, b, new Context(assumptions, mode, cache)) is { } smaller:
                return smaller ? a : b;

            case Max(var a, var b) when IsAtMost(a, b, new Context(assumptions, mode, cache)) is { } smaller:
                return smaller ? b : a;

            case Variable x when assumptions.ValueOf(x) is { } value:
                return value;

            // An inverse after its function: x for real x, or where the inverse is defined.
            case Tan(Atan(var a)):
                return a;

            case Sinh(Asinh(var a)):
                return a;

            case Asinh(Sinh(var a)):
                return a;

            case Atanh(Tanh(var a)):
                return a;

            case Acosh(Cosh(var a)):
                return new Abs(a);

            case Sin(Asin(var a)) when InDomainForComposition(a, -1, 1, mode):
                return a;

            case Cos(Acos(var a)) when InDomainForComposition(a, -1, 1, mode):
                return a;

            case Tanh(Atanh(var a)) when InDomainForComposition(a, -1, 1, mode):
                return a;

            case Cosh(Acosh(var a)) when InDomainForComposition(a, 1, double.PositiveInfinity, mode):
                return a;

            // atan(tan(10)) = 10 - 3pi, asin(sin(c)) = (-1)^k (c - k pi), acos(cos(c)) = |c - 2m pi|.
            case Atan(Tan(var c)) when TryTurns(c, Math.PI, out long k, out _):
                return new Subtract(c, new Multiply(new Constant(k), new Pi()));

            case Asin(Sin(var c)) when TryTurns(c, Math.PI, out long k, out _):
                Expr halfTurns = new Multiply(new Constant(k), new Pi());
                return k % 2 == 0 ? new Subtract(c, halfTurns) : new Subtract(halfTurns, c);

            case Acos(Cos(var c)) when TryTurns(c, 2 * Math.PI, out long m, out double offset) && Math.Abs(offset) > TurnMargin:
                Expr turns = new Multiply(new Constant(2 * m), new Pi());
                return offset > 0 ? new Subtract(c, turns) : new Subtract(turns, c);

            // sin(-u) = -sin(u), cos(-u) = cos(u), also for a sum with only negative terms:
            // (-x - 1)^2 = (x + 1)^2. A sum with both signs keeps its form: sin(1 - x) stays.
            case UnaryExpr f when IsOdd(f) && HasNegativeSign(f.Argument):
                return new Negate(f.WithChildren([new Negate(f.Argument)]));

            case UnaryExpr f when f is Cos or Sec or Cosh or Sech or Abs && HasNegativeSign(f.Argument):
                return f.WithChildren([new Negate(f.Argument)]);

            case NthRoot(var a, Constant n) when IsOddInteger(n.Value) && HasNegativeSign(a):
                return new Negate(new NthRoot(new Negate(a), n));

            case Power(var b, Constant k) when k.Value.IsInteger && HasNegativeSign(b):
                Expr power = new Power(new Negate(b), k);
                return k.Value.Numerator.IsEven ? power : new Negate(power);

            default:
                return expr;
        }
    }

    // Generic mode: anything but a number outside [low, high]; Strict mode: a number inside.
    private static bool InDomainForComposition(Expr a, double low, double high, SimplifyMode mode) =>
        TryEvaluateConstant(a, out double value)
            ? value >= low && value <= high
            : mode == SimplifyMode.Generic;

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
        Expr e = sum;
        while (true)
        {
            switch (e)
            {
                case Add(var l, var r):
                    if (!AllTermsNegative(r, negated))
                        return false;
                    e = l;
                    continue;
                case Subtract(var l, var r):
                    if (!AllTermsNegative(r, !negated))
                        return false;
                    e = l;
                    continue;
                default:
                    var (k, term) = ExtractCoefficient(e);
                    int sign = (term is Constant c ? k * c.Value : k).Sign;
                    return (negated ? -sign : sign) < 0;
            }
        }
    }
}
