namespace Epsilon.Core;

public static partial class Simplifier
{
    // b^e, with sqrt(b) taken as b^(1/2). The root of a number stays a factor of its own, for
    // ExactValues: sqrt(2)/2 is not 2^(-1/2).
    private static bool IsPower(Expr expr, out Expr baseExpr, out Expr exponent)
    {
        (baseExpr, exponent) = expr switch
        {
            Power(var b, var e) => (b, e),
            Sqrt(var b) when b is not Constant => (b, new Constant(Half)),
            _ => (expr, new Constant(1))
        };
        return expr is Power || expr is Sqrt(not Constant);
    }

    // Any factor as a base and an exponent: x^2 -> (x, 2), sqrt(x) -> (x, 1/2), y -> (y, 1).
    private static (Expr Base, Expr Exponent) AsPower(Expr factor)
    {
        IsPower(factor, out Expr b, out Expr e);
        return (b, e);
    }

    // (b^e1)^e2 = b^(e1*e2) where both sides agree; otherwise the expression is returned unchanged.
    private static Expr CollapsedPower(Expr expr, Expr b, Expr e1, Expr e2, Assumptions assumptions, SimplifyMode mode)
    {
        // u^0 that isn't 1 already has a u that may be undefined: sqrt(x)^0 isn't x^0.
        if (e2 is Constant { Value.IsZero: true })
            return expr;

        // Safe to collapse unconditionally only when e1 is an odd integer (sign-preserving:
        // x -> x^e1 never erases the sign of b, so composing exponents afterward can't lose it).
        // Additionally, (x^-1)^-1 = x would become defined at x = 0, so a negative inner
        // exponent needs either a nonzero base or a positive outer exponent.
        Expr combined = new Power(b, new Multiply(e1, e2));
        bool zeroBaseSafe = NonZeroForDomain(b, assumptions, mode) ||
                            e1.IsProvablyPositive(assumptions) ||
                            e2.IsProvablyPositive(assumptions);
        if (!zeroBaseSafe)
            return expr;
        // Integer powers compose for any base: (x^2)^3 = x^6, (x^-1)^2 = x^-2.
        bool innerIsInteger = e1 is Constant ce1 && ce1.Value.IsInteger;
        bool outerIsInteger = e2 is Constant ce2 && ce2.Value.IsInteger;
        if (innerIsInteger && outerIsInteger)
            return combined;
        // Power is the principal value: a non-integer exponent of a negative base is
        // undefined over the reals. So (x^3)^(1/3) is undefined for x < 0 while x is not -
        // an odd inner exponent with a non-integer outer one only enlarges the domain.
        if (e1 is Constant ce1Odd && IsOddInteger(ce1Odd.Value) && mode == SimplifyMode.Generic)
            return combined;
        // A non-integer inner exponent (x^(1/2), x^(1/3)) is undefined for b < 0, so
        // collapsing only enlarges the domain - fine in Generic mode. An even integer
        // inner exponent is different: (x^2)^(1/2) = |x|, not x, so no shortcut.
        bool innerUndefinedForNegativeBase = e1 is Constant ce1NonInt && !ce1NonInt.Value.IsInteger;
        return b.IsProvablyNonNegative(assumptions) ||
               (mode == SimplifyMode.Generic && innerUndefinedForNegativeBase)
            ? combined
            : expr;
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

    private static Expr AddExponents(Expr e1, Expr e2) =>
        e1 is Constant c1 && e2 is Constant c2
            ? new Constant(c1.Value + c2.Value)
            : new Add(e1, e2);

    private static bool TryTakeSquaresOut(Expr radicand, Assumptions assumptions, out Expr? result)
    {
        result = null;
        if (radicand is not (Multiply or Power))
            return false;

        var factors = new List<Expr>();
        Rational coefficient = Rational.One;
        FlattenProduct(radicand, factors, ref coefficient);

        var outside = new List<Expr>();
        Expr rest = new Constant(coefficient);
        foreach (Expr factor in factors)
        {
            if (factor is Power(var b, Constant { Value: { IsInteger: true } k }) && k.Numerator.IsEven && !k.IsZero)
            {
                var half = new Constant(k / 2);
                outside.Add(k.Numerator / 2 % 2 == 0 ? new Power(b, half) : new Power(new Abs(b), half));
            }
            else
                rest = new Multiply(rest, factor);
        }

        if (outside.Count == 0 || !rest.IsProvablyNonNegative(assumptions))
            return false;

        result = outside.Aggregate(new Sqrt(rest) as Expr, (product, factor) => new Multiply(product, factor));
        return true;
    }
}
