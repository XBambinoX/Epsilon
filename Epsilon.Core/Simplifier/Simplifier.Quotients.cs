namespace Epsilon.Core;

public static partial class Simplifier
{
    // With roots taken as powers sqrt(x) sqrt(x) counts as x; where that would lose x >= 0, they
    // stay factors of their own.
    private static Expr? WithoutCommonFactors(Expr numerator, Expr denominator, Assumptions assumptions, SimplifyMode mode, SimplifyCache cache) =>
        WithoutCommonFactors(numerator, denominator, roots: true, assumptions, mode, cache) ??
        (mode == SimplifyMode.Strict ? WithoutCommonFactors(numerator, denominator, roots: false, assumptions, mode, cache) : null);

    private static Expr? WithoutCommonFactors(
        Expr numerator, Expr denominator, bool roots, Assumptions assumptions, SimplifyMode mode, SimplifyCache cache)
    {
        var (numCoefficient, numFactors) = ExtractFactors(numerator, roots);
        var (denCoefficient, denFactors) = ExtractFactors(denominator, roots);

        var cancellable = new List<Expr>();
        foreach (Expr baseExpr in numFactors.Keys)
            if (denFactors.TryGetValue(baseExpr, out Rational denExponent) &&
                CanCancelPowers(baseExpr, numFactors[baseExpr].IsInteger && denExponent.IsInteger, assumptions, mode) &&
                (numFactors[baseExpr] != denExponent || ScanConstantParts(baseExpr) is not null)) // not ln(0)/ln(0)
                cancellable.Add(baseExpr);
        KeepUndefinedFactors(cancellable, numFactors, denFactors, assumptions, mode);

        if (cancellable.Count == 0)
            return null;

        foreach (Expr baseExpr in cancellable)
        {
            Rational net = numFactors[baseExpr] - denFactors[baseExpr];
            numFactors.Remove(baseExpr);
            denFactors.Remove(baseExpr);

            if (net.IsZero) continue;
            if (net.Sign > 0) numFactors[baseExpr] = net;
            else denFactors[baseExpr] = -net;
        }

        Expr quotient = BuildQuotient(numCoefficient, numFactors, denCoefficient, denFactors);
        return KeepsDomain([numerator, denominator], quotient, assumptions, mode)
            ? SimplifyCached(quotient, assumptions, mode, cache)
            : null;
    }

    private static Expr BuildQuotient(
        Rational top, Dictionary<Expr, Rational> topFactors, Rational bottom, Dictionary<Expr, Rational> bottomFactors) =>
        BuildProduct(bottom, bottomFactors) is var denominator && IsOne(denominator)
            ? BuildProduct(top, topFactors)
            : BuildProduct(top, topFactors) / denominator;

    // u/u = 1 drops u, so in Strict mode a u like 1 + sqrt(x) stays, unless the factors that don't
    // cancel need the same: sqrt(x) u/u = sqrt(x).
    private static void KeepUndefinedFactors(
        List<Expr> cancellable, Dictionary<Expr, Rational> top, Dictionary<Expr, Rational> bottom, Assumptions assumptions, SimplifyMode mode)
    {
        List<Expr> dropped = cancellable.FindAll(u => top[u] == bottom[u] && DomainConditions(u, assumptions, mode).Count > 0);
        if (dropped.Count == 0)
            return;

        var domain = new HashSet<(DomainKind, Expr)>();
        foreach (var (u, exponent) in top.Concat(bottom.Select(b => KeyValuePair.Create(b.Key, -b.Value))))
            if (!dropped.Contains(u))
                AddDomainConditions(new Power(u, new Constant(exponent)), assumptions, mode, domain);

        foreach (Expr u in dropped)
        {
            var needed = DomainConditions(u, assumptions, mode);
            if (needed.All(condition => IsImplied(condition, domain)))
                continue;
            cancellable.Remove(u);
            domain.UnionWith(needed);
        }
    }

