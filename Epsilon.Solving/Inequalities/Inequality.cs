using Epsilon.Core;

namespace Epsilon.Solving;

/// <summary>An inequality, left &lt; right and the like, to solve for one of its variables.</summary>
public sealed class Inequality
{
    private static readonly (string Text, Comparison Comparison)[] Operators =
    [
        ("<=", Comparison.LessOrEqual), (">=", Comparison.GreaterOrEqual), ("!=", Comparison.NotEqual),
        ("<", Comparison.Less), (">", Comparison.Greater),
    ];

    /// <summary>The inequality <paramref name="left"/> <paramref name="comparison"/> <paramref name="right"/>.</summary>
    /// <exception cref="ArgumentException"><paramref name="comparison"/> is <see cref="Comparison.Equal"/>, an <see cref="Equation"/>.</exception>
    public Inequality(Expr left, Comparison comparison, Expr right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        if (comparison == Comparison.Equal)
            throw new ArgumentException("Two sides that are equal make an Equation, not an Inequality.", nameof(comparison));
        if (!Enum.IsDefined(comparison))
            throw new ArgumentOutOfRangeException(nameof(comparison), comparison, "Not a comparison.");
        Left = left;
        Comparison = comparison;
        Right = right;
    }

    /// <summary>
    /// The inequality a condition states, as one on the parameters of a solution:
    /// <c>1 - x^2 &gt;= 0</c> solved for x gives where a solution for y needs it to hold.
    /// </summary>
    /// <exception cref="ArgumentException">The condition is an equality.</exception>
    public Inequality(Condition condition)
        : this(NotNull(condition).Left, condition.Comparison, condition.Right)
    {
    }

    private static Condition NotNull(Condition condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        return condition;
    }

    /// <summary>The left side.</summary>
    public Expr Left { get; }

    /// <summary>How the sides compare: <see cref="Comparison.Less"/>, <see cref="Comparison.LessOrEqual"/>, <see cref="Comparison.Greater"/>, <see cref="Comparison.GreaterOrEqual"/> or <see cref="Comparison.NotEqual"/>.</summary>
    public Comparison Comparison { get; }

    /// <summary>The right side.</summary>
    public Expr Right { get; }

    /// <summary>
    /// Reads an inequality, two expressions in the syntax of <see cref="ExprParser.Parse"/> with
    /// <c>&lt;</c>, <c>&lt;=</c>, <c>&gt;</c>, <c>&gt;=</c> or <c>!=</c> between them: <c>x^2 - 1 &lt;= 0</c>.
    /// </summary>
    /// <param name="input">The inequality.</param>
    /// <param name="variableNames">The names of the variables, as for <see cref="ExprParser.Parse"/>.</param>
    /// <exception cref="FormatException">
    /// The input has no comparison or more than one, has <c>=</c> alone (an <see cref="Equation"/>),
    /// or a side is malformed. Positions in the message count from the start of the whole input.
    /// </exception>
    public static Inequality Parse(string input, params string[] variableNames)
    {
        ArgumentNullException.ThrowIfNull(input);
        var found = new List<(int Position, int Length, Comparison Comparison)>();
        for (int i = 0; i < input.Length; i++)
        {
            if (input[i] == '=')
                throw new FormatException($"An inequality compares with <, <=, >, >= or !=, but there is '=' at position {i}; Equation.Parse reads an equation.");
            if (input[i] is not ('<' or '>' or '!'))
                continue;
            if (Array.Find(Operators, op => string.CompareOrdinal(input, i, op.Text, 0, op.Text.Length) == 0) is not { Text: not null } match)
                throw new FormatException($"Expected '!=' at position {i}.");
            found.Add((i, match.Text.Length, match.Comparison));
            i += match.Text.Length - 1;
        }

        if (found.Count == 0)
            throw new FormatException("An inequality needs <, <=, >, >= or != between its two sides.");
        if (found.Count > 1)
            throw new FormatException($"An inequality has one comparison, but there is another at position {found[1].Position}.");

        // Spaces in place of the left side keep the positions the parser reports for the right one.
        var (position, length, comparison) = found[0];
        Expr left = ExprParser.Parse(input[..position], variableNames);
        Expr right = ExprParser.Parse(new string(' ', position + length) + input[(position + length)..], variableNames);
        return new Inequality(left, comparison, right);
    }

    /// <summary>Solves the inequality for its only variable; see <see cref="Solve(string, Assumptions?)"/>.</summary>
    /// <exception cref="InvalidOperationException">The inequality has more than one variable.</exception>
    public IntervalSet Solve() => Solve(Equation.SingleVariable(Left, Right));

