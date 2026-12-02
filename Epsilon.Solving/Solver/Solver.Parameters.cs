using Epsilon.Core;

namespace Epsilon.Solving;

// Inequalities with parameters, solved case by case, each by a solver that knows the conditions
// of its case: a x > b is (b / a, inf) if a > 0, (-inf, b / a) if a < 0 and every value if a = 0
// and b < 0.
internal sealed partial class Solver
{
    // Cases inside cases deeper than this aren't split, nor more than this many in all.
    private const int MaxDepth = 8;

    private const int MaxCases = 64;

    // The conditions on the parameters of the case this solver is in, tidied, and how deep in cases it is.
    private IReadOnlyList<Condition> _context = outer?._context ?? [];

    private int _depth = outer?._depth ?? 0;

    // How many more cases the inequality may be split into, shared by every solver for it.
    private readonly int[] _cases = outer?._cases ?? [MaxCases];

    // What the case has decided, the conditions of the case as normal forms, and what they allow
    // of each parameter alone.
    private readonly Dictionary<Condition, bool?> _decided = [];

    private List<(Expr Part, Comparison Comparison, double Number)>? _givens;

    private readonly Dictionary<string, List<Interval>?> _allowed = [];

    // A point of a chart with parameters: a root, or a value the function isn't defined at, where
    // its sign changes if the parity is odd.
    private readonly record struct Mark(Expr Value, int Parity, bool Excluded);

    private bool Parametric(Expr difference) => difference.GetVariables().Any(name => name != variable);

    // A rational function of the unknown with parameters compared with 0, by its sign between its
    // roots and poles, as Charted takes it. Where the parameters decide whether a root is there,
    // which of two comes first or the sign of a coefficient, each case is solved apart. Two roots,
    // or two poles, that come together at the edge of a case stay in it as they are: [a, b] if
    // a <= b, which is {a} at a = b. A root at a pole is a case of its own, as one cancels the other.
    private List<Interval>? Cased(Expr difference, Comparison comparison)
    {
        if (!Parametric(difference))
            return null;
        List<Interval>? Again(Solver solver) => solver.Solved(difference, comparison);
        List<Condition> domain = Domain.Conditions(difference, variable, complex: false, parameters: true);
        if (Needs(domain) is { } needs)
            return InCase(needs, Again);

        // Undefined only where a polynomial is 0: at a pole, or a hole that dividing out leaves.
        List<Condition> gaps = domain.FindAll(condition => condition.Left.DependsOn(variable) || condition.Right.DependsOn(variable));
        if (gaps.Any(gap => gap.Comparison != Comparison.NotEqual || Polynomials.Coefficients(gap.Left - gap.Right, variable, MaxDegree) is null))
            return null;

        var (numerator, denominator) = Together(difference);
        var factors = new List<(Expr Factor, int Power, bool Pole)>();
        var scales = new List<(Expr Scale, int Power)>();
        if (!Split(numerator.Simplify(assumptions, SimplifyMode.Strict), 1, false, factors, scales)
            || !Split(denominator.Simplify(assumptions, SimplifyMode.Strict), 1, true, factors, scales))
            return null;

        // A leading coefficient that is 0 in the case leaves a polynomial of a lower degree, and the
        // lowest ones that are, a power of the unknown: x^2 (x^2 - a) for x^4 - a x^2.
        var polynomials = new List<(Expr[] Coefficients, int Power, bool Pole)>();
        foreach (var (factor, power, pole) in factors)
        {
            Expr[] k = Polynomials.Coefficients(factor, variable, MaxDegree)!;
            int degree = k.Length - 1, lowest = 0;
            while (degree > 0 && Decide(new Condition(k[degree], Comparison.Equal, 0)) == true)
                degree--;
            while (lowest < degree && Decide(new Condition(k[lowest], Comparison.Equal, 0)) == true)
                lowest++;
            if (lowest > 0)
                polynomials.Add(([0, 1], power * lowest, pole));
            if (degree == lowest)
                scales.Add((k[degree], power));
            else
                polynomials.Add((k[lowest..(degree + 1)], power, pole));
        }

        // The sign past every root and pole, that of the leading coefficients.
        int right = 1;
        foreach (var (scale, power) in scales.Concat(polynomials.Select(p => (p.Coefficients[^1], p.Power))))
        {
            if (SignIn(scale) is not int sign)
            {
                return Cases(Again,
                    [new Condition(scale, Comparison.Greater, 0)], [new Condition(scale, Comparison.Less, 0)], [new Condition(scale, Comparison.Equal, 0)]);
            }

            right *= sign == 0 ? 0 : power % 2 == 0 ? 1 : sign;
        }

        var marks = new List<Mark>();
        foreach (var (k, power, pole) in polynomials)
        {
            Expr polynomial = Polynomials.Of(k, variable);
            SolutionSet roots = new Solver(variable, assumptions, complex: false, outer: this).Solve(polynomial, 0);
            if (!roots.IsComplete || roots.IsEveryValue || roots.Solutions.Any(root => root.Index is not null))
                return null;
            if (roots.Solutions.SelectMany(root => root.Conditions).FirstOrDefault() is { } condition)
                return Cases(Again, [condition], [Negated(condition)]);
            if (Parities(polynomial, k.Length - 1, roots.Solutions) is not { } parities)
                return null;
            for (int i = 0; i < parities.Length; i++)
            {
                if (Placed(marks, new Mark(roots.Solutions[i].Value, parities[i] * power, pole)) is { } cases)
                    return Cases(Again, cases);
            }
        }

        foreach (Condition gap in gaps)
        {
            SolutionSet holes = new Solver(variable, assumptions, complex: false, outer: this).Solve(gap.Left, gap.Right);
            if (!holes.IsComplete || holes.IsEveryValue || holes.Solutions.Any(hole => hole.Index is not null))
                return null;
            if (holes.Solutions.SelectMany(hole => hole.Conditions).FirstOrDefault() is { } condition)
                return Cases(Again, [condition], [Negated(condition)]);
            foreach (Solution hole in holes.Solutions)
            {
                if (Placed(marks, new Mark(hole.Value, 0, true)) is { } cases)
                    return Cases(Again, cases);
            }
        }

        // Down from the right, the sign changes at each mark of an odd parity.
        var signs = new int[marks.Count + 1];
        signs[^1] = right;
        for (int i = marks.Count - 1; i >= 0; i--)
            signs[i] = marks[i].Parity % 2 == 0 ? signs[i + 1] : -signs[i + 1];

        var holds = new List<bool>();
        for (int i = 0; i <= marks.Count; i++)
        {
            holds.Add(Holds(signs[i], comparison));
            if (i < marks.Count)
                holds.Add(!marks[i].Excluded && Holds(0, comparison));
        }

        return Runs([.. marks.Select(mark => mark.Value)], holds);
    }

