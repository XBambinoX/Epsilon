namespace Epsilon.Core;

// Derivatives of functions given by cases. At a join - where one formula goes over to another, or
// a step function jumps - there is none, even if the two sides happen to meet smoothly; between
// the joins each case is differentiated on its own. A join is written as the condition that holds
// everywhere else: x != floor(x) for floor(x), x != 0 for sign(x).
internal static class PiecewiseDerivative
{
    private const int MaxFormulas = 16;

    // As it is shown, and in normal form (null if it has none).
    private readonly record struct Join(Condition Shown, Condition? Normal)
    {
        public bool IsImplied(Assumptions known) => Normal is not null && known.Decide(Normal) == true;

        // x > 1 for x != 1 where the branches before leave x >= 1.
        public Join Tightened(Assumptions known) =>
            Normal is not null && known.Tightened(Normal) is var tight && !tight.Equals(Normal) ? new Join(tight, tight) : this;
    }

    public static Expr Of(Expr function, string variable)
    {
        Piecewise? cases = function as Piecewise ?? Simplifier.CasesOutside(function) ?? function switch
        {
            Min(var a, var b) => new Piecewise([(a, a < b)], b),
            Max(var a, var b) => new Piecewise([(a, a > b)], b),
            _ => null,
        };
        return cases is null ? OfStep(function, variable) : OfCases(cases, variable);
    }

    private static Expr OfCases(Piecewise piecewise, string variable)
    {
        var branches = new List<PiecewiseBranch>();
        var joins = new List<Join>();
        // The ways in which the branches with a guard fail, see FailsIn.
        List<List<Condition>> failures = [[]];
        // What holds where the branches before don't, with the joins left out, and what of it their
        // conditions say by themselves: after x < 1 and x < 2 & x != 1 it is x >= 2, but only x >= 1 is said.
        Assumptions reached = Assumptions.None, said = Assumptions.None;

        foreach (var (value, all) in piecewise.Branches)
        {
            var conditions = new List<Condition>();
            var own = new List<Join>();
            var fails = new List<List<Condition>>();
            int defined = 0;
            Assumptions inside = said;
            Condition? normal = null;

            foreach (Condition condition in all)
            {
                var joinsHere = new List<Join>();
                AddJoins(joinsHere, condition.Left, variable);
                AddJoins(joinsHere, condition.Right, variable);
                Expr difference = AddMeeting(joinsHere, condition, variable, out bool movesAsAWhole);
                Condition open = movesAsAWhole ? Open(condition) : condition;
                conditions.Add(open);
                // Those that always have a value go first, else the others would leave it undefined.
                fails.Insert(IsDefined(condition) ? defined++ : fails.Count, FailsIn(condition, joinsHere, movesAsAWhole));
                own.AddRange(joinsHere.Except(own));

                normal = Simplifier.NormalForm(difference, open.Comparison);
                if (normal is not null)
                    inside = inside.Given(normal);
            }

            AddBranches(value, conditions, [.. joins, .. own.Except(joins)], inside);

            if (all.Length > 1 && defined < all.Length && failures.Count * all.Length <= MaxFormulas)
            {
                failures = [.. failures.SelectMany(before => fails.Select(now => (List<Condition>)[.. before, .. now]))];
                continue;
            }

            if (all.Length == 1 && normal is not null)
            {
                Condition opposite = normal.Opposite();
                reached = reached.Given(opposite);
                if (branches[^1].Conditions.Length == 1)
                    said = said.Given(opposite);
            }

            own = own.ConvertAll(join => join.Tightened(reached));
            Assumptions after = own.Select(join => join.Normal).OfType<Condition>()
                .Aggregate(Assumptions.None, (known, condition) => known.Given(condition));
            joins = [.. joins.Select(join => join.Tightened(reached)).Where(join => !join.IsImplied(after)), .. own];
            joins.RemoveAll(join => join.IsImplied(said));
        }

        if (piecewise.Otherwise is { } otherwise)
        {
            if (joins.Count == 0 && failures is [{ Count: 0 }])
                return new Piecewise(branches, Expr.DerivativeOf(otherwise, variable));
            AddBranches(otherwise, [], joins, said);
        }
        return new Piecewise(branches);

        void AddBranches(Expr value, List<Condition> conditions, List<Join> needed, Assumptions inside)
        {
            Expr derivative = Expr.DerivativeOf(value, variable);
            conditions.AddRange(Needed(needed, inside));
            foreach (List<Condition> failure in failures)
                branches.Add(new PiecewiseBranch(derivative, [.. conditions, .. failure]));
        }
    }

    private static List<Condition> Needed(List<Join> joins, Assumptions inside)
    {
        // The last ones first: x > 2 makes x != 1 superfluous.
        var needed = new List<Condition>();
        for (int i = joins.Count - 1; i >= 0; i--)
        {
            if (joins[i].IsImplied(inside))
                continue;
            needed.Add(joins[i].Shown);
            if (joins[i].Normal is { } normal)
                inside = inside.Given(normal);
        }
        needed.Reverse();
        return needed;
    }

