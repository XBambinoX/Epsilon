namespace Epsilon.Core;

/// <summary>Brings expressions into a canonical form so that equal expressions compare equal more often.</summary>
public static class Canonicalizer
{
    /// <summary>
    /// Flattens and sorts sums and products into a fixed order (<c>1 + x</c> and <c>x + 1</c> become
    /// the same tree) without otherwise simplifying. <see cref="Simplifier.Simplify(Expr, SimplifyMode)"/>
    /// already returns canonical expressions. A tree that is already canonical is returned as the
    /// same instance; otherwise the parts that don't change are reused.
    /// </summary>
    public static Expr Canonicalize(this Expr expr)
    {
        if (expr.IsCanonical)
            return expr;

        Expr result = expr switch
        {
            Add add => CanonicalizeAddChain(add),
            Multiply multiply => CanonicalizeMultiplyChain(multiply),

            // Every other node type: recurse into children via the shared walker,
            // reusing Canonicalize itself so nested Add/Multiply chains still get
            // flattened and sorted, not just generically rebuilt.
            _ => expr.MapChildren(static child => child.Canonicalize())
        };
        result.IsCanonical = true;
        return result;
    }

    // ---- Add: flatten -> canonicalize each term in place -> sort globally -> rebuild ----

    private static Expr CanonicalizeAddChain(Add add)
    {
        if (InOrder<Add>(add, CompareTerms, static (a, b) => new Add(a, b)) is { } ordered)
            return ordered;

        var terms = new List<Expr>();
        FlattenAdd(add, terms);

        for (int i = 0; i < terms.Count; i++)
            terms[i] = terms[i].Canonicalize();

        SortIfNeeded(terms, CompareTerms);
        return RebuildLeftAssociative(terms, add, static (a, b) => new Add(a, b));
    }

    private static int CompareTerms(Expr a, Expr b) =>
        AddRank(a).CompareTo(AddRank(b)) is var ranks and not 0 ? ranks : StructuralCompare(a, b);

    private static void FlattenAdd(Expr expr, List<Expr> terms)
    {
        if (expr is Add(var l, var r))
        {
            FlattenAdd(l, terms);
            FlattenAdd(r, terms);
        }
        else
        {
            terms.Add(expr);
        }
    }

    // ---- Multiply: same idea ----

    private static Expr CanonicalizeMultiplyChain(Multiply multiply)
    {
        if (InOrder<Multiply>(multiply, CompareFactors, static (a, b) => new Multiply(a, b)) is { } ordered)
            return ordered;

        var factors = new List<Expr>();
        FlattenMultiply(multiply, factors);

        for (int i = 0; i < factors.Count; i++)
            factors[i] = factors[i].Canonicalize();

        SortIfNeeded(factors, CompareFactors);
        return RebuildLeftAssociative(factors, multiply, static (a, b) => new Multiply(a, b));
    }

    private static int CompareFactors(Expr a, Expr b) =>
        MultiplyRank(a).CompareTo(MultiplyRank(b)) is var ranks and not 0 ? ranks : StructuralCompare(a, b);

    private static void FlattenMultiply(Expr expr, List<Expr> factors)
    {
        if (expr is Multiply(var l, var r))
        {
            FlattenMultiply(l, factors);
            FlattenMultiply(r, factors);
        }
        else
        {
            factors.Add(expr);
        }
    }

    // Most chains have two items, or one more item after a chain that is canonical: rules build them
    // so. Those need no lists. Null for the others.
    private static Expr? InOrder<TChain>(Expr chain, Comparison<Expr> comparison, Func<Expr, Expr, Expr> build) where TChain : Expr
    {
        Expr left = chain.Children[0], right = chain.Children[1];
        if (right is TChain || left is TChain && !left.IsCanonical)
            return null;

        Expr first = left.Canonicalize(), second = right.Canonicalize();
        if (comparison(first is TChain ? first.Children[1] : first, second) <= 0)
            return ReferenceEquals(first, left) && ReferenceEquals(second, right) ? chain : build(first, second);
        return first is TChain ? null : build(second, first);
    }