    // expr as factors without the unknown and powers of polynomials in it; false where a factor is neither.
    private bool Split(Expr expr, int power, bool pole, List<(Expr Factor, int Power, bool Pole)> factors, List<(Expr Scale, int Power)> scales)
    {
        if (!expr.DependsOn(variable))
        {
            scales.Add((expr, power));
            return true;
        }

        switch (expr)
        {
            case Multiply product:
                return Split(product.Left, power, pole, factors, scales) && Split(product.Right, power, pole, factors, scales);
            case Negate negation:
                scales.Add((-1, 1));
                return Split(negation.Argument, power, pole, factors, scales);
            case Power { Exponent: Constant { Value: { IsInteger: true } n } } raised when n.Sign > 0 && n.Numerator <= MaxDegree:
                return Split(raised.Base, power * (int)n.Numerator, pole, factors, scales);
            default:
                if (Polynomials.Coefficients(expr, variable, MaxDegree) is null)
                    return false;
                factors.Add((expr, power, pole));
                return true;
        }
    }

    // Whether each root of a polynomial is one an odd or an even number of times; null where that
    // isn't known of more than one. As many roots as the degree are each one once. The real roots
    // are as many as the degree, odd or even, as the others come in pairs.
    private int[]? Parities(Expr polynomial, int degree, IReadOnlyList<Solution> roots)
    {
        if (roots.Count == degree || !_context.Any(condition => condition.Comparison == Comparison.Equal && Substitution(condition) is null) && SquareFree(polynomial, degree))
            return [.. roots.Select(_ => 1)];

        var parities = new int?[roots.Count];
        for (int i = 0; i < roots.Count; i++)
        {
            Expr derivative = polynomial;
            for (int times = 1; times <= degree; times++)
            {
                derivative = derivative.Differentiate(variable);
                bool? zero = Decide(new Condition(derivative.Substitute(variable, roots[i].Value).Simplify(assumptions), Comparison.Equal, 0));
                if (zero == false)
                    parities[i] = times % 2;
                if (zero != true)
                    break;
            }
        }

        int unknown = parities.Count(parity => parity is null);
        if (unknown > 1)
            return null;
        if (unknown == 1)
            parities[Array.IndexOf(parities, null)] = (degree - parities.Sum(parity => parity ?? 0)) % 2 == 0 ? 0 : 1;
        return [.. parities.Select(parity => parity!.Value)];
    }