    // Where the condition fails, away from its joins. After a branch for x > 0 & ln(x) < 1 the next
    // ones are split into x < 0 and ln(x) > 1: x != 0 & ln(x) != 1 would leave out all x < 0.
    private static List<Condition> FailsIn(Condition condition, List<Join> joins, bool movesAsAWhole) =>
        movesAsAWhole && condition.Comparison != Comparison.NotEqual
            ? [Open(condition.Opposite()), .. joins.SkipLast(1).Select(join => join.Shown)]
            : [condition.Opposite(), .. joins.Select(join => join.Shown)];

    private static bool IsDefined(Condition condition) => IsDefined(condition.Left) && IsDefined(condition.Right);

    private static bool IsDefined(Expr expr) => Simplifier.DefinedForDomain(expr, Assumptions.None, SimplifyMode.Strict);

    private static Condition Open(Condition condition) => condition.Comparison switch
    {
        Comparison.LessOrEqual => new Condition(condition.Left, Comparison.Less, condition.Right),
        Comparison.GreaterOrEqual => new Condition(condition.Left, Comparison.Greater, condition.Right),
        _ => condition,
    };

    private static Expr OfStep(Expr step, string variable)
    {
        var joins = new List<Join>();
        AddJoins(joins, step, variable);
        return joins.Count == 0
            ? 0
            : new Piecewise([new PiecewiseBranch(0, [.. joins.Select(join => join.Shown)])]);
    }

    private static void AddJoins(List<Join> joins, Expr expr, string variable)
    {
        if (!expr.DependsOn(variable))
            return;

        foreach (Expr child in expr.Children)
            AddJoins(joins, child, variable);

        switch (expr)
        {
            case Floor or Ceiling or Round:
                Expr steps = expr is Round(var v) ? v + new Rational(1, 2) : expr.Children[0];
                foreach (Expr moving in Moving(steps.Simplify(), variable))
                    Add(joins, moving, new Floor(moving));
                break;
            case Sign(var u):
                foreach (Expr moving in Moving(u.Simplify(), variable))
                    Add(joins, moving, 0);
                break;
            case Piecewise(var branches, _):
                foreach (Condition condition in branches.SelectMany(branch => branch.Conditions))
                    AddMeeting(joins, condition, variable, out _);
                break;
        }
    }

    // Where the two sides are equal. Returns their difference.
    private static Expr AddMeeting(List<Join> joins, Condition condition, string variable, out bool movesAsAWhole)
    {
        Expr difference = new Subtract(condition.Left, condition.Right).Simplify();
        List<Expr> moving = Moving(difference, variable);
        movesAsAWhole = moving is [var only] && ReferenceEquals(only, difference);
        if (movesAsAWhole)
            Add(joins, condition.Left, condition.Right);
        else
            foreach (Expr formula in moving)
                Add(joins, formula, 0);
        return difference;
    }

    private static void Add(List<Join> joins, Expr left, Expr right)
    {
        if (!left.HasVariables())
            (left, right) = (right, left);

        var join = new Join(
            new Condition(left, Comparison.NotEqual, right),
            Simplifier.NormalForm(new Subtract(left, right).Simplify(), Comparison.NotEqual));
        if (!joins.Contains(join))
            joins.Add(join);
    }

    // u itself if it changes with the variable between the joins. Where one of its cases stays
    // the same, only the others: max(x, 0) is 0 for all x < 0, and floor of it doesn't jump there.
    private static List<Expr> Moving(Expr u, string variable)
    {
        if (!Moves(u, variable))
            return [];

        List<Expr> formulas = [.. Formulas(u).Select(formula => formula.Simplify()).Distinct()];
        List<Expr> moving = formulas.FindAll(formula => Moves(formula, variable));
        return moving.Count < formulas.Count && moving.TrueForAll(IsDefined) ? moving : [u];
    }

    private static bool Moves(Expr expr, string variable) => expr switch
    {
        Floor or Ceiling or Round or Sign => false,
        Piecewise cases => cases.Values.Any(value => Moves(value, variable)),
        { Children.IsEmpty: true } => expr.DependsOn(variable),
        _ => expr.Children.Any(child => Moves(child, variable)),
    };

    private static List<Expr> Formulas(Expr expr)
    {
        List<Expr> formulas = [expr];
        switch (expr)
        {
            case Floor or Ceiling or Round or Sign:
                break;
            case Min or Max:
                formulas = [.. expr.Children.SelectMany(Formulas)];
                break;
            case Abs(var u):
                formulas = Formulas(u);
                formulas.AddRange([.. formulas.Select(formula => -formula)]);
                break;
            case Piecewise piecewise:
                formulas = [.. piecewise.Values.SelectMany(Formulas)];
                break;
            default:
                for (int i = 0; i < expr.Children.Length && formulas.Count <= MaxFormulas; i++)
                    if (Formulas(expr.Children[i]) is { Count: > 1 } cases)
                        formulas = [.. formulas.SelectMany(formula => cases.Select(one => With(formula, i, one)))];
                break;
        }
        return formulas.Count <= MaxFormulas ? formulas : [expr];
    }

    private static Expr With(Expr expr, int index, Expr child)
    {
        Expr[] children = [.. expr.Children];
        children[index] = child;
        return expr.WithChildren(children);
    }
}
