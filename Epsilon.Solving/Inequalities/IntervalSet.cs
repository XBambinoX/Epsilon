using Epsilon.Core;

namespace Epsilon.Solving;

/// <summary>
/// The solutions of an inequality in one unknown: intervals of the real line and single points,
/// and families of them that repeat with a period, each with the conditions it holds under; and
/// the parts of the inequality that weren't solved, if any.
/// </summary>
public sealed class IntervalSet
{
    private IntervalSet(string variable, IReadOnlyList<Interval> intervals, IReadOnlyList<Condition> unsolved, Assumptions assumptions)
    {
        Variable = variable;
        Intervals = intervals;
        Unsolved = unsolved;
        _assumptions = assumptions;
    }

    // What was known about the variables, which orders the ends in Within.
    private readonly Assumptions _assumptions;

    /// <summary>The unknown.</summary>
    public string Variable { get; }

    /// <summary>
    /// The intervals and points, apart from one another and in ascending order where their ends
    /// can be ordered, otherwise in the order they were found; the families after the single
    /// ones, ordered by their ends at index 0.
    /// </summary>
    public IReadOnlyList<Interval> Intervals { get; }

    /// <summary>
    /// The inequalities, in the unknown, whose solutions aren't listed and weren't found: empty if
    /// every solution is listed. Solutions of the set that aren't listed are among theirs: after
    /// <see cref="Intersect"/>, those of each set's own, and the bounds of the parts whose ends
    /// couldn't be ordered, not even in cases, as those of a family and of an interval with a
    /// parameter: cos(x) &gt; 0 and x &gt; a.
    /// </summary>
    public IReadOnlyList<Condition> Unsolved { get; }

    /// <summary>Whether every solution is listed, that is, nothing is <see cref="Unsolved"/>.</summary>
    public bool IsComplete => Unsolved.Count == 0;

    /// <summary>Whether the inequality is known to have no solution.</summary>
    public bool IsEmpty => IsComplete && Intervals.Count == 0;

    /// <summary>
    /// Whether every real value is a solution: the one interval (-inf, inf), its
    /// <see cref="Interval.Conditions"/> those on the other variables, as <c>a &gt; 1</c> for 1 &lt; a.
    /// </summary>
    public bool IsEveryValue => IsComplete && Intervals is [{ Lower: null, Upper: null }];

    /// <summary>
    /// The values in both sets, under the conditions of both: <c>(1, 2)</c> for the solutions of
    /// x^2 &lt; 4 and of x &gt; 1, <c>{}</c> where conditions can't hold together, as a &gt; 1 and
    /// a &lt; 0. Where two ends can't be ordered, as -a and 1 for a parameter a, the values are
    /// split into the cases that order them, <c>(-a, 1) if a &gt; -1</c> for x &gt; -a and
    /// x &lt; 1; where those aren't found, as for a family, the part between them isn't listed and
    /// its bounds are <see cref="Unsolved"/>.
    /// </summary>
    /// <param name="other">Solutions for the same unknown.</param>
    /// <param name="assumptions">What is known about the parameters, to order the ends and decide the conditions.</param>
    /// <exception cref="ArgumentException"><paramref name="other"/> is for another unknown.</exception>
    public IntervalSet Intersect(IntervalSet other, Assumptions? assumptions = null) => SolverFor(other, assumptions).Intersect(this, other);

    /// <summary>
    /// The values in either set: intervals that overlap or touch as one, <c>(-inf, 1]</c> for the
    /// solutions of x &lt; 0 and of x^2 &lt;= 1, and those with different conditions apart. Where
    /// two ends can't be ordered both intervals are listed as they are.
    /// </summary>
    /// <param name="other">Solutions for the same unknown.</param>
    /// <param name="assumptions">What is known about the parameters, to order the ends.</param>
    /// <exception cref="ArgumentException"><paramref name="other"/> is for another unknown.</exception>
    public IntervalSet Union(IntervalSet other, Assumptions? assumptions = null) => SolverFor(other, assumptions).Union(this, other);