    // Whether a polynomial has no root more than once for most values of its parameters, as it has
    // none for some: then two of its roots are one only where they come together at the edge of a
    // case. A case on an equation that isn't solved for a parameter can be all such values.
    private bool SquareFree(Expr polynomial, int degree)
    {
        Expr at = polynomial;
        foreach (var (name, i) in polynomial.GetVariables().Where(name => name != variable).Order(StringComparer.Ordinal).Select((name, i) => (name, i)))
            at = at.Substitute(name, new Rational(2 * i + 3, 4 * i + 7));
        return Polynomials.Coefficients(at.Simplify(), variable, MaxDegree) is { } k && k.Length == degree + 1
            && Polynomials.Rationals(k) is { } p && !p[^1].IsZero && Polynomials.SquareFree(p).Length == p.Length;
    }

    // Puts the mark in its place among those in ascending order: as one with a mark at the same
    // value, below one it is below or may come together with at the edge of the case where both
    // are roots or neither is. Otherwise the cases that place it.
    private IReadOnlyList<Condition>[]? Placed(List<Mark> sorted, Mark mark)
    {
        for (int at = sorted.Count; ; at--)
        {
            if (at == 0)
            {
                sorted.Insert(0, mark);
                return null;
            }

            Mark there = sorted[at - 1];
            bool alike = mark.Excluded == there.Excluded;
            Comparison? order = Compared(mark.Value, there.Value);
            switch (order)
            {
                case Comparison.Equal:
                    sorted[at - 1] = new Mark(there.Value, there.Parity + mark.Parity, there.Excluded || mark.Excluded);
                    return null;
                case Comparison.Greater:
                case Comparison.GreaterOrEqual when alike:
                    sorted.Insert(at, mark);
                    return null;
                case Comparison.Less:
                case Comparison.LessOrEqual when alike:
                    continue;
            }

            IReadOnlyList<Condition> Is(Comparison comparison) => [new Condition(there.Value, comparison, mark.Value)];
            return order switch
            {
                null when alike => [Is(Comparison.LessOrEqual), Is(Comparison.Greater)],
                null => [Is(Comparison.Less), Is(Comparison.Equal), Is(Comparison.Greater)],
                Comparison.GreaterOrEqual => [Is(Comparison.Less), Is(Comparison.Equal)],
                _ => [Is(Comparison.Greater), Is(Comparison.Equal)],
            };
        }
    }

