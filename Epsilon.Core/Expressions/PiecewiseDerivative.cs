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

    public static Expr Of(Expr function, string variable, Func<Expr, Expr> derivative)
    {
        if (function is not Piecewise && Simplifier.CasesOutside(function) is { } outside)
            return OfCases(outside, variable, derivative);

        return function switch
        {
            Piecewise cases => OfCases(cases, variable, derivative),
            Min(var a, var b) => OfCases(new Piecewise([(a, a < b)], b), variable, derivative),
            Max(var a, var b) => OfCases(new Piecewise([(a, a > b)], b), variable, derivative),
            _ => OfStep(function, variable),
        };
    }

    private static Expr OfCases(Piecewise piecewise, string variable, Func<Expr, Expr> derivative)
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
                own.AddRange(joinsHere.Where(join => !own.Contains(join)));

                normal = Simplifier.NormalForm(difference, open.Comparison);
                if (normal is not null)
                    inside = inside.Given(normal);
            }

            AddBranches(derivative(value), conditions, [.. joins, .. own.Where(join => !joins.Contains(join))], inside);

            if (all.Length > 1 && defined < all.Length && failures.Count * all.Length <= MaxFormulas)
            {
                failures = [.. failures.SelectMany(before => fails.Select(now => (List<Condition>)[.. before, .. now]))];
                continue;
            }

            if (all.Length == 1 && normal is not null)
            {
                var opposite = new Condition(normal.Left, normal.Comparison.Opposite(), normal.Right);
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
                return new Piecewise(branches, derivative(otherwise));
            AddBranches(derivative(otherwise), [], joins, said);
        }
        return new Piecewise(branches);

        void AddBranches(Expr value, List<Condition> conditions, List<Join> needed, Assumptions inside)
        {
            conditions.AddRange(Needed(needed, inside));
            foreach (List<Condition> failure in failures)
                branches.Add(new PiecewiseBranch(value, [.. conditions, .. failure]));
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
    private static List<Condition> FailsIn(Condition condition, List<Join> joins, bool movesAsAWhole)
    {
        var opposite = new Condition(condition.Left, condition.Comparison.Opposite(), condition.Right);
        return movesAsAWhole && condition.Comparison != Comparison.NotEqual
            ? [Open(opposite), .. joins.SkipLast(1).Select(join => join.Shown)]
            : [opposite, .. joins.Select(join => join.Shown)];
    }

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
            ? new Constant(0)
            : new Piecewise([new PiecewiseBranch(new Constant(0), [.. joins.Select(join => join.Shown)])]);
    }

    private static void AddJoins(List<Join> joins, Expr expr, string variable)
    {
        if (!expr.DependsOn(variable))
            return;

        foreach (Expr child in expr.Children)
            AddJoins(joins, child, variable);

        switch (expr)
        {
            case Floor(var u):
                AddIntegers(joins, u, variable);
                break;
            case Ceiling(var u):
                AddIntegers(joins, u, variable);
                break;
            case Round(var u):
                AddIntegers(joins, new Add(u, new Constant(new Rational(1, 2))), variable);
                break;
            case Sign(var u):
                foreach (Expr moving in Moving(u.Simplify(), variable))
                    Add(joins, new Condition(moving, Comparison.NotEqual, new Constant(0)));
                break;
            case Piecewise(var branches, _):
                foreach (Condition condition in branches.SelectMany(branch => branch.Conditions))
                    AddMeeting(joins, condition, variable, out _);
                break;
        }
    }

    private static void AddIntegers(List<Join> joins, Expr u, string variable)
    {
        foreach (Expr moving in Moving(u.Simplify(), variable))
            Add(joins, new Condition(moving, Comparison.NotEqual, new Floor(moving)));
    }

    // Where the two sides are equal. Returns their difference.
    private static Expr AddMeeting(List<Join> joins, Condition condition, string variable, out bool movesAsAWhole)
    {
        Expr difference = new Subtract(condition.Left, condition.Right).Simplify();
        List<Expr> moving = Moving(difference, variable);
        movesAsAWhole = moving is [var only] && ReferenceEquals(only, difference);
        if (movesAsAWhole)
            Add(joins, new Condition(condition.Left, Comparison.NotEqual, condition.Right));
        else
            foreach (Expr formula in moving)
                Add(joins, new Condition(formula, Comparison.NotEqual, new Constant(0)));
        return difference;
    }

    private static void Add(List<Join> joins, Condition condition)
    {
        if (!condition.Left.HasVariables())
            condition = new Condition(condition.Right, condition.Comparison, condition.Left);

        var join = new Join(condition, Simplifier.NormalForm(new Subtract(condition.Left, condition.Right).Simplify(), condition.Comparison));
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
        Piecewise(var branches, var otherwise) =>
            branches.Any(branch => Moves(branch.Value, variable)) || otherwise is not null && Moves(otherwise, variable),
        { Children.IsEmpty: true } => expr.DependsOn(variable),
        _ => expr.Children.Any(child => Moves(child, variable)),
    };

    private static List<Expr> Formulas(Expr expr)
    {
        switch (expr)
        {
            case Floor or Ceiling or Round or Sign:
                return [expr];
            case Min or Max:
                return AtMost([.. expr.Children.SelectMany(Formulas)], expr);
            case Abs(var u):
                return AtMost([.. Formulas(u), .. Formulas(u).Select(formula => new Negate(formula))], expr);
            case Piecewise(var branches, var otherwise):
                IEnumerable<Expr> values = branches.Select(branch => branch.Value);
                return AtMost([.. (otherwise is null ? values : values.Append(otherwise)).SelectMany(Formulas)], expr);
        }

        List<Expr> formulas = [expr];
        for (int i = 0; i < expr.Children.Length; i++)
        {
            List<Expr> cases = Formulas(expr.Children[i]);
            if (cases.Count > 1)
                formulas = AtMost([.. formulas.SelectMany(formula => cases.Select(one => With(formula, i, one)))], expr);
            if (formulas.Count == 1 && cases.Count > 1)
                return formulas;
        }
        return formulas;
    }

    private static List<Expr> AtMost(List<Expr> formulas, Expr whole) => formulas.Count <= MaxFormulas ? formulas : [whole];

    private static Expr With(Expr expr, int index, Expr child)
    {
        Expr[] children = [.. expr.Children];
        children[index] = child;
        return expr.WithChildren(children);
    }
}