    /// <summary>
    /// The solutions in [<paramref name="from"/>, <paramref name="to"/>], with the intervals of each
    /// family there listed one by one: cos(x) &gt; 0 in [0, 10] is
    /// <c>[0, π / 2) U (3 * π / 2, 5 * π / 2)</c>, and with more than 10000 of them, the family
    /// with bounds on its index. An end too close to one of the range to tell from it counts as at
    /// it, so 2 * π is in [0, 2 * Math.PI]. The assumptions the set was found under order the ends;
    /// where they can't be, the values are split into the cases that order them, as with <see cref="Intersect"/>.
    /// </summary>
    /// <param name="from">The lower end, a real number: 0, 1.5, -2 * Expr.PI.</param>
    /// <param name="to">The upper end.</param>
    /// <exception cref="ArgumentException">An end isn't a finite real number, or <paramref name="from"/> isn't below <paramref name="to"/>.</exception>
    public IntervalSet Within(Expr from, Expr to)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        if (!(SolutionSet.End(from) < SolutionSet.End(to)))
            throw new ArgumentException($"Expected the lower end below the upper one, got [{from.Print()}, {to.Print()}].");
        return Solver.IntervalsWithin(this, from, to, _assumptions);
    }

    private Solver SolverFor(IntervalSet other, Assumptions? assumptions)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (other.Variable != Variable)
            throw new ArgumentException($"Both sets must be of one unknown, but this one is of {Variable} and the other of {other.Variable}.", nameof(other));
        return new Solver(Variable, assumptions ?? Assumptions.None, complex: false);
    }

    /// <summary>
    /// The set as text: <c>(-inf, -1) U (1, inf)</c>, <c>{0} U [1, inf)</c>, <c>{-1, 0, 1}</c> for
    /// points next to one another, <c>{}</c> for no solution and <c>...</c> for solutions that
    /// weren't found. Conditions the intervals next to one another share are written once after
    /// them, and those with other conditions follow after a semicolon:
    /// <c>(b / a, inf) if a &gt; 0; (-inf, b / a) if a &lt; 0</c>. Families name their index once
    /// at the end: <c>(-π / 2 + 2 * π * k, π / 2 + 2 * π * k), k in Z</c>.
    /// </summary>
    public string Print() =>
        Text(interval => interval.Text(value => value.Print()), "{", "}", " U ", "{}", "...", SolutionSet.ConditionsText)
        + (Index is { } k ? ", " + k + " in Z" : "");

    /// <summary>The set in LaTeX: <c>\left(-\infty, -1\right) \cup \left(1, \infty\right)</c>, <c>\emptyset</c> for no solution.</summary>
    public string ToLatex() =>
        Text(interval => interval.Latex(value => value.ToLatex()), "\\left\\{", "\\right\\}", " \\cup ", "\\emptyset", "\\ldots", SolutionSet.ConditionsLatex)
        + (Index is { } k ? ", " + k + " \\in \\mathbb{Z}" : "");

    // The index of the families, the same for all of them.
    internal string? Index => Intervals.Select(interval => interval.Index).FirstOrDefault(index => index is not null);

    /// <inheritdoc/>
    public override string ToString() => Print();

    private string Text(
        Func<Interval, string> interval, string open, string close, string union, string empty, string more, Func<IReadOnlyList<Condition>, string> conditions)
    {
        if (IsEmpty)
            return empty;

        var groups = new List<string>();
        for (int start = 0; start < Intervals.Count;)
        {
            IReadOnlyList<Condition> shared = Intervals[start].Conditions;
            int end = start;
            while (end < Intervals.Count && Intervals[end].Conditions.SequenceEqual(shared))
                end++;

            // Points next to one another are written in one pair of braces.
            var items = new List<string>();
            for (int i = start; i < end; i++)
            {
                if (!Intervals[i].IsPoint)
                {
                    items.Add(interval(Intervals[i]));
                    continue;
                }

                var points = new List<string>();
                for (; i < end && Intervals[i].IsPoint; i++)
                    points.Add(interval(Intervals[i])[open.Length..^close.Length]);
                i--;
                items.Add(open + string.Join(", ", points) + close);
            }

            groups.Add(string.Join(union, items) + conditions(shared));
            start = end;
        }

        if (!IsComplete)
            return groups.Count == 0 ? more : string.Join("; ", groups) + union + more;
        return string.Join("; ", groups);
    }

    internal static IntervalSet Of(string variable, IReadOnlyList<Interval> intervals, IReadOnlyList<Condition> unsolved, Assumptions assumptions) =>
        new(variable, intervals, unsolved, assumptions);
}
