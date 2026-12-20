namespace Epsilon.Core;

public static partial class Simplifier
{
    // A sum is simplified as a whole: each term of the Add/Subtract chain is simplified (through
    // the cache), then like terms, constants and the trigonometric identities are combined over
    // all of them in one pass. Simplifying every prefix of the chain as a node of its own, as for
    // other nodes, took time growing with the square of the number of terms and recursed once per
    // term; binary rules such as sec^2 - tan^2 = 1 also fired only on neighbouring terms.
    private static Expr SimplifySum(Expr sum, Assumptions assumptions, SimplifyMode mode, SimplifyCache cache)
    {
        var raw = CollectTerms(sum, term => SimplifyCached(term, assumptions, mode, cache));
        if (raw.Exists(static t => IsRestricted(t.Term)))
            return WithConditionsOutside(raw);

        Rational constantSum = Rational.Zero;
        var combined = new List<(Rational Coefficient, Expr Term)>();
        var termIndex = new Dictionary<Expr, int>();

        foreach (var (rawCoef, rawTerm) in raw)
        {
            // 0/d, a cancelled term kept for d != 0, is 0 times 1/d: it goes too if others keep d != 0.
            var (coef, term) = rawTerm is Divide(Constant { Value.IsZero: true }, var d)
                ? (Rational.Zero, 1 / d)
                : (rawCoef, rawTerm);

            if (term is Constant c)
            {
                constantSum += coef * c.Value;
                continue;
            }

            if (termIndex.TryGetValue(term, out int existingIndex))
            {
                var (existingCoef, existingTerm) = combined[existingIndex];
                combined[existingIndex] = (existingCoef + coef, existingTerm);
            }
            else
            {
                termIndex[term] = combined.Count;
                combined.Add((coef, term));
            }
        }

        ApplyPythagoreanIdentities(combined, termIndex, ref constantSum, assumptions, mode);

        CollectNegatedSums(combined);
        CollectNumericMultiples(combined, mode);

        var cancelled = combined.Where(t => t.Coefficient.IsZero).Select(t => t.Term).ToList();
        combined.RemoveAll(t => t.Coefficient.IsZero);
        MergeLogarithms(combined);
        MergeExponentialLogarithms(combined, ref constantSum);
        CombineFractions(combined, ref constantSum, assumptions, mode, cache);
        if (cancelled.Count > 0)
            KeepUndefinedCancelledTerms(combined, cancelled, assumptions, mode, cache);
        Expr result = BuildSum(combined, constantSum);
        if (SurdSum(combined, constantSum) is { } surd && surd.ToExpr() is var folded && NodeCount(folded) < NodeCount(result))
            return folded;
        if (combined.Exists(static t => t.Term is Piecewise) && WithCasesOutside(result, new Context(assumptions, mode, cache)) is { } cases)
            return cases;

        // An unchanged sum keeps its instance, and with it the cached hash codes.
        return result.Equals(sum) ? sum : result;
    }

    // Terms that add up to 0 go where that keeps the domain, as 0 * u does. ln(0) - ln(0) stays in
    // either mode
    private static void KeepUndefinedCancelledTerms(
        List<(Rational Coefficient, Expr Term)> terms, List<Expr> cancelled, Assumptions assumptions, SimplifyMode mode,
        SimplifyCache cache)
    {
        HashSet<(DomainKind, Expr)>? domain = null;

        foreach (Expr term in cancelled)
        {
            if (ScanConstantParts(term) is not null)
            {
                var needed = DomainConditions(term, assumptions, mode);
                if (needed.Count == 0)
                    continue;

                if (domain is null)
                {
                    domain = [];
                    foreach (var (_, other) in terms)
                        AddDomainConditions(other, assumptions, mode, domain);
                }

                if (needed.All(condition => IsImplied(condition, domain)))
                    continue;

                domain.UnionWith(needed);
            }

            // In the form 0 * u simplifies to, 0 / y for x/y, so the next pass keeps it as it is.
            terms.Add((Rational.One, SimplifyCached(0 * term, assumptions, mode, cache)));
        }
    }