    // f(u) compared with c, which is without the unknown, for f an exponential, a logarithm, a
    // square root or an absolute value: u compared with what f takes to c, in the cases the sign of
    // c makes. sqrt(x) < a is [0, a^2) if a >= 0, and has no solution if a < 0.
    private List<Interval>? Unwrapped(Expr difference, Comparison comparison)
    {
        if (!Parametric(difference))
            return null;
        if (Needs(Domain.Conditions(difference, variable, complex: false, parameters: true)) is { } needs)
            return InCase(needs, solver => solver.Solved(difference, comparison));
        if (Head(difference, comparison, out Expr? scale) is not var (head, compared, c))
        {
            return scale is null ? null : Cases(solver => solver.Solved(difference, comparison),
                [new Condition(scale, Comparison.Greater, 0)], [new Condition(scale, Comparison.Less, 0)], [new Condition(scale, Comparison.Equal, 0)]);
        }

        Expr u = head.Children[0];
        Condition Is(Comparison sign) => new(c, sign, 0);
        (Comparison, Expr)[] To(Comparison sign, Expr value) => [(sign, value)];
        (Condition? When, (Comparison, Expr)[][] Pieces)[] cases = (head, compared) switch
        {
            (Exp, Comparison.Less or Comparison.LessOrEqual) => [(Is(Comparison.Greater), [To(compared, new Ln(c))]), (Is(Comparison.LessOrEqual), [])],
            (Exp, _) => [(Is(Comparison.Greater), [To(compared, new Ln(c))]), (Is(Comparison.LessOrEqual), [[]])],
            (Ln, Comparison.Greater or Comparison.GreaterOrEqual) => [(null, [To(compared, new Exp(c))])],
            (Ln, _) => [(null, [[(Comparison.Greater, 0), (compared, new Exp(c))]])],
            (Sqrt, Comparison.Less or Comparison.LessOrEqual) =>
                [(Is(Comparison.GreaterOrEqual), [[(Comparison.GreaterOrEqual, 0), (compared, c * c)]]), (Is(Comparison.Less), [])],
            (Sqrt, Comparison.Greater or Comparison.GreaterOrEqual) =>
                [(Is(Comparison.GreaterOrEqual), [To(compared, c * c)]), (Is(Comparison.Less), [To(Comparison.GreaterOrEqual, 0)])],
            (Sqrt, _) => [(Is(Comparison.GreaterOrEqual), [[(Comparison.GreaterOrEqual, 0), (compared, c * c)]]), (Is(Comparison.Less), [To(Comparison.GreaterOrEqual, 0)])],
            (_, Comparison.Less or Comparison.LessOrEqual) => [(Is(Comparison.GreaterOrEqual), [[(Flipped(compared), -c), (compared, c)]]), (Is(Comparison.Less), [])],
            (_, Comparison.Greater) => [(Is(Comparison.GreaterOrEqual), [To(Comparison.Less, -c), To(Comparison.Greater, c)]), (Is(Comparison.Less), [[]])],
            (_, Comparison.GreaterOrEqual) =>
                [(Is(Comparison.Greater), [To(Comparison.LessOrEqual, -c), To(Comparison.GreaterOrEqual, c)]), (Is(Comparison.LessOrEqual), [[]])],
            _ => [(Is(Comparison.GreaterOrEqual), [[(Comparison.NotEqual, -c), (Comparison.NotEqual, c)]]), (Is(Comparison.Less), [[]])],
        };

        var intervals = new List<Interval>();
        foreach (var (when, pieces) in cases)
        {
            List<Interval>? Solve(Solver solver) => solver.Pieces(u, pieces, difference);
            if ((when is null ? Solve(this) : InCase([when], Solve)) is not { } found)
                return null;
            intervals.AddRange(found);
        }

        return intervals;
    }

    // The difference as f(u) compared with c, with what is added to f(u), or multiplies it by a
    // number of a known sign, moved to c; null where f isn't one Unwrapped undoes, with the factor
    // of f whose sign isn't known, as a of a exp(x), where there is one.
    private (Expr Head, Comparison Comparison, Expr Value)? Head(Expr difference, Comparison comparison, out Expr? scale)
    {
        Expr lhs = difference, rhs = 0;
        bool Free(Expr e) => !e.DependsOn(variable);
        static bool Undone(Expr e) => e is Exp or Ln or Sqrt or Abs;
        scale = null;
        for (; ; )
        {
            switch (lhs)
            {
                case Add sum when Free(sum.Right):
                    (lhs, rhs) = (sum.Left, rhs - sum.Right);
                    continue;
                case Add sum when Free(sum.Left):
                    (lhs, rhs) = (sum.Right, rhs - sum.Left);
                    continue;
                case Subtract minus when Free(minus.Right):
                    (lhs, rhs) = (minus.Left, rhs + minus.Right);
                    continue;
                case Subtract minus when Free(minus.Left):
                    (lhs, rhs, comparison) = (minus.Right, minus.Left - rhs, Flipped(comparison));
                    continue;
                case Negate negation:
                    (lhs, rhs, comparison) = (negation.Argument, -rhs, Flipped(comparison));
                    continue;
                case Multiply product when Free(product.Left) && SignIn(product.Left) is int sign and not 0:
                    (lhs, rhs, comparison) = (product.Right, rhs / product.Left, sign < 0 ? Flipped(comparison) : comparison);
                    continue;
                case Multiply product when Free(product.Right) && SignIn(product.Right) is int sign and not 0:
                    (lhs, rhs, comparison) = (product.Left, rhs / product.Right, sign < 0 ? Flipped(comparison) : comparison);
                    continue;
                case Divide quotient when Free(quotient.Denominator) && SignIn(quotient.Denominator) is int sign and not 0:
                    (lhs, rhs, comparison) = (quotient.Numerator, rhs * quotient.Denominator, sign < 0 ? Flipped(comparison) : comparison);
                    continue;
            }

            scale = lhs switch
            {
                Multiply product when Free(product.Left) && Undone(product.Right) => product.Left,
                Multiply product when Free(product.Right) && Undone(product.Left) => product.Right,
                Divide quotient when Free(quotient.Denominator) && Undone(quotient.Numerator) => quotient.Denominator,
                _ => null,
            };
            return Undone(lhs) && lhs.Children[0].DependsOn(variable) ? (lhs, comparison, rhs.Simplify(assumptions)) : null;
        }
    }

