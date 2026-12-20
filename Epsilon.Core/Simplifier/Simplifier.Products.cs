namespace Epsilon.Core;

public static partial class Simplifier
{
    private static Expr? SimplifyProduct(Multiply product, Context context)
    {
        if (CombineProductFactors(product, context) is { } combined)
            return combined;

        var (l, r) = product;
        if ((IsZero(l) ? r : IsZero(r) ? l : null) is { } other && DefinedForDomain(other, context))
            return 0;

        return (l, r) switch
        {
            // In Strict mode sqrt(x) sqrt(x) = x would gain x < 0, so the equal factors are squared instead.
            (not Constant, _) when l.Equals(r) => l.Pow(2),
            (Divide(var a, var b), Divide(var c, var d)) => a * c / (b * d),
            (Divide(var a, var b), _) => a * r / b,
            (_, Divide(var a, var b)) => l * a / b,
            // Only where both are defined: sin(x) != 0 and cos(x) != 0.
            (Cot(var x), Tan(var y)) when x.Equals(y) && NonZeroForDomain(new Sin(x), context) && NonZeroForDomain(new Cos(x), context) => 1,
            // (sqrt(2) - 1)(sqrt(2) + 1) = 1, where that is shorter.
            _ => ExactValues.Of(product) ?? (l is Add or Subtract || r is Add or Subtract ? ShorterSurd(product) : null),
        };
    }

    // The product counterpart of SimplifySum: works on a whole Multiply chain instead
    // of one binary node, so repeated factors merge even when they aren't adjacent in the
    // tree - x*y*x*y -> x^2*y^2 and 2*x*3*x -> 6*x^2 (the binary rules only caught the
    // first pair). Constants are multiplied together; equal bases get their exponents
    // added, subject to the same domain rules as the binary rules (CanMergeExponents).
    // A negated product is one too: -(-2y^2) = 2y^2, -(2x) = -2x. Null if nothing changes.
    private static Expr? CombineProductFactors(Expr expr, Context context)
    {
        // The most common product, two factors that stay as they are (5x^5, x sin(x)), without the
        // lists below: Simplify runs this for every product, every step.
        if (expr is Multiply(var l, var r) && IsSettledFactor(r) &&
            (l is Constant { Value: var k } ? !k.IsZero && !k.IsOne && k != Rational.MinusOne
                                            : IsSettledFactor(l) && !AsPower(l).Base.Equals(AsPower(r).Base)))
            return null;

        var factors = new List<Expr>();
        Rational coefficient = Rational.One;
        FlattenProduct(expr, factors, ref coefficient);

        var groups = new List<(Expr Base, Expr Exponent)>();

        foreach (Expr factor in factors)
        {
            if (factor is Constant c)
            {
                coefficient *= c.Value;
                continue;
            }

            var (baseExpr, exponent) = AsPower(factor);

            // Merge into the first group with the same base that allows it; otherwise start
            // a new group (e.g. x and x^-1 stay apart in Strict mode unless x != 0 is known).
            int index = 0;
            while (index < groups.Count &&
                   !(groups[index].Base.Equals(baseExpr) && CanMergeExponents(baseExpr, groups[index].Exponent, exponent, context)))
                index++;

            if (index < groups.Count)
                groups[index] = (baseExpr, AddExponents(groups[index].Exponent, exponent));
            else
                groups.Add((baseExpr, exponent));
        }

        // 0 * anything is left to the dedicated rule in SimplifyProduct.
        if (coefficient.IsZero)
            return null;

        // A lone -1 is written as a negation (-(x^2*y)) rather than -1 * x^2 * y.
        bool negate = coefficient == Rational.MinusOne;
        Expr? result = coefficient.IsOne || negate ? null : coefficient;
        foreach (var (baseExpr, exponent) in groups)
        {
            Expr term = IsOne(exponent) ? baseExpr : exponent is Constant e && e.Value == Half ? new Sqrt(baseExpr) : baseExpr.Pow(exponent);
            result = result is null ? term : result * term;
        }

        result ??= negate ? 1 : coefficient;
        if (negate)
            result = -result;
        return result.Equals(expr) ? null : result;
    }

    // A factor that the product leaves as it is: not a number, product, negation or sum of negative
    // terms, which go into the coefficient, nor a power 1 or 1/2, which is written otherwise.
    private static bool IsSettledFactor(Expr f) =>
        f is not (Constant or Multiply or Negate) &&
        !(f is Add or Subtract && HasNegativeSign(f)) &&
        !(f is Power(_, Constant { Value: var e }) && (e.IsOne || e == Half));

    private static Expr Product(List<Expr> factors) =>
        factors.Count == 0 ? 1 : factors.Aggregate(static (product, factor) => product * factor);

    private static Expr Quotient(List<Expr> top, List<Expr> bottom) =>
        bottom.Count == 0 ? Product(top) : Product(top) / Product(bottom);

