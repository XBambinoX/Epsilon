namespace Epsilon.Core;

public static partial class Simplifier
{
    private static Expr? SimplifyPower(Power power, Context context)
    {
        var (b, e) = power;
        if (IsOne(e))
            return b;
        if (IsZero(e) && DefinedForDomain(b, context))
            return 1;
        if (IsZero(b) && e.IsProvablyPositive(context.Assumptions) && DefinedForDomain(e, context))
            return 0;

        switch (b, e)
        {
            // i^2 = -1, and on with period 4: i^3 = -i, i^4 = 1, i^-1 = -i.
            case (ImaginaryUnit, Constant { Value: { IsInteger: true } k }):
                return ImaginaryUnitPower(k.Numerator);

            case (Constant number, Constant k) when PowerOfNumber(number.Value, k.Value) is { } exact:
                return exact;

            // u^(1/2) is written sqrt(u), so that one value has one form: sqrt(y) - y^(1/2) = 0.
            case (_, Constant k) when k.Value == Half:
                return new Sqrt(b);

            case (Power(var u, var k), _):
                return CollapsedPower(u, k, e, context);

            // Gains u < 0. This and sqrt(u^2) skip u^1, which would send a factor into the cases of
            // a Piecewise.
            case (Sqrt(var u), Constant k) when k.Value == 2 && NonNegativeForDomain(u, context):
                return u;

            // sqrt(x)^3 = x^(3/2), on the same terms as (x^(1/2))^3.
            case (Sqrt(var u), _) when u is not Constant:
                return CollapsedPower(u, Half, e, context);

            case (EulerNumber, _) when WithoutLogarithms(e, context) is { } product:
                return product;
        }

        if ((ExactValues.Of(power) ?? (b is Add or Subtract ? ShorterSurd(power) : null)) is { } worked)
            return worked;

        // (-x - 1)^2 = (x + 1)^2, (-x)^3 = -x^3.
        if (e is Constant { Value: { IsInteger: true } n } && HasNegativeSign(b))
            return n.Numerator.IsEven ? (-b).Pow(e) : -(-b).Pow(e);
        return null;
    }

    private static Expr? SimplifySquareRoot(Sqrt root, Context context)
    {
        Expr a = root.Argument;
        switch (a)
        {
            case Constant c when TryExactRoot(c.Value, 2, out Rational number):
                return number;

            // sqrt(sqrt(x)) = x^(1/4), sqrt(x^(3/2)) = x^(3/4): a root of a root, as (x^(1/2))^(1/2).
            case Sqrt(not Constant) or Power(not Constant, Constant { Value.IsInteger: false }):
                var (b, e) = AsPower(a);
                return CollapsedPower(b, e, Half, context);

            case Power(var u, Constant k) when k.Value == 2:
                return u.IsProvablyNonNegative(context.Assumptions) ? u : new Abs(u);
        }

        if (SquaresOutside(a, context.Assumptions) is { } taken)
            return taken;

        // sqrt(pi/4) = sqrt(pi)/2, sqrt(8x) = 2sqrt(2x): the square factors of the number
        // leave the root; a denominator isn't moved into it, so sqrt(pi/2) stays.
        if (a is not Constant && ExtractCoefficient(a) is var (coefficient, rest) && SquareFactor(coefficient) is { } square)
        {
            Rational left = coefficient / (square * square);
            Expr inside = left.Numerator.IsOne ? rest : new Rational(left.Numerator) * rest;
            return ExactValues.Times(square, new Sqrt(left.IsInteger ? inside : inside / new Rational(left.Denominator)));
        }

        return ExactValues.Of(root); // sqrt(8) = 2sqrt(2)
    }

    // The exact real root of a number; anything inexact stays symbolic.
    private static Expr? SimplifyNthRoot(NthRoot root) =>
        root is not NthRoot(var a, Constant n) ? null :
        a is Constant c && TryExactRealRoot(c.Value, n.Value, out Rational number) ? number :
        ExactValues.Of(root) ?? (IsOddInteger(n.Value) && HasNegativeSign(a) ? -new NthRoot(-a, n) : null);

    // Any factor as a base and an exponent: x^2 -> (x, 2), sqrt(x) -> (x, 1/2), y -> (y, 1). The root
    // of a number stays a factor of its own, for ExactValues: sqrt(2)/2 is not 2^(-1/2).
    private static (Expr Base, Expr Exponent) AsPower(Expr factor) => factor switch
    {
        Power(var b, var e) => (b, e),
        Sqrt(var b) when b is not Constant => (b, Half),
        _ => (factor, 1),
    };

    // (b^e1)^e2 = b^(e1*e2) where both sides agree.
    private static Expr? CollapsedPower(Expr b, Expr e1, Expr e2, Context context)
    {
        // u^0 that isn't 1 already has a u that may be undefined: sqrt(x)^0 isn't x^0.
        if (IsZero(e2))
            return null;

        // (x^-1)^-1 = x would become defined at x = 0, so a negative inner exponent needs either a
        // nonzero base or a positive outer exponent.
        if (!NonZeroForDomain(b, context) && !e1.IsProvablyPositive(context.Assumptions) && !e2.IsProvablyPositive(context.Assumptions))
            return null;

        // Integer powers compose for any base: (x^2)^3 = x^6, (x^-1)^2 = x^-2.
        // Generic mode: an odd inner exponent keeps the sign of b, and b^(1/2) is undefined for b < 0,
        // so with either the domain only grows. An even one is different: (x^2)^(1/2) = |x|, not x.
        bool composes = IsIntegerConstant(e1) && IsIntegerConstant(e2) ||
                        context.IsGeneric && e1 is Constant { Value: var inner } && (IsOddInteger(inner) || !inner.IsInteger) ||
                        b.IsProvablyNonNegative(context.Assumptions);
        return composes ? b.Pow(e1 * e2) : null;
    }

