using Epsilon.Core;

namespace Epsilon.Solving;

/// <summary>
/// The solutions of an inequality in one unknown: intervals of the real line and single points,
/// each with the conditions it holds under; and the parts of the inequality that weren't solved, if any.
/// </summary>
public sealed class IntervalSet
{
    private IntervalSet(string variable, IReadOnlyList<Interval> intervals, IReadOnlyList<Condition> unsolved)
    {
        Variable = variable;
        Intervals = intervals;
        Unsolved = unsolved;
    }

    /// <summary>The unknown.</summary>
    public string Variable { get; }

    /// <summary>
    /// The intervals and points, apart from one another, in ascending order where their ends are
    /// numbers, otherwise in the order they were found.
    /// </summary>
    public IReadOnlyList<Interval> Intervals { get; }

    /// <summary>
    /// The inequalities, in the unknown, whose solutions aren't listed and weren't found: empty if
    /// every solution is listed.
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
    /// The set as text: <c>(-inf, -1) U (1, inf)</c>, <c>{0} U [1, inf)</c>, <c>{-1, 0, 1}</c> for
    /// points next to one another, <c>{}</c> for no solution and <c>...</c> for solutions that
    /// weren't found. Conditions the intervals next to one another share are written once after
    /// them, and those with other conditions follow after a semicolon:
    /// <c>(b / a, inf) if a &gt; 0; (-inf, b / a) if a &lt; 0</c>.
    /// </summary>
    public string Print() =>
        Text(interval => interval.Text(value => value.Print()), "{", "}", " U ", "{}", "...", SolutionSet.ConditionsText);

    /// <summary>The set in LaTeX: <c>\left(-\infty, -1\right) \cup \left(1, \infty\right)</c>, <c>\emptyset</c> for no solution.</summary>
    public string ToLatex() =>
        Text(interval => interval.Latex(value => value.ToLatex()), "\\left\\{", "\\right\\}", " \\cup ", "\\emptyset", "\\ldots", SolutionSet.ConditionsLatex);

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

    internal static IntervalSet Of(string variable, IReadOnlyList<Interval> intervals, IReadOnlyList<Condition> unsolved) =>
        new(variable, intervals, unsolved);
}
