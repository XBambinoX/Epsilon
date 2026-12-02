using Epsilon.Core;

namespace Epsilon.Solving;

/// <summary>
/// An interval of the real line, its ends included or not, possibly unbounded, or a single
/// point; or a family of them that repeats with a period, as (-π / 2 + 2 * π * k, π / 2 + 2 * π * k)
/// for every integer k; and the conditions it holds under.
/// </summary>
public sealed class Interval
{
    internal Interval(Expr? lower, bool includesLower, Expr? upper, bool includesUpper, IReadOnlyList<Condition> conditions)
    {
        Lower = lower;
        Upper = upper;
        LowerStart = lower;
        UpperStart = upper;
        IncludesLower = lower is not null && includesLower;
        IncludesUpper = upper is not null && includesUpper;
        Conditions = conditions;
    }

    // The family from lower + period * index to upper + period * index, with the assumptions it
    // was solved under, which decide its conditions at one index.
    internal Interval(
        Expr lower, bool includesLower, Expr upper, bool includesUpper, Expr period, string index, IReadOnlyList<Condition> conditions, Assumptions assumptions)
    {
        _term = (period * new Variable(index)).Simplify();
        Lower = Shifted(lower, _term);
        Upper = lower.Equals(upper) ? Lower : Shifted(upper, _term);
        LowerStart = lower;
        UpperStart = upper;
        IncludesLower = includesLower;
        IncludesUpper = includesUpper;
        Period = period;
        Index = index;
        Conditions = conditions;
        _assumptions = assumptions;
    }

    private readonly Expr? _term;

    private readonly Assumptions? _assumptions;

    internal static Interval Point(Expr value, IReadOnlyList<Condition> conditions) => new(value, true, value, true, conditions);

    internal static Interval Everything(IReadOnlyList<Condition> conditions) => new(null, false, null, false, conditions);

    /// <summary>The lower end; null where the interval is unbounded below. For a family, with <see cref="Index"/> in it: -π / 2 + 2 * π * k.</summary>
    public Expr? Lower { get; }

    /// <summary>The upper end; null where the interval is unbounded above. For a family, with <see cref="Index"/> in it.</summary>
    public Expr? Upper { get; }

    /// <summary>Whether the lower end belongs to the interval: <c>[1, 2)</c>. False where it is unbounded.</summary>
    public bool IncludesLower { get; }

    /// <summary>Whether the upper end belongs to the interval: <c>(1, 2]</c>. False where it is unbounded.</summary>
    public bool IncludesUpper { get; }

    /// <summary>Whether the interval is a single point, <see cref="Lower"/> and <see cref="Upper"/> the same value: <c>{0}</c> for x^2 &lt;= 0, <c>{2 * π * k}</c> for cos(x) &gt;= 1.</summary>
    public bool IsPoint => Lower is not null && Lower.Equals(Upper);

    /// <summary>
    /// For a family, how far apart its intervals are: 2 * π for (-π / 2 + 2 * π * k, π / 2 + 2 * π * k).
    /// Null for a single interval.
    /// </summary>
    public Expr? Period { get; }

    /// <summary>
    /// For a family, the variable in <see cref="Lower"/> and <see cref="Upper"/> that takes every
    /// integer value (and in <see cref="Conditions"/>, where only some do: <c>k &gt;= 1</c>). Null
    /// for a single interval.
    /// </summary>
    public string? Index { get; }

    /// <summary>
    /// The conditions on the other variables the interval is a solution under, empty if it always
    /// is: <c>a &gt; 0</c> for (b / a, inf) of a x &gt; b. For a family, also those on
    /// <see cref="Index"/>: <c>k &gt;= 1</c>.
    /// </summary>
    public IReadOnlyList<Condition> Conditions { get; }

    // The ends at index 0.
    internal Expr? LowerStart { get; }

    internal Expr? UpperStart { get; }

    /// <summary>
    /// The interval of a family at one value of <see cref="Index"/>, with the conditions that remain
    /// on the other variables; null where the conditions on the index leave it out. A single
    /// interval is itself at every index.
    /// </summary>
    /// <param name="index">The value of <see cref="Index"/>.</param>
    public Interval? At(int index) => Index is null ? this : Solver.At(this, index, _assumptions!);

    /// <summary>The interval and its conditions after <c>if</c>: <c>[1, inf)</c>, <c>(-inf, 2)</c>, <c>{0}</c>, <c>(b, inf) if a &gt; 0</c>.</summary>
    public string Print() => Text(value => value.Print()) + SolutionSet.ConditionsText(Conditions);

    /// <summary>The interval and its conditions in LaTeX: <c>\left[1, \infty\right)</c>.</summary>
    public string ToLatex() => Latex(value => value.ToLatex()) + SolutionSet.ConditionsLatex(Conditions);

    /// <inheritdoc/>
    public override string ToString() => Print();

    internal string Text(Func<Expr, string> print) =>
        IsPoint ? "{" + End(LowerStart!, print) + "}"
        : (IncludesLower ? "[" : "(") + (LowerStart is null ? "-inf" : End(LowerStart, print)) + ", "
            + (UpperStart is null ? "inf" : End(UpperStart, print)) + (IncludesUpper ? "]" : ")");

    internal string Latex(Func<Expr, string> print) =>
        IsPoint ? "\\left\\{" + End(LowerStart!, print) + "\\right\\}"
        : (IncludesLower ? "\\left[" : "\\left(") + (LowerStart is null ? "-\\infty" : End(LowerStart, print)) + ", "
            + (UpperStart is null ? "\\infty" : End(UpperStart, print)) + (IncludesUpper ? "\\right]" : "\\right)");

    // An end of a family with its start first, as it is usually written: -π / 2 + 2 * π * k.
    private string End(Expr start, Func<Expr, string> print) =>
        _term is null ? print(start) : start is Constant { Value.IsZero: true } ? print(_term) : print(start) + " + " + print(_term);

    private static Expr Shifted(Expr start, Expr term) => start is Constant { Value.IsZero: true } ? term : new Add(start, term);

    internal Interval Renamed(string index)
    {
        var k = new Variable(index);
        return new(LowerStart!, IncludesLower, UpperStart!, IncludesUpper, Period!, index,
            [.. Conditions.Select(condition => new Condition(condition.Left.Substitute(Index!, k), condition.Comparison, condition.Right.Substitute(Index!, k)))],
            _assumptions!);
    }

    internal Interval With(IReadOnlyList<Condition> conditions) =>
        Index is null
            ? new(Lower, IncludesLower, Upper, IncludesUpper, conditions)
            : new(LowerStart!, IncludesLower, UpperStart!, IncludesUpper, Period!, Index, conditions, _assumptions!);
}