    // The values where u meets every comparison of a piece, in any piece; where a piece has none,
    // every value where the whole difference is defined.
    private List<Interval>? Pieces(Expr u, (Comparison, Expr)[][] pieces, Expr whole)
    {
        var intervals = new List<Interval>();
        foreach ((Comparison, Expr)[] piece in pieces)
        {
            List<Interval>? meets = piece.Length == 0 ? Defined(whole) : null;
            foreach (var (comparison, value) in piece)
            {
                if (Solved(u - value, comparison) is not { } part)
                    return null;
                meets = meets is null ? part : Intersected(meets, part);
                if (meets is null)
                    return null;
            }

            intervals.AddRange(meets!);
        }

        return Grouped(intervals);
    }

    // Every value where expr is defined, by the conditions of its domain on the unknown.
    private List<Interval>? Defined(Expr expr)
    {
        List<Interval>? defined = [Interval.Everything([])];
        foreach (Condition condition in Domain.Conditions(expr, variable, complex: false).Where(c => c.Left.DependsOn(variable) || c.Right.DependsOn(variable)))
        {
            if (Solved(condition.Left - condition.Right, condition.Comparison) is not { } part || Intersected(defined!, part) is not { } both)
                return null;
            defined = both;
        }

        return defined;
    }

    // difference compared with 0 in this case, what the case sets a parameter to put in: -b > 0
    // for a x - b > 0 if a = 0.
    private List<Interval>? Solved(Expr difference, Comparison comparison)
    {
        difference = Assigned(difference, SimplifyMode.Strict)!;
        return Intervals(difference, 0, difference, comparison);
    }

    [return: System.Diagnostics.CodeAnalysis.NotNullIfNotNull(nameof(e))]
    private Expr? Assigned(Expr? e, SimplifyMode mode = SimplifyMode.Generic)
    {
        if (e is null)
            return null;
        foreach (Condition condition in _context)
        {
            if (Substitution(condition) is var (name, value))
                e = e.Substitute(name, value);
        }

        return e.Simplify(assumptions, mode);
    }

    // What an equation sets a parameter to, the first it is linear in with a number for a slope:
    // b = -nthroot(a, 4) for nthroot(a, 4) = -b.
    private (string Name, Expr Value)? Substitution(Condition condition)
    {
        if (condition.Comparison != Comparison.Equal)
            return null;
        Expr difference = condition.Left - condition.Right;
        foreach (string name in difference.GetVariables().Where(name => name != variable).Order(StringComparer.Ordinal))
        {
            if (Polynomials.Coefficients(difference, name, 1) is [var constant, Constant { Value.IsZero: false } slope])
                return (name, (-constant / slope).Simplify(assumptions));
        }

        return null;
    }

    // The conditions of a domain on the parameters alone, where one of them isn't decided; null where all are.
    private List<Condition>? Needs(List<Condition> domain)
    {
        List<Condition> needs = domain.FindAll(condition => !condition.Left.DependsOn(variable) && !condition.Right.DependsOn(variable));
        return needs.Any(need => Decide(need) != true) ? needs : null;
    }

    // The solutions in each case, as InCase gives them.
    private List<Interval>? Cases(Func<Solver, List<Interval>?> solve, params IReadOnlyList<Condition>[] cases)
    {
        var intervals = new List<Interval>();
        foreach (IReadOnlyList<Condition> conditions in cases)
        {
            if (InCase(conditions, solve) is not { } found)
                return null;
            intervals.AddRange(found);
        }

        return intervals;
    }