    // x^p * x^q = x^(p+q) must not enlarge the domain: x^-1 * x^2 is undefined at x = 0
    // but x^1 isn't, and x^(1/2) * x^(1/2) is undefined for x < 0 but x isn't.
    // Returns true only when both sides are defined at exactly the same points.
    private static bool CanMergeExponents(Expr baseExpr, Expr e1, Expr e2, Context context)
    {
        // b^2 * b^-2 = 1 drops b.
        if (e1 is Constant { Value: var k } && e2 is Constant { Value: var l } && (k + l).IsZero && !DefinedForDomain(baseExpr, context))
            return false;

        // Generic mode: x^p * x^q = x^(p+q) holds wherever the left side is defined.
        if (context.IsGeneric)
            return true;

        // Every real power of a positive base is defined.
        if (baseExpr.IsProvablyPositive(context.Assumptions))
            return true;

        if (e1 is not Constant c1 || e2 is not Constant c2)
            return false; // symbolic exponents: sign/integrality unknown

        Rational p = c1.Value, q = c2.Value;

        if (p.IsInteger && q.IsInteger)
        {
            // Integer powers are defined for any nonzero base. At 0, both sides agree
            // as long as the exponents share a sign (both defined or both undefined).
            bool sameSign = (p.Sign >= 0 && q.Sign >= 0) || (p.Sign <= 0 && q.Sign <= 0);
            return sameSign || baseExpr.IsProvablyNonZero(context.Assumptions);
        }

        if (p.Sign >= 0 && q.Sign >= 0)
        {
            // Non-negative exponents are all defined at 0 and for a non-negative base.
            if (baseExpr.IsProvablyNonNegative(context.Assumptions))
                return true;

            // For a negative base: a non-integer sum means at least one factor was already
            // non-integer, so the left side is no more defined than the right side.
            // An integer sum (1/2 + 1/2) would newly define x^1 for x < 0 - not safe.
            return !(p + q).IsInteger;
        }

        return false;
    }

    // b^e1 / b^e2 = b^(e1 - e2) gains b = 0 (x^3/x = x^2), and with a root among the exponents
    // also b < 0 (sqrt(x)/x^(3/2) = 1/x), so Strict mode needs both ruled out.
    private static bool CanCancelPowers(Expr b, bool integerExponents, Context context) =>
        NonZeroForDomain(b, context) &&
        (integerExponents || context.IsGeneric || b.IsProvablyNonNegative(context.Assumptions));

    // b^p / b^q = b^(p-q) and c b^p / b = c b^(p-1), with sqrt(b) as b^(1/2).
    private static Expr? QuotientOfPowers(Expr n, Expr d, Context context)
    {
        var (b, p) = AsPower(n);
        var (c, q) = AsPower(d);
        if (b.Equals(d)) // (x^2)^n / x^2
            (c, q) = (d, 1);
        else if (c.Equals(n))
            (b, p) = (n, 1);

        if (b.Equals(c))
            return !p.Equals(q) && CanCancelPowers(b, IsIntegerConstant(p) && IsIntegerConstant(q), context)
                ? new Power(b, p - q)
                : null;

        return n is Multiply(var l, var r) ? Times(r, l) ?? Times(l, r) : null;

        Expr? Times(Expr rest, Expr power) =>
            AsPower(power).Base.Equals(d) && QuotientOfPowers(power, d, context) is { } quotient ? rest * quotient : null;
    }

    private static Expr AddExponents(Expr e1, Expr e2) =>
        e1 is Constant c1 && e2 is Constant c2
            ? new Constant(c1.Value + c2.Value)
            : new Add(e1, e2);

    // sqrt(4cosh(t)^2) = 2cosh(t), sqrt(x^4) = x^2: even powers leave the root where the rest is
    // known to be >= 0. Otherwise sqrt(-2x^2), defined at x = 0, would not be.
    private static Expr? SquaresOutside(Expr radicand, Assumptions assumptions)
    {
        if (radicand is not (Multiply or Power))
            return null;

        var factors = new List<Expr>();
        Rational coefficient = Rational.One;
        FlattenProduct(radicand, factors, ref coefficient);

        var outside = new List<Expr>();
        Expr rest = coefficient;
        foreach (Expr factor in factors)
        {
            if (factor is Power(var b, Constant { Value: { IsInteger: true } k }) && k.Numerator.IsEven && !k.IsZero)
                outside.Add((k.Numerator / 2 % 2 == 0 ? b : new Abs(b)).Pow(k / 2));
            else
                rest *= factor;
        }

        return outside.Count > 0 && rest.IsProvablyNonNegative(assumptions) ? new Sqrt(rest) * Product(outside) : null;
    }
}
