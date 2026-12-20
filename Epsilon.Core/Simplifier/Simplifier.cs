namespace Epsilon.Core;

/// <summary>Algebraic simplification of expressions.</summary>
public static partial class Simplifier
{
    /// <summary>
    /// Simplifies without any assumptions about the variables: folds constants, combines like terms
    /// and factors (<c>2x + 3x = 5x</c>, <c>x*x = x^2</c>), cancels common factors and applies
    /// identities such as <c>sin(x)^2 + cos(x)^2 = 1</c>.
    /// </summary>
    /// <param name="expr">The expression to simplify.</param>
    /// <param name="mode">
    /// Whether rewrites may enlarge the domain (<see cref="SimplifyMode.Generic"/>, the default:
    /// <c>x/x = 1</c>) or must keep it exactly (<see cref="SimplifyMode.Strict"/>).
    /// </param>
    /// <returns>An equivalent expression in canonical form.</returns>
    public static Expr Simplify(this Expr expr, SimplifyMode mode = SimplifyMode.Generic) =>
        expr.Simplify(Assumptions.None, mode);

    /// <summary>
    /// Simplifies using what is known about the variables, which unlocks rules that are only valid
    /// under conditions: with x &gt; 0, <c>sqrt(x^2) = x</c> instead of <c>|x|</c>.
    /// </summary>
    /// <param name="expr">The expression to simplify.</param>
    /// <param name="assumptions">What is known about the variables.</param>
    /// <param name="mode">See <see cref="Simplify(Expr, SimplifyMode)"/>.</param>
    /// <returns>An equivalent expression in canonical form.</returns>
    public static Expr Simplify(this Expr expr, Assumptions assumptions, SimplifyMode mode = SimplifyMode.Generic) =>
        Simplified(expr, new Context(assumptions, mode));

    // What one call goes by, and what it has worked out: it simplifies the same subtrees over and
    // over, as every fixpoint step re-simplifies all children. Sums that didn't come out simpler over
    // a common denominator, and quotients whose sums didn't divide, are kept too: the next step,
    // which checks the result, would try them again.
    private sealed class Context(Assumptions assumptions, SimplifyMode mode)
    {
        public Assumptions Assumptions { get; } = assumptions;
        public SimplifyMode Mode { get; } = mode;
        public bool IsGeneric => Mode == SimplifyMode.Generic;

        public Dictionary<Expr, Expr> Results => field ??= [];
        public HashSet<Expr> Uncombined => field ??= [];
        public HashSet<Expr> Undivided => field ??= [];
        public Dictionary<Condition, Context> Given => field ??= [];
    }

    private static Expr Simplified(Expr expr, Context context)
    {
        // Numbers and variables, half of all nodes, stay out of the dictionary.
        if (expr.Children.IsEmpty && (expr is not Variable x || context.Assumptions.ValueOf(x) is null))
            return expr.Canonicalize();

        if (context.Results.TryGetValue(expr, out Expr? known))
            return known;

        Expr result = IterateToFixpoint(expr.Canonicalize(), context, SimplifyOnce);
        context.Results[expr] = result;
        context.Results.TryAdd(result, result);
        return result;
    }

    private static Expr SimplifyOnce(Expr expr, Context context)
    {
        if (expr is Add or Subtract)
            return SimplifySum(expr, context).Canonicalize();
        if (expr is Piecewise piecewise)
            return SimplifyPiecewise(piecewise, context).Canonicalize();

        Expr withSimplifiedChildren = expr.MapChildren(context, Simplified);
        return WithCasesOutside(withSimplifiedChildren, context) ?? ApplyRules(withSimplifiedChildren, context).Canonicalize();
    }

    private const int MaxSimplifyIterations = 100;
    private const int UntrackedIterations = 8;

    // Applies `step` until the expression stops changing. Every step is an equivalent rewrite,
    // so if two rules undo each other (a cycle) or the steps never settle, any expression seen
    // so far is a correct answer: the smallest one is returned instead of throwing at the user.
    // A repeated expression ends the loop at once, and the choice doesn't depend on where in
    // the cycle it was noticed.
    internal static Expr IterateToFixpoint(Expr start, Func<Expr, Expr> step, int maxIterations = MaxSimplifyIterations) =>
        IterateToFixpoint(start, step, static (e, f) => f(e), maxIterations);

    // With the state passed along, so that the steps of Simplify, run for every subtree, need no
    // closure: those were a good part of what the garbage collector had to clean up.
    private static Expr IterateToFixpoint<TState>(Expr start, TState state, Func<Expr, TState, Expr> step, int maxIterations = MaxSimplifyIterations)
    {
        // Fast path: almost every call settles within a step or two. Simplify runs this for
        // every subtree, so the history below is only built for the rare slow cases.
        Expr current = start;
        int untracked = Math.Min(UntrackedIterations, maxIterations);
        for (int i = 0; i < untracked; i++)
        {
            Expr next = step(current, state);
            if (next.Equals(current))
                return next;
            current = next;
        }

        // Walks on until an expression repeats, so a cycle is always seen in full, whichever
        // of its expressions the fast path stopped at.
        var seen = new List<Expr> { current };
        var seenSet = new HashSet<Expr> { current };

        for (int i = untracked; i < maxIterations; i++)
        {
            Expr next = step(current, state);

            if (next.Equals(current))
                return next;

            if (!seenSet.Add(next))
                break;

            seen.Add(next);
            current = next;
        }

        // The start is a candidate too: if the steps only ever grow it, it's the best answer.
        // Ties are broken by the printed form, not by order, which depends on the entry point.
        return seen.Append(start)
            .OrderBy(NodeCount)
            .ThenBy(e => e.ToString(), StringComparer.Ordinal)
            .First();
    }

    private static int NodeCount(Expr expr)
    {
        int count = 1;
        foreach (Expr child in expr.Children)
            count += NodeCount(child);
        return count;
    }
}