    // The solutions in the case where the conditions hold as well, by a solver that knows them,
    // with those of them that this one doesn't; none where they can't hold, null where they aren't
    // all found or there are too many cases. A sign the conditions set for a parameter is assumed.
    private List<Interval>? InCase(IReadOnlyList<Condition> conditions, Func<Solver, List<Interval>?> solve)
    {
        if (_depth >= MaxDepth || _cases[0] <= 0)
            return null;
        _cases[0]--;

        var added = new List<Condition>();
        foreach (Condition condition in conditions)
        {
            switch (Decide(condition))
            {
                case false:
                    return [];
                case null:
                    added.Add(Relation(condition));
                    break;
            }
        }

        List<Condition> context = Merged(Derived(Merged([.. _context, .. added])));
        if (Contradictory(context))
            return [];

        Assumptions known = assumptions;
        foreach (Condition condition in context)
        {
            if (Assumed(condition) is not var (name, signing))
                continue;
            try
            {
                known = known.Assume(name, signing: signing);
            }
            catch (ArgumentException)
            {
                return [];
            }
        }

        var solver = new Solver(variable, known, complex: false, outer: this) { _context = context, _depth = _depth + 1 };
        if (solve(solver) is not { } found)
            return null;

        var intervals = new List<Interval>();
        foreach (Interval interval in found)
        {
            List<Condition> joint = Merged([.. added, .. interval.Conditions]);
            if (!Contradictory(joint))
                intervals.Add(interval.With(joint));
        }

        return intervals;
    }

    // The conditions and what follows from two of them: a < 1 from a < b and b <= 1, and from
    // a = b, the others with b in place of a.
    private List<Condition> Derived(List<Condition> conditions)
    {
        var derived = new List<Condition>(conditions);
        foreach (Condition condition in conditions)
        {
            if (Substitution(condition) is var (name, value))
            {
                derived.AddRange(conditions
                    .Where(other => other != condition && (other.Left.DependsOn(name) || other.Right.DependsOn(name)))
                    .Select(other => Tidied(new Condition(other.Left.Substitute(name, value), other.Comparison, other.Right.Substitute(name, value)))));
                continue;
            }

            if (condition is not { Left: Variable, Right: Variable } || condition.Comparison is Comparison.Equal or Comparison.NotEqual)
                continue;
            bool below = condition.Comparison is Comparison.Less or Comparison.LessOrEqual, strict = condition.Comparison is Comparison.Less or Comparison.Greater;
            Expr low = below ? condition.Left : condition.Right, high = below ? condition.Right : condition.Left;
            foreach (Condition bound in conditions.Where(bound => bound.Right.GetVariables().Count == 0))
            {
                bool tight = strict || bound.Comparison is Comparison.Less or Comparison.Greater;
                if (bound.Left.Equals(high) && bound.Comparison is Comparison.Less or Comparison.LessOrEqual)
                    derived.Add(new Condition(low, tight ? Comparison.Less : Comparison.LessOrEqual, bound.Right));
                else if (bound.Left.Equals(low) && bound.Comparison is Comparison.Greater or Comparison.GreaterOrEqual)
                    derived.Add(new Condition(high, tight ? Comparison.Greater : Comparison.GreaterOrEqual, bound.Right));
            }
        }

        return derived;
    }

    // The sign a condition sets for a variable, as a > 0 does, or a >= 1.
    private (string Name, Signing Signing)? Assumed(Condition condition)
    {
        if (condition is not { Left: Variable { Name: var name } } || condition.Right.GetVariables().Count > 0 || SignOf(condition.Right) is not int sign)
            return null;
        Signing signing = (condition.Comparison, sign) switch
        {
            (Comparison.Greater, >= 0) or (Comparison.GreaterOrEqual, > 0) or (Comparison.Equal, > 0) => Signing.Positive,
            (Comparison.GreaterOrEqual, 0) => Signing.NonNegative,
            (Comparison.Less, <= 0) or (Comparison.LessOrEqual, < 0) or (Comparison.Equal, < 0) => Signing.Negative,
            (Comparison.LessOrEqual, 0) => Signing.NonPositive,
            (Comparison.NotEqual, 0) => Signing.NonZero,
            (Comparison.Equal, 0) => Signing.Zero,
            _ => Signing.Unknown,
        };
        return signing == Signing.Unknown ? null : (name, signing);
    }

    // A condition tidied, as it is written for a case: a <= b for a - b <= 0, b <= -sqrt(a) for
    // b + sqrt(a) <= 0.
    private Condition Relation(Condition condition)
    {
        Condition tidied = Unscaled(Tidied(condition));
        if (tidied.Right is not Constant { Value.IsZero: true })
            return tidied;
        (Expr, Expr)? sides = tidied.Left switch
        {
            Subtract difference => (difference.Left, difference.Right),
            Add { Right: Negate negation } sum => (sum.Left, negation.Argument),
            Add { Left: Negate negation } sum => (sum.Right, negation.Argument),
            Add { Left: Variable, Right: not Variable } sum => (sum.Left, (-sum.Right).Simplify(assumptions)),
            Add { Left: not Variable, Right: Variable } sum => (sum.Right, (-sum.Left).Simplify(assumptions)),
            _ => null,
        };
        return sides is var (left, right) && left.GetVariables().Count > 0 && right.GetVariables().Count > 0
            ? new Condition(left, tidied.Comparison, right)
            : tidied;
    }

