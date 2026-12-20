namespace Epsilon.Core;

public static partial class Simplifier
{
    // A condition of a branch: as it is shown, in normal form (null if it has none), and whether
    // the branches before leave it open. 0 <= x of 0 <= x < 1 isn't needed after a branch for
    // x < 0, but stays shown, so that each branch reads on its own.
    private readonly record struct BranchCondition(Condition Shown, Condition? Normal, bool Needed);

    // Before: what holds where the branch is tried; Inside: what holds where its value is taken.
    private sealed record OpenBranch(Expr Value, List<BranchCondition> Conditions, Context Before, Context Inside)
    {
        public List<BranchCondition> Needed => Conditions.FindAll(condition => condition.Needed);
    }

    // A branch that can't be reached goes; one that always holds ends the list; a value is
    // simplified under its conditions, and where the branches before it fail. A condition is
    // dropped only where the value is the same without it: piecewise(0, x != 0) stays as it is.
    private static Expr SimplifyPiecewise(Piecewise piecewise, Context outer)
    {
        var branches = new List<OpenBranch>();
        Context reached = outer;

        List<PiecewiseBranch> all = AllBranches(piecewise, out Expr? otherwise);
        foreach (PiecewiseBranch branch in all)
        {
            if (Open(branch, outer, reached) is not { } open)
                continue;

            if (open.Needed.Count == 0)
            {
                otherwise = branch.Value;
                break;
            }

            open = open with { Value = Simplified(branch.Value, open.Inside) };
            if (branches.Count > 0 && Joined(branches[^1], open, outer) is { } joined)
            {
                branches.RemoveAt(branches.Count - 1);
                open = joined;
            }

            branches.Add(open);
            reached = open.Needed is [{ Normal: { } only }]
                ? Given(open.Before, new Condition(only.Left, only.Comparison.Opposite(), only.Right))
                : open.Before;
        }

        if (otherwise is null)
            return branches.Count > 0 ? Build(branches, null) : Nowhere(piecewise, outer);

        Expr last = Simplified(otherwise, reached);
        while (branches.Count > 0 && IsCovered(branches[^1], ref last, ref otherwise))
            branches.RemoveAt(branches.Count - 1);

        return branches.Count > 0 ? Build(branches, last) : last;
    }

    // Whether the value after the last branch is right in the branch too: piecewise(0, x = 0, x)
    // is x. last is otherwise simplified where the branch fails, and then where it is tried.
    private static bool IsCovered(OpenBranch branch, ref Expr last, ref Expr otherwise)
    {
        if (!branch.Conditions.TrueForAll(condition => IsDefined(condition.Shown, branch.Before)))
            return false;

        // A value with cases of its own is only compared below: trying it under one more set of
        // conditions at every level would take time exponential in the depth.
        if (!HasCases(otherwise) && branch.Value.Equals(Simplified(otherwise, branch.Inside)))
        {
            // Not y / x for piecewise(0, y = 0, y / x): it has no value at x = y = 0.
            Expr everywhere = Simplified(otherwise, branch.Before);
            if (DefinedForDomain(everywhere, branch.Inside.Assumptions, SimplifyMode.Strict))
            {
                last = everywhere;
                return true;
            }
        }

        if (!branch.Value.Equals(last))
            return false;
        otherwise = last;
        return true;
    }

    // With the branches of a Piecewise that is the Otherwise of another in one list.
    private static List<PiecewiseBranch> AllBranches(Piecewise piecewise, out Expr? otherwise)
    {
        List<PiecewiseBranch> branches = [.. piecewise.Branches];
        while ((otherwise = piecewise.Otherwise) is Piecewise next)
        {
            branches.AddRange(next.Branches);
            piecewise = next;
        }
        return branches;
    }

    private static Expr Build(List<OpenBranch> branches, Expr? otherwise)
    {
        IEnumerable<PiecewiseBranch> all = branches.Select(
            branch => new PiecewiseBranch(branch.Value, [.. branch.Conditions.Select(condition => condition.Shown)]));

        return otherwise is Piecewise(var more, var last)
            ? new Piecewise([.. all, .. more], last)
            : new Piecewise([.. all], otherwise);
    }

    // No branch can be reached and there is no Otherwise: one branch is left to say so.
    private static Expr Nowhere(Piecewise piecewise, Context context)
    {
        var (value, conditions) = piecewise.Branches[0];
        return new Piecewise([new PiecewiseBranch(
            Simplified(value, context),
            [.. conditions.Select(c => new Condition(Simplified(c.Left, context), c.Comparison, Simplified(c.Right, context)))])]);
    }