    // Recurses through Negate, so -(2x) is the term x with coefficient -2 and merges with x.
    private static (Rational Coefficient, Expr Term) ExtractCoefficient(Expr expr) => expr switch
    {
        Negate(var t) when ExtractCoefficient(t) is var (c, inner) => (-c, inner),
        Multiply(Constant c, var t) => (c.Value, t),
        Multiply(var t, Constant c) => (c.Value, t),
        // (2 * sin(t)^2) * R, the chain that Canonicalize builds: the 2 is deeper on the left.
        Multiply(Multiply l, var r) when ExtractCoefficient(l) is ({ IsOne: false } c, var inner) => (c, new Multiply(inner, r)),
        // -4sqrt(3) / 97 is sqrt(3) with -4/97, not -4sqrt(3) with 1/97.
        Divide(var t, Constant c) when !c.Value.IsZero && ExtractCoefficient(t) is var (k, inner) => (k / c.Value, inner),
        _ => (Rational.One, expr)
    };

    // Flattens a chain of Add/Subtract into a flat list of (coefficient, term) pairs, in order,
    // simplifying each term first. A term that simplifies to a sum (ln(exp(a + b))) is flattened
    // too; its own terms are simplified already. The left spine is walked in a loop, not by
    // recursion: a sum of n terms is a chain n levels deep.
    private static List<(Rational Coefficient, Expr Term)> CollectTerms(Expr sum, Func<Expr, Expr> simplifyTerm)
    {
        var terms = new List<(Rational Coefficient, Expr Term)>();
        AddTermsFromTheEnd(sum, Rational.One, simplified: false, simplifyTerm, terms);
        terms.Reverse();
        return terms;
    }

    // The left spine in a loop, last term first: a stack walking it in order would hold every
    // right term of a long sum at once.
    private static void AddTermsFromTheEnd(
        Expr e, Rational sign, bool simplified, Func<Expr, Expr> simplifyTerm, List<(Rational Coefficient, Expr Term)> terms)
    {
        for (; e is Add or Subtract; e = e.Children[0])
            AddTermsFromTheEnd(e.Children[1], e is Subtract ? -sign : sign, simplified, simplifyTerm, terms);

        if (!simplified && simplifyTerm(e) is var simpler && !ReferenceEquals(simpler, e))
        {
            AddTermsFromTheEnd(simpler, sign, simplified: true, simplifyTerm, terms);
            return;
        }

        var (coefficient, term) = ExtractCoefficient(e);
        terms.Add((coefficient * sign, term));
    }

    private static void RemoveTerms(List<(Rational Coefficient, Expr Term)> terms, HashSet<int> indices)
    {
        int i = 0;
        terms.RemoveAll(_ => indices.Contains(i++));
    }

    private static Expr Negated(Expr sum) =>
        BuildSum([.. CollectTerms(sum, term => term).Select(t => (-t.Coefficient, t.Term))], Rational.Zero);

    // Builds c1*t1 + c2*t2 + ... + constant in the given order, writing negative coefficients as
    // subtraction: x - 2y + 3. The coefficients must be nonzero. Also used by Expand.
    internal static Expr BuildSum(IReadOnlyList<(Rational Coefficient, Expr Term)> terms, Rational constant)
    {
        static Expr Rebuild(Rational coef, Expr term) =>
            coef.IsOne ? term : coef == Rational.MinusOne ? -term : coef * term;

        if (terms.Count == 0)
            return constant;

        Expr result = Rebuild(terms[0].Coefficient, terms[0].Term);
        for (int i = 1; i < terms.Count; i++)
        {
            var (coef, term) = terms[i];
            result = coef.Sign < 0 ? result - Rebuild(-coef, term) : result + Rebuild(coef, term);
        }

        return constant.IsZero ? result : constant.Sign < 0 ? result - -constant : result + constant;
    }

    // A sum of numbers a + b sqrt(d) as one, term by term: (sqrt(2) - 2)/2 + 1 = sqrt(2)/2.
    private static QuadraticSurd? SurdSum(List<(Rational Coefficient, Expr Term)> terms, Rational constant)
    {
        QuadraticSurd? total = new QuadraticSurd(constant, 0, 1);
        foreach (var (coefficient, term) in terms)
        {
            if (total is not { } sum || term.HasVariables() || QuadraticSurd.Of(term) is not { } value)
                return null;
            total = sum + value.Times(coefficient);
        }
        return total;
    }
}