    // A tidied condition without the factors of its left side whose sign is assumed, as Tidied
    // takes off those that are numbers: b >= 0 for b / a >= 0 where a > 0.
    private Condition Unscaled(Condition tidied)
    {
        int? Signed(Expr e) => e.GetVariables().Count > 0 && SignOf(e) is int known and not 0 ? known : null;
        while (tidied.Right is Constant { Value.IsZero: true })
        {
            (Expr Inner, int Sign)? part = tidied.Left switch
            {
                Multiply product when product.Right.GetVariables().Count > 0 && Signed(product.Left) is int left => (product.Right, left),
                Multiply product when product.Left.GetVariables().Count > 0 && Signed(product.Right) is int right => (product.Left, right),
                Divide quotient when quotient.Numerator.GetVariables().Count > 0 && Signed(quotient.Denominator) is int below => (quotient.Numerator, below),
                _ => null,
            };
            if (part is not var (inner, sign))
                break;
            tidied = Tidied(new Condition(inner, sign < 0 ? Flipped(tidied.Comparison) : tidied.Comparison, 0));
        }

        return tidied;
    }

    private static Condition Negated(Condition condition) => new(condition.Left, condition.Comparison switch
    {
        Comparison.Less => Comparison.GreaterOrEqual,
        Comparison.LessOrEqual => Comparison.Greater,
        Comparison.Greater => Comparison.LessOrEqual,
        Comparison.GreaterOrEqual => Comparison.Less,
        Comparison.Equal => Comparison.NotEqual,
        _ => Comparison.Equal,
    }, condition.Right);

    // The sign of e, as the case decides it; null where it doesn't.
    private int? SignIn(Expr e) =>
        SignOf(e) ?? (Decide(new Condition(e, Comparison.Greater, 0)) == true ? 1
            : Decide(new Condition(e, Comparison.Less, 0)) == true ? -1
            : Decide(new Condition(e, Comparison.Equal, 0)) == true ? 0 : null);

    // How a compares with b: Less, Equal or Greater, or only LessOrEqual or GreaterOrEqual where
    // that is all that is known, as -sqrt(a) <= sqrt(a); null where nothing is.
    private Comparison? Compared(Expr a, Expr b)
    {
        if (Order(a, b) is int order)
            return order < 0 ? Comparison.Less : order > 0 ? Comparison.Greater : Comparison.Equal;
        Expr difference = (a - b).Simplify(assumptions);
        if (difference.GetVariables().Count == 0)
            return null;

        bool? above = Decide(new Condition(difference, Comparison.Greater, 0)), below = Decide(new Condition(difference, Comparison.Less, 0));
        return (above, below) switch
        {
            (true, _) => Comparison.Greater,
            (_, true) => Comparison.Less,
            (false, false) => Comparison.Equal,
            (false, _) => Comparison.LessOrEqual,
            (_, false) => Comparison.GreaterOrEqual,
            _ => Decide(new Condition(difference, Comparison.Equal, 0)) == true ? Comparison.Equal : null,
        };
    }

    // What the conditions of the case decide of a condition: by one on the same expression, as
    // a > 1 decides a > 0, or, on one parameter alone, by the values all of them allow it.
    private bool? ByContext(Condition condition)
    {
        if (_decided.TryGetValue(condition, out bool? known))
            return known;

        bool? holds = null;
        _givens ??= [.. _context.Select(Normal).OfType<(Expr, Comparison, double)>()];
        if (Normal(condition) is { } normal)
        {
            foreach (var given in _givens)
            {
                if ((holds = Implies(given, normal)) is not null)
                    break;
            }
        }

        if (holds is null && condition.Left.GetVariables().Union(condition.Right.GetVariables()).ToList() is [var name]
            && name != variable && name != _index && Allowed(name) is { } allowed && Holding(name, condition) is { } holding)
        {
            var alone = new Solver(name, assumptions, complex: false);
            if (alone.Intersected(allowed, holding) is { Count: 0 })
                holds = false;
            else if (alone.Complement(holding) is { } fails && alone.Intersected(allowed, fails) is { Count: 0 })
                holds = true;
        }

        _decided[condition] = holds;
        return holds;
    }

