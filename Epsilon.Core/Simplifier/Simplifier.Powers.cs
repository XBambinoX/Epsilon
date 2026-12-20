namespace Epsilon.Core;

public static partial class Simplifier
{
    // Any factor as a base and an exponent: x^2 -> (x, 2), sqrt(x) -> (x, 1/2), y -> (y, 1). The root
    // of a number stays a factor of its own, for ExactValues: sqrt(2)/2 is not 2^(-1/2).
    private static (Expr Base, Expr Exponent) AsPower(Expr factor) => factor switch
    {
        Power(var b, var e) => (b, e),
        Sqrt(var b) when b is not Constant => (b, Half),
        _ => (factor, 1),
    };

    // (b^e1)^e2 = b^(e1*e2) where both sides agree; otherwise the expression is returned unchanged.
    private static Expr CollapsedPower(Expr expr, Expr b, Expr e1, Expr e2, Assumptions assumptions, SimplifyMode mode)
    {
        // u^0 that isn't 1 already has a u that may be undefined: sqrt(x)^0 isn't x^0.
        if (IsZero(e2))
            return expr;

        // (x^-1)^-1 = x would become defined at x = 0, so a negative inner exponent needs either a
        // nonzero base or a positive outer exponent.
        if (!NonZeroForDomain(b, assumptions, mode) && !e1.IsProvablyPositive(assumptions) && !e2.IsProvablyPositive(assumptions))
            return expr;

        // Integer powers compose for any base: (x^2)^3 = x^6, (x^-1)^2 = x^-2.
        // Generic mode: an odd inner exponent keeps the sign of b, and b^(1/2) is undefined for b < 0,
        // so with either the domain only grows. An even one is different: (x^2)^(1/2) = |x|, not x.
        bool composes = IsIntegerConstant(e1) && IsIntegerConstant(e2) ||
                        mode == SimplifyMode.Generic && e1 is Constant { Value: var inner } && (IsOddInteger(inner) || !inner.IsInteger) ||
                        b.IsProvablyNonNegative(assumptions);
        return composes ? new Power(b, e1 * e2) : expr;
    }

    // x^p * x^q = x^(p+q) must not enlarge the domain: x^-1 * x^2 is undefined at x = 0
    // but x^1 isn't, and x^(1/2) * x^(1/2) is undefined for x < 0 but x isn't.
    // Returns true only when both sides are defined at exactly the same points.
    private static bool CanMergeExponents(Expr baseExpr, Expr e1, Expr e2, Assumptions assumptions, SimplifyMode mode)
    {
        // b^2 * b^-2 = 1 drops b.
        if (e1 is Constant { Value: var k } && e2 is Constant { Value: var l } && (k + l).IsZero && !DefinedForDomain(baseExpr, assumptions, mode))
            return false;

        // Generic mode: x^p * x^q = x^(p+q) holds wherever the left side is defined.
        if (mode == SimplifyMode.Generic)
            return true;

        // Every real power of a positive base is defined.
        if (baseExpr.IsProvablyPositive(assumptions))
            return true;

        if (e1 is not Constant c1 || e2 is not Constant c2)
            return false; // symbolic exponents: sign/integrality unknown

        Rational p = c1.Value, q = c2.Value;

        if (p.IsInteger && q.IsInteger)
        {
            // Integer powers are defined for any nonzero base. At 0, both sides agree
            // as long as the exponents share a sign (both defined or both undefined).
            bool sameSign = (p.Sign >= 0 && q.Sign >= 0) || (p.Sign <= 0 && q.Sign <= 0);
            return sameSign || baseExpr.IsProvablyNonZero(assumptions);
        }

        if (p.Sign >= 0 && q.Sign >= 0)
        {
            // Non-negative exponents are all defined at 0 and for a non-negative base.
            if (baseExpr.IsProvablyNonNegative(assumptions))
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
    private static bool CanCancelPowers(Expr b, bool integerExponents, Assumptions assumptions, SimplifyMode mode) =>
        NonZeroForDomain(b, assumptions, mode) &&
        (integerExponents || mode == SimplifyMode.Generic || b.IsProvablyNonNegative(assumptions));

    // b^p / b^q = b^(p-q) and c b^p / b = c b^(p-1), with sqrt(b) as b^(1/2).
    private static Expr? QuotientOfPowers(Expr n, Expr d, Assumptions assumptions, SimplifyMode mode)
    {
        var (b, p) = AsPower(n);
        var (c, q) = AsPower(d);
        if (b.Equals(d)) // (x^2)^n / x^2
            (c, q) = (d, 1);
        else if (c.Equals(n))
            (b, p) = (n, 1);

        if (b.Equals(c))
            return !p.Equals(q) && CanCancelPowers(b, IsIntegerConstant(p) && IsIntegerConstant(q), assumptions, mode)
                ? new Power(b, p - q)
                : null;

        return n is Multiply(var l, var r) ? Times(r, l) ?? Times(l, r) : null;

        Expr? Times(Expr rest, Expr power) =>
            AsPower(power).Base.Equals(d) && QuotientOfPowers(power, d, assumptions, mode) is { } quotient ? rest * quotient : null;
    }

    private static Expr AddExponents(Expr e1, Expr e2) =>
        e1 is Constant c1 && e2 is Constant c2
            ? new Constant(c1.Value + c2.Value)
            : new Add(e1, e2);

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