    // The conditions of a branch, without those that outer or the others imply: x > 1 for
    // x > 0 & x > 1. Null if they can't all hold.
    private static OpenBranch? Open(PiecewiseBranch branch, Context outer, Context before)
    {
        IReadOnlyList<Condition> conditions = branch.Conditions;
        while (true)
        {
            var open = new List<BranchCondition>();
            Context inside = before;
            Assumptions alone = outer.Assumptions; // without what the branches before rule out

            foreach (Condition condition in conditions)
            {
                var simplified = new Condition(Simplified(condition.Left, inside), condition.Comparison, Simplified(condition.Right, inside));
                Expr difference = Simplified(new Subtract(simplified.Left, simplified.Right), inside);
                Condition? normal = NormalForm(difference, condition.Comparison);

                bool? holds = Decide(simplified, difference, normal, inside);
                if (holds == false)
                    return null;
                if (holds == true && (normal is null || alone.Decide(normal) == true))
                    continue;

                if (holds is null && normal is not null && inside.Assumptions.Tightened(normal) is var tight && !tight.Equals(normal))
                    (normal, simplified) = (tight, Split(tight, inside));

                open.Add(new BranchCondition(Shown(simplified, normal, inside), normal, Needed: holds is null));
                if (normal is not null)
                {
                    inside = Given(inside, normal);
                    alone = alone.Given(normal);
                }
            }

            if (open.Count < 2 || !DropImpliedByLater(open, outer))
                return new OpenBranch(branch.Value, open, before, inside);
            conditions = open.ConvertAll(condition => condition.Shown);
        }
    }

    private static bool DropImpliedByLater(List<BranchCondition> conditions, Context outer)
    {
        int count = conditions.Count;
        Assumptions later = outer.Assumptions;
        for (int i = count - 1; i >= 0; i--)
        {
            if (conditions[i].Normal is not { } normal)
                continue;
            if (later.Decide(normal) == true && IsDefined(conditions[i].Shown, outer))
                conditions.RemoveAt(i);
            else
                later = later.Given(normal);
        }
        return conditions.Count < count;
    }

    // Two branches in a row with the same value are one if the first lies inside what the second
    // still needs, or both compare the same two sides:
    // piecewise(1, x < 0, 1, 0 <= x < 1, 2) = piecewise(1, x < 1, 2), and
    // piecewise(1, x < 0, 1, x > 0, 2) = piecewise(1, x != 0, 2).
    private static OpenBranch? Joined(OpenBranch first, OpenBranch second, Context outer)
    {
        if (!first.Value.Equals(second.Value))
            return null;

        List<BranchCondition> needed = second.Needed;
        List<Condition> conditions;
        if (first.Needed is [{ Normal: { } a }] && needed is [{ Normal: { } b }] && a.Left.Equals(b.Left) && a.Right.Equals(b.Right) &&
            Comparisons.Where(sign => a.Comparison.Holds(sign) || b.Comparison.Holds(sign)) is { } either)
            conditions = [Split(new Condition(a.Left, either, a.Right), first.Before)];
        else if (first.Conditions.TrueForAll(condition => IsDefined(condition.Shown, first.Before)) && needed.TrueForAll(HoldsInFirst))
            conditions = needed.ConvertAll(condition => condition.Shown);
        else
            return null;

        return Open(new PiecewiseBranch(second.Value, conditions), outer, first.Before) is { Needed.Count: > 0 } joined ? joined : null;

        // And has a value: sqrt(x) > -1 is undefined, not true, inside x < 0.
        bool HoldsInFirst(BranchCondition condition) =>
            condition.Normal is { } normal && first.Inside.Assumptions.Decide(normal) == true &&
            (first.Needed.Exists(known => normal.Left.Equals(known.Normal?.Left)) ||
             IsDefined(condition.Shown, first.Inside with { Mode = SimplifyMode.Strict }));
    }

    // null where it isn't known, or where a side may have no value.
    private static bool? Decide(Condition condition, Expr difference, Condition? normal, Context context)
    {
        bool? holds = normal is null
            ? SignOfNumber(difference) is { } sign ? condition.Comparison.Holds(sign) : null
            : context.Assumptions.Decide(normal);
        return holds is not null && IsDefined(condition, context) ? holds : null;
    }

    private static bool? IsAtMost(Expr a, Expr b, Context context)
    {
        Expr difference = Simplified(new Subtract(a, b), context);
        return Decide(new Condition(a, Comparison.LessOrEqual, b), difference, NormalForm(difference, Comparison.LessOrEqual), context);
    }