    // A condition as an expression compared with a number: a - b <= 0 for a <= b, a >= -1 for
    // a + 1 >= 0; null where the number has no value.
    private (Expr Part, Comparison Comparison, double Number)? Normal(Condition condition)
    {
        Condition tidied = Unscaled(Tidied(condition));
        Expr part = tidied.Left, number = tidied.Right;
        if (number.GetVariables().Count > 0)
            (part, number) = ((part - number).Simplify(assumptions), 0);
        double value = number.Evaluate();
        return double.IsFinite(value) ? (part, tidied.Comparison, value) : null;
    }

    // Whether every value of an expression that meets given meets condition, on the same one or
    // minus it: true where all do, false where none does, null otherwise. The two numbers split the
    // line into stretches, where both keep whether they hold: a value of each and the numbers show it.
    private bool? Implies((Expr Part, Comparison Comparison, double Number) given, (Expr Part, Comparison Comparison, double Number) condition)
    {
        if (!given.Part.Equals(condition.Part))
        {
            if ((given.Part + condition.Part).Simplify(assumptions) is Constant { Value.IsZero: true })
                condition = (given.Part, Flipped(condition.Comparison), -condition.Number);
            else if ((given.Part - condition.Part).Simplify(assumptions) is not Constant { Value.IsZero: true })
                return null;
        }

        double p = given.Number, q = condition.Number, low = Math.Min(p, q), high = Math.Max(p, q);
        bool any = false, all = true;
        foreach (double value in (double[])[low - 1, low, (low + high) / 2, high, high + 1])
        {
            if (!Holds(value.CompareTo(p), given.Comparison))
                continue;
            bool holds = Holds(value.CompareTo(q), condition.Comparison);
            any |= holds;
            all &= holds;
        }

        return all ? true : any ? null : false;
    }

    // The values the conditions of the case on one parameter alone allow it, as far as they are
    // found; null where there are none.
    private List<Interval>? Allowed(string name)
    {
        if (_allowed.TryGetValue(name, out List<Interval>? known))
            return known;

        var alone = new Solver(name, assumptions, complex: false);
        List<Interval>? allowed = null;
        foreach (Condition given in _context.Where(given => given.Left.GetVariables().Union(given.Right.GetVariables()).SequenceEqual([name])))
        {
            if (Holding(name, given) is { } holding && (allowed is null ? holding : alone.Intersected(allowed, holding)) is { } both)
                allowed = both;
        }

        _allowed[name] = allowed;
        return allowed;
    }

    // The values of a variable that meet a condition on it alone, as single intervals; null where
    // they aren't all found as those. Those of an equation are what its inequation leaves.
    private List<Interval>? Holding(string name, Condition condition)
    {
        var alone = new Solver(name, assumptions, complex: false);
        bool equation = condition.Comparison == Comparison.Equal;
        IntervalSet set = alone.Solve(condition.Left, equation ? Comparison.NotEqual : condition.Comparison, condition.Right);
        if (!set.IsComplete || set.Intervals.Any(interval => interval.Index is not null || interval.Conditions.Count > 0))
            return null;
        return equation ? alone.Complement([.. set.Intervals]) : [.. set.Intervals];
    }

    // The values not in the intervals, which have no conditions; null where their ends can't be ordered.
    private List<Interval>? Complement(List<Interval> intervals)
    {
        if (Joined(intervals) is not { } sorted)
            return null;
        if (sorted.Count == 0)
            return [Interval.Everything([])];

        var gaps = new List<Interval>();
        if (sorted[0].Lower is { } first)
            gaps.Add(new Interval(null, false, first, !sorted[0].IncludesLower, []));
        for (int i = 0; i < sorted.Count; i++)
        {
            Interval interval = sorted[i];
            if (interval.Upper is not { } end)
                return gaps;
            if (i + 1 == sorted.Count)
            {
                gaps.Add(new Interval(end, !interval.IncludesUpper, null, false, []));
                break;
            }

            Interval next = sorted[i + 1];
            if (Order(next.Lower!, end) is not int gap)
                return null;
            if (gap > 0)
                gaps.Add(new Interval(end, !interval.IncludesUpper, next.Lower, !next.IncludesLower, []));
            else if (!interval.IncludesUpper && !next.IncludesLower)
                gaps.Add(Interval.Point(end, []));
        }

        return gaps;
    }
}
