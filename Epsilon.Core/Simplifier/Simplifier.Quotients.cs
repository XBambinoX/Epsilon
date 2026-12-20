namespace Epsilon.Core;

public static partial class Simplifier
{
    private static Expr? SimplifyQuotient(Divide quotient, Context context)
    {
        var (n, d) = quotient;
        if (IsOne(d))
            return n;
        if (n is Constant a && d is Constant { Value.IsZero: false } b)
            return a.Value / b.Value;

        if ((WithoutCommonFactors(n, d, context) ?? WithoutPolynomialFactors(quotient, n, d, context) ?? WithoutFractionsBelow(n, d, context))
            is { } cancelled)
            return cancelled;

        // 0 / d = 0 - enlarges the domain by the zeros of d, so Strict mode needs d provably
        // nonzero. Never applies to a literal 0/0, in either mode.
        if (IsZero(n) && NonZeroForDomain(d, context) && DefinedForDomain(d, context))
            return 0;

        if (InLowestTerms(n, d, context) is { } reduced)
            return reduced;

        // 1/i = i^-1 = -i: an i in the denominator moves up with a minus sign, a/(b*i) = -a*i/b.
        if (WithoutImaginaryUnit(d) is { } rest)
            return IsOne(rest) ? -(n * Expr.I) : -(n * Expr.I) / rest;

        return (n, d) switch
        {
            (Divide(var p, var q), _) => p / (q * d),
            // n / (p/q) = n*q / p; the left side is undefined where q = 0, the right side isn't.
            (_, Divide(var p, var q)) when NonZeroForDomain(q, context) => n * q / p,
            _ => QuotientOfPowers(n, d, context) ?? SineOverCosine(n, d) ?? ExactValues.Of(quotient) ?? QuotientOfSurds(n, d),
        };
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

    // 1/(sqrt(3) + 2) = 2 - sqrt(3): a number over a + b sqrt(d) times the conjugate.
    private static Expr? QuotientOfSurds(Expr n, Expr d) =>
        QuadraticSurd.Of(n) is { } top && QuadraticSurd.Of(d) is { B.IsZero: false } bottom ? (top / bottom)?.ToExpr() : null;

    // With roots taken as powers sqrt(x) sqrt(x) counts as x; where that would lose x >= 0, they
    // stay factors of their own.
    private static Expr? WithoutCommonFactors(Expr numerator, Expr denominator, Context context) =>
        WithoutCommonFactors(numerator, denominator, roots: true, context) ??
        (context.IsGeneric ? null : WithoutCommonFactors(numerator, denominator, roots: false, context));

    private static Expr? WithoutCommonFactors(Expr numerator, Expr denominator, bool roots, Context context)
    {
        var (numCoefficient, numFactors) = ExtractFactors(numerator, roots);
        var (denCoefficient, denFactors) = ExtractFactors(denominator, roots);

        var cancellable = new List<Expr>();
        foreach (Expr baseExpr in numFactors.Keys)
            if (denFactors.TryGetValue(baseExpr, out Rational denExponent) &&
                CanCancelPowers(baseExpr, numFactors[baseExpr].IsInteger && denExponent.IsInteger, context) &&
                (numFactors[baseExpr] != denExponent || ScanConstantParts(baseExpr) is not null)) // not ln(0)/ln(0)
                cancellable.Add(baseExpr);
        KeepUndefinedFactors(cancellable, numFactors, denFactors, context);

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
        return KeepsDomain([numerator, denominator], quotient, context)
            ? Simplified(quotient, context)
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
        List<Expr> cancellable, Dictionary<Expr, Rational> top, Dictionary<Expr, Rational> bottom, Context context)
    {
        List<Expr> dropped = cancellable.FindAll(u => top[u] == bottom[u] && DomainConditions(u, context).Count > 0);
        if (dropped.Count == 0)
            return;

        var domain = new HashSet<(DomainKind, Expr)>();
        foreach (var (u, exponent) in top.Concat(bottom.Select(b => KeyValuePair.Create(b.Key, -b.Value))))
            if (!dropped.Contains(u))
                AddDomainConditions(new Power(u, new Constant(exponent)), context, domain);

        foreach (Expr u in dropped)
        {
            var needed = DomainConditions(u, context);
            if (needed.All(condition => IsImplied(condition, domain)))
                continue;
            cancellable.Remove(u);
            domain.UnionWith(needed);
        }
    }

    // (x^2 - 1)/(x - 1) = x + 1, (x - 1)/(x^2 - 1) = 1/(x + 1): a sum on one side that divides a
    // multiplied-out factor of the other side, or the whole of it, as a polynomial cancels. Like
    // x/x = 1 this gains the zeros of the sum, so Strict mode needs it provably nonzero.
    private static Expr? WithoutPolynomialFactors(Expr quotient, Expr n, Expr d, Context context)
    {
        if (!HasSumFactor(n) && !HasSumFactor(d) || context.Undivided.Contains(quotient))
            return null;

        var (top, topFactors) = ExtractFactors(n);
        var (bottom, bottomFactors) = ExtractFactors(d);
        var polynomials = new AtomPolynomials();
        if ((TryDivideBySum(polynomials, ref top, topFactors, bottomFactors, context) ||
             TryDivideBySum(polynomials, ref bottom, bottomFactors, topFactors, context)) &&
            BuildQuotient(top, topFactors, bottom, bottomFactors) is var divided && KeepsDomain([n, d], divided, context))
            return divided;

        context.Undivided.Add(quotient);
        return null;
    }

    // Divides one factor of a side, or the side as a whole, by a sum among the factors of the
    // other side, and updates both.
    private static bool TryDivideBySum(AtomPolynomials polynomials, ref Rational coefficient, Dictionary<Expr, Rational> side,
        Dictionary<Expr, Rational> other, Context context)
    {
        foreach (var (sum, exponent) in other)
        {
            if (sum is not (Add or Subtract) || !exponent.IsInteger || exponent.Sign <= 0 ||
                polynomials.Of(sum) is not { Count: > 1 } divisor || !NonZeroForDomain(sum, context))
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
    private static Expr? InLowestTerms(Expr numerator, Expr denominator, Context context)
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
        return Simplified(scale * numerator / (scale * denominator), context);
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