    // Whether the sides have values, so that the condition can be decided or dropped.
    private static bool IsDefined(Condition condition, Context context) =>
        IsDefined(condition.Left, context) && IsDefined(condition.Right, context);

    private static bool IsDefined(Expr side, Context context) =>
        ScanConstantParts(side, real: true) is not null && DefinedForDomain(side, context.Assumptions, context.Mode);

    private static bool HasCases(Expr expr) => expr is Piecewise || expr.Children.Any(HasCases);

    private static Expr Simplified(Expr expr, Context context) =>
        SimplifyCached(expr, context.Assumptions, context.Mode, context.Cache);

    // One context for one condition, whoever asks: the next pass finds what this one simplified.
    private static Context Given(Context context, Condition? normal)
    {
        if (normal is null)
            return context;
        if (context.Cache.Given.TryGetValue(normal, out Context known))
            return known;

        Assumptions assumptions = context.Assumptions.Given(normal);
        return context.Cache.Given[normal] = ReferenceEquals(assumptions, context.Assumptions)
            ? context
            : new Context(assumptions, context.Mode, new SimplifyCache());
    }

    // "difference compares so with 0" with the numbers on the right, the terms in a fixed order,
    // the first one positive, and without a common factor: 4 - 2x - 2y > 0 is x + y < 2. However
    // a condition was typed, its normal form is the same. Null without variables, or if the
    // right side has no real value.
    internal static Condition? NormalForm(Expr difference, Comparison comparison)
    {
        var terms = new List<(Rational Coefficient, Expr Term)>();
        var numbers = new List<(Rational Coefficient, Expr Term)>();
        Rational constant = Rational.Zero;
        foreach (var (coefficient, term) in CollectTerms(difference, static term => term))
        {
            if (term is Constant { Value: var value })
                constant += coefficient * value;
            else
                (HasVariables(term) ? terms : numbers).Add((coefficient, term));
        }

        if (terms.Count == 0 || terms.Exists(t => t.Coefficient.IsZero))
            return null;

        terms.Sort(static (a, b) => Canonicalizer.StructuralCompare(a.Term, b.Term));
        Rational scale = Rational.One / CommonFactor(terms);
        if (terms[0].Coefficient.Sign < 0)
            (scale, comparison) = (-scale, comparison.Reversed());

        Expr right = new Constant(-constant * scale);
        if (numbers.Count > 0)
        {
            right = BuildSum(numbers.ConvertAll(n => (-n.Coefficient * scale, n.Term)), -constant * scale).Simplify();
            if (right is not Constant && !(RealValue(right) is { } value && double.IsFinite(value)))
                return null;
        }

        return new Condition(BuildSum(terms.ConvertAll(t => (t.Coefficient * scale, t.Term)), Rational.Zero), comparison, right);
    }

    private static Rational CommonFactor(List<(Rational Coefficient, Expr Term)> terms)
    {
        System.Numerics.BigInteger numerator = 0, denominator = 1;
        foreach (var (coefficient, _) in terms)
        {
            numerator = System.Numerics.BigInteger.GreatestCommonDivisor(numerator, coefficient.Numerator);
            denominator *= coefficient.Denominator / System.Numerics.BigInteger.GreatestCommonDivisor(denominator, coefficient.Denominator);
        }
        return new Rational(numerator, denominator);
    }

    // The condition as typed, or its normal form if that is shorter: x < 2 for 2x < 4. A number on
    // the left stays there: 0 <= 2x < 4 is 0 <= x < 2.
    private static Condition Shown(Condition typed, Condition? normal, Context context)
    {
        if (normal is null)
            return typed;

        Condition split = Split(normal, context);
        if (NodeCount(split.Left) + NodeCount(split.Right) >= NodeCount(typed.Left) + NodeCount(typed.Right))
            return typed;

        return HasVariables(typed.Left) ? split : new Condition(split.Right, split.Comparison.Reversed(), split.Left);
    }

    // x < y for x - y < 0.
    private static Condition Split(Condition normal, Context context)
    {
        if (normal is not { Left: Add or Subtract, Right: Constant { Value.IsZero: true } })
            return normal;

        ILookup<bool, (Rational Coefficient, Expr Term)> terms =
            CollectTerms(normal.Left, static term => term).ToLookup(t => t.Coefficient.Sign > 0);
        return new Condition(
            Simplified(BuildSum([.. terms[true]], Rational.Zero), context),
            normal.Comparison,
            Simplified(BuildSum([.. terms[false].Select(t => (-t.Coefficient, t.Term))], Rational.Zero), context));
    }
}