    private static bool AnyFactor(Expr e, Func<Expr, bool> test)
    {
        if (e is not (Multiply or Divide or Negate))
            return test(e);

        foreach (Expr child in e.Children)
            if (AnyFactor(child, test))
                return true;
        return false;
    }

    // Calls found(factor, below) for the factors of a product or quotient, also of one below when
    // nested, and returns whether the minus signs leave it negative.
    private static bool SplitFactors(Expr e, bool below, bool nested, Action<Expr, bool> found)
    {
        switch (e)
        {
            case Multiply(var l, var r):
                return SplitFactors(l, below, nested, found) ^ SplitFactors(r, below, nested, found);
            case Divide(var n, var d) when nested || !below:
                return SplitFactors(n, below, nested, found) ^ SplitFactors(d, !below, nested, found);
            case Negate(var a):
                return !SplitFactors(a, below, nested, found);
            default:
                found(e, below);
                return false;
        }
    }

    // Negations anywhere in the chain are pulled out into the coefficient, so that
    // -x * y * x merges to -(x^2*y) and x * (-y) * x * (-y) to x^2 * y^2.
    private static void FlattenProduct(Expr expr, List<Expr> factors, ref Rational coefficient)
    {
        switch (expr)
        {
            case Multiply(var l, var r):
                FlattenProduct(l, factors, ref coefficient);
                FlattenProduct(r, factors, ref coefficient);
                break;

            case Negate(var inner):
                coefficient = -coefficient;
                FlattenProduct(inner, factors, ref coefficient);
                break;

            // (a + 1)^2 * (-a - 1) = -(a + 1)^3: a sum of negative terms gives its minus to the
            // coefficient, so that it merges with the same sum elsewhere.
            case Add or Subtract when HasNegativeSign(expr):
                coefficient = -coefficient;
                factors.Add(Negated(expr).Canonicalize());
                break;

            default:
                factors.Add(expr);
                break;
        }
    }

    private static (Rational Coefficient, Dictionary<Expr, Rational> Factors) ExtractFactors(Expr expr, bool roots = false)
    {
        var factors = new Dictionary<Expr, Rational>();
        Rational coefficient = Rational.One;
        CollectFactors(expr, factors, ref coefficient, roots);
        return (coefficient, factors);
    }

    // With roots, x^(3/2) and sqrt(x) count as powers of x too; a root of a number stays a factor of
    // its own, for ExactValues.
    private static void CollectFactors(Expr expr, Dictionary<Expr, Rational> factors, ref Rational coefficient, bool roots)
    {
        switch (expr)
        {
            case Multiply(var l, var r):
                CollectFactors(l, factors, ref coefficient, roots);
                CollectFactors(r, factors, ref coefficient, roots);
                break;

            case Negate(var inner):
                coefficient = -coefficient;
                CollectFactors(inner, factors, ref coefficient, roots);
                break;

            case Constant c:
                coefficient *= c.Value;
                break;

            case Power(var b, Constant e) when e.Value.IsInteger || roots && b is not Constant:
                AddExponent(factors, b, e.Value);
                break;

            case Sqrt(var b) when roots && b is not Constant:
                AddExponent(factors, b, Half);
                break;

            default:
                AddExponent(factors, expr, Rational.One);
                break;
        }
    }

    private static void AddExponent(Dictionary<Expr, Rational> factors, Expr baseExpr, Rational exponent)
    {
        factors[baseExpr] = factors.TryGetValue(baseExpr, out Rational existing)
            ? existing + exponent
            : exponent;
    }

    private static void AddFactor(Dictionary<Expr, Rational> factors, Expr factor, ref Rational coefficient)
    {
        if (factor is Constant c)
            coefficient *= c.Value;
        else
            AddExponent(factors, factor, Rational.One);
    }

    private static void TakeOne(Dictionary<Expr, Rational> factors, Expr factor)
    {
        if (factors[factor].IsOne)
            factors.Remove(factor);
        else
            factors[factor] -= Rational.One;
    }

    private static Expr BuildProduct(Rational coefficient, Dictionary<Expr, Rational> factors)
    {
        Expr? result = coefficient.IsOne ? null : new Constant(coefficient);

        foreach (var (baseExpr, exponent) in factors)
        {
            Expr term = exponent.IsOne ? baseExpr : new Power(baseExpr, new Constant(exponent));
            result = result is null ? term : new Multiply(result, term);
        }

        return result ?? new Constant(coefficient); // everything cancelled: a pure coefficient (often 1)
    }

    // The product of the constant factors of a product: 6 for -2x * (-3y), 1 for anything else.
    private static Rational ConstantFactor(Expr expr) => expr switch
    {
        Constant c => c.Value,
        Negate(var a) => -ConstantFactor(a),
        Multiply(var l, var r) => ConstantFactor(l) * ConstantFactor(r),
        _ => Rational.One
    };
}