    /// <summary>
    /// Solves the inequality for <paramref name="variable"/> over the real numbers, exactly: the
    /// intervals and points where it holds and both sides are defined. The other variables are
    /// parameters, real numbers that the ends may contain.
    /// </summary>
    /// <param name="variable">The unknown.</param>
    /// <param name="assumptions">
    /// What is known about the variables. An assumption about the sign of the unknown leaves out
    /// the values that don't meet it.
    /// </param>
    public IntervalSet Solve(string variable, Assumptions? assumptions = null)
    {
        ArgumentNullException.ThrowIfNull(variable);
        return new Solver(variable, assumptions ?? Assumptions.None, complex: false).Solve(Left, Comparison, Right);
    }

    /// <summary>Solves the inequality numerically for its only variable; see <see cref="SolveNumerically(string, Assumptions?)"/>.</summary>
    /// <exception cref="InvalidOperationException">The inequality has more than one variable.</exception>
    public NumericIntervalSet SolveNumerically() => SolveNumerically(Equation.SingleVariable(Left, Right));

    /// <summary>
    /// The solutions for <paramref name="variable"/> as intervals with numbers for ends: those
    /// <see cref="Solve(string, Assumptions?)"/> finds, evaluated, and those whose ends are roots
    /// of a polynomial it can't solve exactly, as x^5 - x - 1 &gt; 0 has (1.1673039782614187, inf).
    /// A family of intervals, as sin(x) &gt; 0 has, is too many to list and leaves the inequality
    /// <see cref="NumericIntervalSet.Unsolved"/>; the overload with a range lists those in it.
    /// </summary>
    /// <param name="variable">The unknown.</param>
    /// <param name="assumptions">
    /// What is known about the unknown: an assumption about its sign leaves out the values that
    /// don't meet it.
    /// </param>
    /// <exception cref="InvalidOperationException">The inequality has a variable other than <paramref name="variable"/>.</exception>
    public NumericIntervalSet SolveNumerically(string variable, Assumptions? assumptions = null)
    {
        ArgumentNullException.ThrowIfNull(variable);
        Equation.RequireOnly(Left, Right, variable);
        return Solver.Numerically(variable, assumptions ?? Assumptions.None, Left, Comparison, Right, range: null);
    }

    /// <summary>Solves the inequality numerically in a range for its only variable; see <see cref="SolveNumerically(string, double, double, Assumptions?)"/>.</summary>
    /// <exception cref="InvalidOperationException">The inequality has more than one variable.</exception>
    public NumericIntervalSet SolveNumerically(double from, double to) => SolveNumerically(Equation.SingleVariable(Left, Right), from, to);

    /// <summary>
    /// The solutions for <paramref name="variable"/> in [<paramref name="from"/>, <paramref name="to"/>]
    /// as intervals with numbers for ends: those of <see cref="SolveNumerically(string, Assumptions?)"/>
    /// in the range, the intervals of each family in it, and where the ends are roots of parts it
    /// doesn't solve, as x - cos(x) &gt; 0, those found by scanning the range for the roots.
    /// Points where the inequality is undefined are never solutions.
    /// </summary>
    /// <remarks>
    /// The scan steps through the range on a grid, finer where the inequality oscillates through
    /// sines and cosines; roots closer together than a step can be missed. An infinite limit is
    /// scanned through a change of variable, with steps that get longer far from 0. A family with
    /// more than a million intervals in the range, or infinitely many, leaves the inequality
    /// <see cref="NumericIntervalSet.Unsolved"/>.
    /// </remarks>
    /// <param name="variable">The unknown.</param>
    /// <param name="from">The lower end of the range; may be -infinity.</param>
    /// <param name="to">The upper end of the range; may be infinity.</param>
    /// <param name="assumptions">What is known about the unknown, as for <see cref="SolveNumerically(string, Assumptions?)"/>.</param>
    /// <exception cref="ArgumentException">A limit is NaN, or <paramref name="from"/> isn't less than <paramref name="to"/>.</exception>
    /// <exception cref="InvalidOperationException">The inequality has a variable other than <paramref name="variable"/>.</exception>
    public NumericIntervalSet SolveNumerically(string variable, double from, double to, Assumptions? assumptions = null)
    {
        ArgumentNullException.ThrowIfNull(variable);
        Equation.RequireRange(from, to);
        Equation.RequireOnly(Left, Right, variable);
        return Solver.Numerically(variable, assumptions ?? Assumptions.None, Left, Comparison, Right, (from, to));
    }

    /// <summary>The inequality as text: <c>x^2 - 1 &lt;= 0</c>.</summary>
    public string Print() => new Condition(Left, Comparison, Right).Print();

    /// <summary>The inequality in LaTeX: <c>x^{2} - 1 \leq 0</c>.</summary>
    public string ToLatex() => new Condition(Left, Comparison, Right).ToLatex();

    /// <inheritdoc/>
    public override string ToString() => Print();
}
