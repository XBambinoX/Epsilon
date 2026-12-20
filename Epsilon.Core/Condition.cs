namespace Epsilon.Core;

/// <summary>How the two sides of a <see cref="Condition"/> compare.</summary>
public enum Comparison
{
    /// <summary><c>=</c></summary>
    Equal,

    /// <summary><c>!=</c></summary>
    NotEqual,

    /// <summary><c>&lt;</c></summary>
    Less,

    /// <summary><c>&lt;=</c></summary>
    LessOrEqual,

    /// <summary><c>&gt;</c></summary>
    Greater,

    /// <summary><c>&gt;=</c></summary>
    GreaterOrEqual,
}

/// <summary>
/// Two expressions compared, such as <c>a != 0</c> or <c>x &lt;= 1</c>: the condition a
/// solution of an equation holds under, as a != 0 for -b / a.
/// </summary>
public sealed record Condition
{
    /// <summary>The condition <paramref name="left"/> <paramref name="comparison"/> <paramref name="right"/>.</summary>
    public Condition(Expr left, Comparison comparison, Expr right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        Left = left;
        Comparison = comparison;
        Right = right;
    }

    /// <summary>The left side.</summary>
    public Expr Left { get; }

    /// <summary>How the sides compare.</summary>
    public Comparison Comparison { get; }

    /// <summary>The right side.</summary>
    public Expr Right { get; }

    /// <summary>The condition as text: <c>a != 0</c>, <c>E / m &gt;= 0</c>.</summary>
    public string Print() => $"{Left.Print()} {Comparison.Symbol()} {Right.Print()}";

    /// <summary>The condition in LaTeX: <c>a \neq 0</c>.</summary>
    public string ToLatex() => $"{Left.ToLatex()} {LatexSymbol(Comparison)} {Right.ToLatex()}";

    /// <inheritdoc/>
    public override string ToString() => Print();

    // Null where a side has no value.
    internal bool? Holds(IReadOnlyDictionary<string, double> bindings) =>
        Holds(Left.Evaluate(bindings), Right.Evaluate(bindings));

    internal bool? Holds(IReadOnlyDictionary<string, ComplexNumber> bindings)
    {
        ComplexNumber left = Left.EvaluateComplex(bindings), right = Right.EvaluateComplex(bindings);
        if (double.IsNaN(left.Real) || double.IsNaN(left.Imaginary) || double.IsNaN(right.Real) || double.IsNaN(right.Imaginary))
            return null;

        return Comparison switch
        {
            Comparison.Equal => left == right,
            Comparison.NotEqual => left != right,
            _ when left.Imaginary == 0 && right.Imaginary == 0 => Holds(left.Real, right.Real),
            _ => throw new NotSupportedException(
                $"The condition {Print()} compares {left} with {right}: complex numbers are not ordered."),
        };
    }

    private bool? Holds(double left, double right) =>
        double.IsNaN(left) || double.IsNaN(right) ? null : Comparison.Holds(left.CompareTo(right));

    // Holds exactly where this one fails: x >= 1 for x < 1.
    internal Condition Opposite() => new(Left, Comparison.Opposite(), Right);

    // The same with the sides swapped: 1 > x for x < 1.
    internal Condition Reversed() => new(Right, Comparison.Reversed(), Left);

    internal static string Text(IReadOnlyList<Condition> conditions, Func<Expr, string> print) =>
        Joined(conditions, print, Comparisons.Symbol, " & ");

    internal static string Latex(IReadOnlyList<Condition> conditions, Func<Expr, string> print) =>
        Joined(conditions, print, LatexSymbol, " \\text{ and } ");

    // 0 <= x and x <= 1 are written as one chain, 0 <= x <= 1.
    private static string Joined(
        IReadOnlyList<Condition> conditions, Func<Expr, string> print, Func<Comparison, string> symbol, string and)
    {
        string text = "";
        for (int i = 0; i < conditions.Count; i++)
        {
            Condition condition = conditions[i];
            if (i == 0)
                text = print(condition.Left);
            else if (!condition.Continues(conditions[i - 1]))
                text += and + print(condition.Left);
            text += $" {symbol(condition.Comparison)} {print(condition.Right)}";
        }
        return text;
    }

    internal bool Continues(Condition previous) =>
        Comparison != Comparison.NotEqual && previous.Comparison != Comparison.NotEqual &&
        Comparison.Way() == previous.Comparison.Way() && Left.Equals(previous.Right);

    private static string LatexSymbol(Comparison comparison) => comparison switch
    {
        Comparison.Equal => "=",
        Comparison.NotEqual => "\\neq",
        Comparison.Less => "<",
        Comparison.LessOrEqual => "\\leq",
        Comparison.Greater => ">",
        _ => "\\geq",
    };
}

internal static class Comparisons
{
    public static string Symbol(this Comparison comparison) => comparison switch
    {
        Comparison.Equal => "=",
        Comparison.NotEqual => "!=",
        Comparison.Less => "<",
        Comparison.LessOrEqual => "<=",
        Comparison.Greater => ">",
        _ => ">=",
    };

    // -1 for < and <=, 1 for > and >=.
    public static int Way(this Comparison comparison) => comparison switch
    {
        Comparison.Less or Comparison.LessOrEqual => -1,
        Comparison.Greater or Comparison.GreaterOrEqual => 1,
        _ => 0,
    };

    // Whether the comparison holds for sides whose difference has this sign.
    public static bool Holds(this Comparison comparison, int sign) => comparison switch
    {
        Comparison.Equal => sign == 0,
        Comparison.NotEqual => sign != 0,
        Comparison.Less => sign < 0,
        Comparison.LessOrEqual => sign <= 0,
        Comparison.Greater => sign > 0,
        _ => sign >= 0,
    };

    // The comparison that holds for just the signs given: <= for -1 and 0. Null for none or all of them.
    public static Comparison? Where(Func<int, bool> holds) => (holds(-1), holds(0), holds(1)) switch
    {
        (true, false, false) => Comparison.Less,
        (true, true, false) => Comparison.LessOrEqual,
        (false, true, false) => Comparison.Equal,
        (false, true, true) => Comparison.GreaterOrEqual,
        (false, false, true) => Comparison.Greater,
        (true, false, true) => Comparison.NotEqual,
        _ => null,
    };

    // Holds exactly where the other fails: x < 1 and x >= 1.
    public static Comparison Opposite(this Comparison comparison) => comparison switch
    {
        Comparison.Equal => Comparison.NotEqual,
        Comparison.NotEqual => Comparison.Equal,
        Comparison.Less => Comparison.GreaterOrEqual,
        Comparison.LessOrEqual => Comparison.Greater,
        Comparison.Greater => Comparison.LessOrEqual,
        _ => Comparison.Less,
    };

    // With the sides swapped, or both negated: x < 1 and 1 > x.
    public static Comparison Reversed(this Comparison comparison) => comparison switch
    {
        Comparison.Less => Comparison.Greater,
        Comparison.LessOrEqual => Comparison.GreaterOrEqual,
        Comparison.Greater => Comparison.Less,
        Comparison.GreaterOrEqual => Comparison.LessOrEqual,
        _ => comparison,
    };
}