    // (x^2 - 1)/(x - 1) = x + 1, (x - 1)/(x^2 - 1) = 1/(x + 1): a sum on one side that divides a
    // multiplied-out factor of the other side, or the whole of it, as a polynomial cancels. Like
    // x/x = 1 this gains the zeros of the sum, so Strict mode needs it provably nonzero.
    private static Expr? WithoutPolynomialFactors(
        Expr quotient, Expr n, Expr d, Assumptions assumptions, SimplifyMode mode, SimplifyCache cache)
    {
        if (!HasSumFactor(n) && !HasSumFactor(d) || cache.Undivided.Contains(quotient))
            return null;

        var (top, topFactors) = ExtractFactors(n);
        var (bottom, bottomFactors) = ExtractFactors(d);
        var polynomials = new AtomPolynomials();
        if ((TryDivideBySum(polynomials, ref top, topFactors, bottomFactors, assumptions, mode) ||
             TryDivideBySum(polynomials, ref bottom, bottomFactors, topFactors, assumptions, mode)) &&
            BuildQuotient(top, topFactors, bottom, bottomFactors) is var divided && KeepsDomain([n, d], divided, assumptions, mode))
            return divided;

        cache.Undivided.Add(quotient);
        return null;
    }

    // Divides one factor of a side, or the side as a whole, by a sum among the factors of the
    // other side, and updates both.
    private static bool TryDivideBySum(AtomPolynomials polynomials, ref Rational coefficient, Dictionary<Expr, Rational> side,
        Dictionary<Expr, Rational> other, Assumptions assumptions, SimplifyMode mode)
    {
        foreach (var (sum, exponent) in other)
        {
            if (sum is not (Add or Subtract) || !exponent.IsInteger || exponent.Sign <= 0 ||
                polynomials.Of(sum) is not { Count: > 1 } divisor || !NonZeroForDomain(sum, assumptions, mode))
                continue;

            var degrees = polynomials.Degrees(divisor).ToList();
            bool Reaches(Expr dividend) => degrees.All(d => AtomPolynomials.Degree(dividend, d.Atom) >= d.Degree);

            foreach (var (factor, power) in side)
                if (factor is Add or Subtract && power.IsInteger && power.Sign > 0 && AtomPolynomials.IsExpanded(factor) && Reaches(factor) &&
                    polynomials.Of(factor) is { } dividend && AtomPolynomials.ExactQuotient(dividend, divisor) is { } quotient)
                {
                    TakeOne(side, factor);
                    TakeOne(other, sum);
                    AddFactor(side, polynomials.ToExpr(quotient), ref coefficient);
                    return true;
                }

            // The whole side is multiplied out: only where its factors are, and that doesn't make
            // it longer.
            Expr product = BuildProduct(coefficient, side);
            if (side.Count > 1 && side.Keys.All(AtomPolynomials.IsExpanded) && Reaches(product) && polynomials.Of(product) is { } whole &&
                AtomPolynomials.ExactQuotient(whole, divisor) is { } wholeQuotient &&
                polynomials.ToExpr(wholeQuotient) is var expanded && NodeCount(expanded) <= NodeCount(product))
            {
                side.Clear();
                coefficient = Rational.One;
                TakeOne(other, sum);
                AddFactor(side, expanded, ref coefficient);
                return true;
            }
        }
        return false;
    }

    // The constant factors of a quotient are reduced like a fraction, with the sign in the
    // numerator: 2x/2 = x, 4x/6 = 2x/3, x/(-2) = -x/2, (2y)/(4x) = y/(2x), 2/(-x - 1) = -2/(x + 1).
    // Both sides are multiplied by the same nonzero number, so the domain stays the same.
    private static Expr? InLowestTerms(Expr numerator, Expr denominator, Assumptions assumptions, SimplifyMode mode, SimplifyCache cache)
    {
        // 0/d and division by 0 are left to their own rules.
        Rational top = ConstantFactor(numerator), bottom = ConstantFactor(denominator);
        if (top.IsZero || bottom.IsZero)
            return null;

        if (denominator is Add or Subtract && HasNegativeSign(denominator))
            bottom = -bottom;

        Rational ratio = top / bottom;
        if (top == new Rational(ratio.Numerator) && bottom == new Rational(ratio.Denominator))
            return null;

        Expr scale = new Rational(ratio.Denominator) / bottom;
        return SimplifyCached(scale * numerator / (scale * denominator), assumptions, mode, cache);
    }

    // A product with one i taken out, 2i -> 2; null if there is none.
    private static Expr? WithoutImaginaryUnit(Expr product) => product switch
    {
        ImaginaryUnit => 1,
        Multiply(ImaginaryUnit, var r) => r,
        Multiply(var l, ImaginaryUnit) => l,
        Multiply(var l, var r) => WithoutImaginaryUnit(l) is { } left ? left * r : WithoutImaginaryUnit(r) is { } right ? l * right : null,
        _ => null,
    };
}