    // Usually the items already are in order (Simplify canonicalizes trees that are canonical
    // but for one changed term), and checking that is linear. Skipping the sort also keeps
    // equal items where they were, which an unstable sort may swap.
    private static void SortIfNeeded(List<Expr> items, Comparison<Expr> comparison)
    {
        for (int i = 1; i < items.Count; i++)
        {
            if (comparison(items[i - 1], items[i]) > 0)
            {
                items.Sort(comparison);
                return;
            }
        }
    }

    private static Expr RebuildLeftAssociative(List<Expr> items, Expr original, Func<Expr, Expr, Expr> build)
    {
        var spine = new List<Expr>();
        for (Expr node = original; node.GetType() == original.GetType(); node = node.Children[0])
            spine.Add(node);
        spine.Reverse();

        Expr result = items[0];
        for (int i = 1; i < items.Count; i++)
        {
            Expr? existing = i - 1 < spine.Count ? spine[i - 1] : null;
            result = existing is not null &&
                     ReferenceEquals(existing.Children[0], result) &&
                     ReferenceEquals(existing.Children[1], items[i])
                ? existing
                : build(result, items[i]);
            result.IsCanonical = true;
        }

        return result;
    }

    // Lower rank sorts first: variable terms, then real constants, then terms containing i
    private static int AddRank(Expr e) =>
        !IsPureConstant(e) ? 0 :
        ContainsImaginaryUnit(e) ? 2 :
        1;

    private static int MultiplyRank(Expr e) => e switch
    {
        Constant => 0,
        Negate(Constant) => 0,
        _ => 1
    };

    private static bool IsPureConstant(Expr e) => e switch
    {
        Constant => true,
        Pi => true,
        EulerNumber => true,
        ImaginaryUnit => true,
        Negate(var a) => IsPureConstant(a),
        Add(var l, var r) => IsPureConstant(l) && IsPureConstant(r),
        Subtract(var l, var r) => IsPureConstant(l) && IsPureConstant(r),
        Multiply(var l, var r) => IsPureConstant(l) && IsPureConstant(r),
        Divide(var l, var r) => IsPureConstant(l) && IsPureConstant(r),
        Power(var b, var ex) => IsPureConstant(b) && IsPureConstant(ex),
        _ => false
    };

    private static bool ContainsImaginaryUnit(Expr e) => e switch
    {
        ImaginaryUnit => true,
        Negate(var a) => ContainsImaginaryUnit(a),
        Add(var l, var r) => ContainsImaginaryUnit(l) || ContainsImaginaryUnit(r),
        Subtract(var l, var r) => ContainsImaginaryUnit(l) || ContainsImaginaryUnit(r),
        Multiply(var l, var r) => ContainsImaginaryUnit(l) || ContainsImaginaryUnit(r),
        Divide(var l, var r) => ContainsImaginaryUnit(l) || ContainsImaginaryUnit(r),
        Power(var b, var ex) => ContainsImaginaryUnit(b) || ContainsImaginaryUnit(ex),
        _ => false
    };

    // Total order used to sort terms and factors: by node type name, then by payload
    // (Constant value, Variable name), then child by child. Generic over Children, so
    // it covers every node type without listing them.
    internal static int StructuralCompare(Expr a, Expr b)
    {
        if (ReferenceEquals(a, b))
            return 0;

        // Full name, not just Name: a Sin node from another module must not tie with
        // Epsilon.Core.Sin, or the canonical order of the two would depend on input order.
        // (Core types share one namespace, so their relative order is unchanged.)
        int typeCompare = string.CompareOrdinal(TypeKey(a), TypeKey(b));
        if (typeCompare != 0)
            return typeCompare;

        int payloadCompare = a.ComparePayload(b);
        if (payloadCompare != 0)
            return payloadCompare;

        ImmutableArray<Expr> left = a.Children, right = b.Children;
        for (int i = 0; i < Math.Min(left.Length, right.Length); i++)
        {
            int childCompare = StructuralCompare(left[i], right[i]);
            if (childCompare != 0)
                return childCompare;
        }

        return left.Length.CompareTo(right.Length);
    }

    private static string TypeKey(Expr expr) => expr.GetType().FullName ?? expr.GetType().Name;
}
