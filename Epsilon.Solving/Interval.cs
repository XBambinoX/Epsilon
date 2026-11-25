using Epsilon.Core;

namespace Epsilon.Solving;

/// <summary>
/// An interval of the real line, its ends included or not, possibly unbounded, or a single
/// point; and the conditions on the other variables it holds under.
/// </summary>
public sealed class Interval
{
    internal Interval(Expr? lower, bool includesLower, Expr? upper, bool includesUpper, IReadOnlyList<Condition> conditions)
    {
        Lower = lower;
        Upper = upper;
        IncludesLower = lower is not null && includesLower;
        IncludesUpper = upper is not null && includesUpper;
        Conditions = conditions;
    }

    internal static Interval Point(Expr value, IReadOnlyList<Condition> conditions) => new(value, true, value, true, conditions);

    internal static Interval Everything(IReadOnlyList<Condition> conditions) => new(null, false, null, false, conditions);

    /// <summary>The lower end; null where the interval is unbounded below.</summary>
    public Expr? Lower { get; }

    /// <summary>The upper end; null where the interval is unbounded above.</summary>
    public Expr? Upper { get; }

    /// <summary>Whether the lower end belongs to the interval: <c>[1, 2)</c>. False where it is unbounded.</summary>
    public bool IncludesLower { get; }

    /// <summary>Whether the upper end belongs to the interval: <c>(1, 2]</c>. False where it is unbounded.</summary>
    public bool IncludesUpper { get; }

    /// <summary>Whether the interval is a single point, <see cref="Lower"/> and <see cref="Upper"/> the same value: <c>{0}</c> for x^2 &lt;= 0.</summary>
    public bool IsPoint => Lower is not null && Lower.Equals(Upper);

    /// <summary>
    /// The conditions on the other variables the interval is a solution under, empty if it always
    /// is: <c>a &gt; 0</c> for (b / a, inf) of a x &gt; b.
    /// </summary>
    public IReadOnlyList<Condition> Conditions { get; }

    /// <summary>The interval and its conditions after <c>if</c>: <c>[1, inf)</c>, <c>(-inf, 2)</c>, <c>{0}</c>, <c>(b, inf) if a &gt; 0</c>.</summary>
    public string Print() => Text(value => value.Print()) + SolutionSet.ConditionsText(Conditions);

    /// <summary>The interval and its conditions in LaTeX: <c>\left[1, \infty\right)</c>.</summary>
    public string ToLatex() => Latex(value => value.ToLatex()) + SolutionSet.ConditionsLatex(Conditions);

    /// <inheritdoc/>
    public override string ToString() => Print();

    internal string Text(Func<Expr, string> print) =>
        IsPoint ? "{" + print(Lower!) + "}"
        : (IncludesLower ? "[" : "(") + (Lower is null ? "-inf" : print(Lower)) + ", " + (Upper is null ? "inf" : print(Upper)) + (IncludesUpper ? "]" : ")");

    internal string Latex(Func<Expr, string> print) =>
        IsPoint ? "\\left\\{" + print(Lower!) + "\\right\\}"
        : (IncludesLower ? "\\left[" : "\\left(") + (Lower is null ? "-\\infty" : print(Lower)) + ", "
            + (Upper is null ? "\\infty" : print(Upper)) + (IncludesUpper ? "\\right]" : "\\right)");

    internal Interval With(IReadOnlyList<Condition> conditions) => new(Lower, IncludesLower, Upper, IncludesUpper, conditions);
}
