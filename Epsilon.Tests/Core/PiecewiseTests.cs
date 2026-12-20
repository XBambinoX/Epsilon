using Epsilon.Core;
using Epsilon.LinearAlgebra;

namespace Epsilon.Tests.Core;

public class PiecewiseTests
{
    private static readonly Expr X = new Variable("x");
    private static readonly Expr Y = new Variable("y");

    // x^2 for x < 0, x otherwise.
    private static readonly Piecewise Parabola = new([(X.Pow(2), X < 0)], X);

    private static Condition Is(Expr left, Comparison comparison, Expr right) => new(left, comparison, right);

    [Theory]
    [InlineData(-3, 9)]
    [InlineData(0, 0)]
    [InlineData(5, 5)]
    public void The_branch_whose_condition_holds_gives_the_value(double x, double expected) =>
        Assert.Equal(expected, Parabola.Evaluate(x));

    [Fact]
    public void The_first_of_several_branches_that_hold_wins()
    {
        var steps = new Piecewise([(1, X < 1), (2, X < 2), (3, X < 3)], 4);

        Assert.Equal([1, 2, 3, 4], new double[] { 0, 1, 2.5, 3 }.Select(steps.Evaluate));
    }

    [Theory]
    [InlineData(Comparison.Less, 1, 0, 0)]
    [InlineData(Comparison.LessOrEqual, 1, 1, 0)]
    [InlineData(Comparison.Equal, 0, 1, 0)]
    [InlineData(Comparison.NotEqual, 1, 0, 1)]
    [InlineData(Comparison.GreaterOrEqual, 0, 1, 1)]
    [InlineData(Comparison.Greater, 0, 0, 1)]
    public void Every_comparison_below_at_and_above_the_number(Comparison comparison, double below, double at, double above)
    {
        var indicator = new Piecewise([(1, Is(X, comparison, 2))], 0);

        Assert.Equal([below, at, above], new double[] { 1, 2, 3 }.Select(indicator.Evaluate));
        Assert.Equal([below, at, above], new double[] { 1, 2, 3 }.Select(x => indicator.EvaluateComplex(x).Real));
    }

    [Fact]
    public void All_the_conditions_of_a_branch_must_hold()
    {
        var inside = new Piecewise([new PiecewiseBranch(1, X >= 0, X <= 1, Y > X)], 0);

        Assert.Equal(1, inside.Evaluate(("x", 0.5), ("y", 2)));
        Assert.Equal(0, inside.Evaluate(("x", 0.5), ("y", 0)));
        Assert.Equal(0, inside.Evaluate(("x", 2), ("y", 3)));
    }

    [Fact]
    public void Undefined_where_no_branch_holds_and_there_is_no_otherwise()
    {
        var zero = new Piecewise([(0, Is(X, Comparison.NotEqual, 0))]);

        Assert.Equal(0, zero.Evaluate(1));
        Assert.Equal(double.NaN, zero.Evaluate(0));
        Assert.Equal("NaN", zero.EvaluateComplex(0).ToString());
    }

    [Fact]
    public void Undefined_where_a_condition_that_decides_has_no_value()
    {
        // Not 2: whether ln(x) < 0 isn't known at -1.
        Assert.Equal(double.NaN, new Piecewise([(1, new Ln(X) < 0)], 2).Evaluate(-1));
        Assert.Equal(double.NaN, new Piecewise([(1, Is(new Ln(X), Comparison.NotEqual, 0))], 2).Evaluate(-1));

        // An earlier branch decides before it.
        Assert.Equal(3, new Piecewise([(3, X < 0), (1, new Ln(X) < 0)], 2).Evaluate(-1));
    }

    [Fact]
    public void A_condition_that_fails_decides_next_to_one_without_a_value()
    {
        Assert.Equal(2, new Piecewise([new PiecewiseBranch(1, X > 0, new Ln(X) < 1)], 2).Evaluate(-1));
        Assert.Equal(2, new Piecewise([new PiecewiseBranch(1, new Ln(X) < 1, X > 0)], 2).Evaluate(-1));
    }

    [Fact]
    public void Only_the_branch_taken_is_evaluated()
    {
        // sign(ln(x)) throws at -1, where ln(x) is NaN.
        var f = new Piecewise([(new Sign(new Ln(X)), X > 0)], 0);

        Assert.Equal(1, f.Evaluate(3));
        Assert.Equal(0, f.Evaluate(-1));
    }

    [Fact]
    public void Complex_values_are_equal_or_not_but_not_ordered()
    {
        var atI = new Piecewise([(1, Is(X, Comparison.Equal, Expr.I))], X);
        Assert.Equal(ComplexNumber.One, atI.EvaluateComplex(ComplexNumber.ImaginaryUnit));
        Assert.Equal(new ComplexNumber(2, 1), atI.EvaluateComplex(new ComplexNumber(2, 1)));

        // A real condition with a complex value is fine.
        var f = new Piecewise([(X * Expr.I, X < 0)], X);
        Assert.Equal(new ComplexNumber(0, -2), f.EvaluateComplex(-2));
        var error = Assert.Throws<NotSupportedException>(() => f.EvaluateComplex(new ComplexNumber(1, 1)));
        Assert.Contains("x < 0", error.Message);
        Assert.Contains("not ordered", error.Message);
    }

    [Fact]
    public void Compiles_to_the_values_of_Evaluate()
    {
        var f = new Piecewise([(X.Pow(2), X < -1), (new Ln(X), X > 0)], new Sin(X) + X.Pow(2));
        Func<double, double> compiled = f.Compile();

        foreach (double x in new[] { -3, -1, -0.5, 0, 0.1, 2, double.NaN, double.NegativeInfinity })
            Assert.Equal(f.Evaluate(x), compiled(x));
    }

    [Fact]
    public void Children_are_the_values_and_the_sides_of_the_conditions()
    {
        Assert.Equal<Expr>([X.Pow(2), X, 0, X], Parabola.Children);
        Assert.Same(Parabola, Parabola.WithChildren(Parabola.Children));
        Assert.Equal(new Piecewise([(Y, X < 1)], 2), Parabola.WithChildren([Y, X, 1, 2]));
        Assert.Throws<ArgumentException>(() => Parabola.WithChildren([X]));

        var two = new Piecewise([new PiecewiseBranch(1, X >= 0, X <= Y), new PiecewiseBranch(2, Y > 3)]);
        Assert.Equal<Expr>([1, X, 0, X, Y, 2, Y, 3], two.Children);
        Assert.Equal("piecewise(1, x >= 5 & x <= y, 2, y > 3)", two.WithChildren([1, X, 5, X, Y, 2, Y, 3]).Print());
    }

    [Fact]
    public void Variables_of_the_conditions_count_and_are_substituted()
    {
        var f = new Piecewise([(1, X < Y)], 0);

        Assert.Equal(new HashSet<string> { "x", "y" }, f.GetVariables());
        Assert.True(f.DependsOn("y"));
        Assert.Equal(new Piecewise([(1, X < 3)], 0), f.Substitute("y", 3));
        Assert.Same(f, f.Substitute("z", 3));
    }

    [Fact]
    public void Equal_only_with_the_same_branches_conditions_and_otherwise()
    {
        var same = new Piecewise([(X.Pow(2), X < 0)], X);
        Assert.Equal<Expr>(Parabola, same);
        Assert.Equal(Parabola.GetHashCode(), same.GetHashCode());

        Assert.NotEqual<Expr>(Parabola, new Piecewise([(X.Pow(2), X <= 0)], X));
        Assert.NotEqual<Expr>(Parabola, new Piecewise([(X.Pow(2), X < 0)]));

        // The same children, taken as one branch or as two.
        var one = new Piecewise([new PiecewiseBranch(1, X < 0, X < Y)], 2);
        var two = new Piecewise([(1, X < 0), (X, Y < 2)]);
        Assert.Equal<Expr>(one.Children, two.Children);
        Assert.NotEqual<Expr>(one, two);
    }

    [Fact]
    public void Sums_of_them_have_one_canonical_order()
    {
        Expr less = new Piecewise([(1, X < 0)], 0), lessOrEqual = new Piecewise([(1, X <= 0)], 0), open = new Piecewise([(1, X < 0)]);

        Assert.Equal((less + lessOrEqual + open).Canonicalize(), (open + lessOrEqual + less).Canonicalize());
        Assert.Equal("2piecewise(1, x < 0, 0)", (less + less).Simplify().Print());
        Assert.NotEqual(new Constant(0), (less - lessOrEqual).Simplify());
    }

    [Theory]
    [InlineData(SimplifyMode.Generic)]
    [InlineData(SimplifyMode.Strict)]
    public void Simplify_keeps_the_conditions(SimplifyMode mode)
    {
        Assert.Equal("piecewise(2x, 3x < y, 0)", new Piecewise([(X + X, 2 * X + X < Y)], Y - Y).Simplify(mode).Print());
        Assert.Equal("piecewise(0, x != 0)", new Piecewise([(0, Is(X, Comparison.NotEqual, 0))]).Simplify(mode).Print());
    }

    [Fact]
    public void Prints_the_values_each_before_its_conditions()
    {
        Assert.Equal("piecewise(x^2, x < 0, x)", Parabola.Print());
        Assert.Equal("piecewise(0, x != 0)", new Piecewise([(0, Is(X, Comparison.NotEqual, 0))]).Print());
        Assert.Equal("piecewise(x + 1, x = -1, 2x, x >= y + 1, -x)",
            new Piecewise([(X + 1, Is(X, Comparison.Equal, -1)), (2 * X, X >= Y + 1)], -X).Print());
        Assert.Equal("2piecewise(x^2, x < 0, x) + 1", (2 * Parabola + 1).Print());
        Assert.Equal("piecewise(x^2, x < 0, x)^2", Parabola.Pow(2).Print());
        Assert.Equal("piecewise((x ^ 2), x < 0, (x + 1))", new Piecewise([(X.Pow(2), X < 0)], X + 1).ToString());
    }

    [Fact]
    public void Conditions_that_continue_one_another_print_as_a_chain()
    {
        static string Printed(params Condition[] conditions) => new Piecewise([new PiecewiseBranch(1, conditions)], 0).Print();

        Assert.Equal("piecewise(1, 0 <= x <= 1, 0)", Printed(0 <= X, X <= 1));
        Assert.Equal("piecewise(1, 3 > x >= y > 0, 0)", Printed(3 > X, X >= Y, Y > 0));
        Assert.Equal("piecewise(1, x >= 0 & x <= 1, 0)", Printed(X >= 0, X <= 1));
        Assert.Equal("piecewise(1, 0 < x & x > y, 0)", Printed(0 < X, X > Y));
        Assert.Equal("piecewise(1, x != 0 & 0 < y, 0)", Printed(Is(X, Comparison.NotEqual, 0), 0 < Y));
    }

    [Fact]
    public void Latex_uses_cases()
    {
        Assert.Equal(@"\begin{cases} x^{2} & \text{if } x < 0 \\ x & \text{otherwise} \end{cases}", Parabola.ToLatex());
        Assert.Equal(@"\begin{cases} 1 & \text{if } 0 \leq x \leq 1 \text{ and } y \neq 0 \end{cases}",
            new Piecewise([new PiecewiseBranch(1, 0 <= X, X <= 1, Is(Y, Comparison.NotEqual, 0))]).ToLatex());
    }

    [Fact]
    public void Latex_puts_cases_inside_an_operation_in_parentheses()
    {
        const string Cases = @"\begin{cases} 1 & \text{if } x < 0 \end{cases}";
        Expr f = new Piecewise([(1, X < 0)]);

        Assert.Equal($@"\left({Cases}\right) + 1", (f + 1).ToLatex());
        Assert.Equal($@"2 \cdot \left({Cases}\right)", (2 * f).ToLatex());
        Assert.Equal($@"\left({Cases}\right)^{{2}}", f.Pow(2).ToLatex());
        Assert.Equal($@"\sin\left({Cases}\right)", new Sin(f).ToLatex());
    }

    [Fact]
    public void Comparison_operators_build_conditions()
    {
        Assert.Equal(Is(X, Comparison.Less, 1), X < 1);
        Assert.Equal(Is(X, Comparison.LessOrEqual, Y + 1), X <= Y + 1);
        Assert.Equal(Is(2, Comparison.Greater, X), 2 > X);
        Assert.Equal(Is(X, Comparison.GreaterOrEqual, new Rational(1, 2)), X >= 0.5);
    }

    [Fact]
    public void Patterns_take_a_node_apart()
    {
        Assert.True(Parabola is Piecewise(var branches, var otherwise) && branches.Length == 1 && X.Equals(otherwise));
        var (value, conditions) = Parabola.Branches[0];
        Assert.Equal(X.Pow(2), value);
        Assert.Equal<Condition>([X < 0], conditions);
    }

    [Fact]
    public void Branches_without_conditions_and_nulls_are_rejected()
    {
        Assert.Throws<ArgumentException>(() => new Piecewise(new List<PiecewiseBranch>(), X));
        Assert.Throws<ArgumentException>(() => new PiecewiseBranch(X));
        Assert.Throws<ArgumentNullException>(() => new PiecewiseBranch(null!, X < 0));
        Assert.Throws<ArgumentNullException>(() => new PiecewiseBranch(X, X < 0, null!));
        Assert.Throws<ArgumentNullException>(() => new Piecewise((IReadOnlyList<PiecewiseBranch>)null!));
        Assert.Throws<ArgumentNullException>(() => new Piecewise((IReadOnlyList<(Expr, Condition)>)null!));
        Assert.Throws<ArgumentNullException>(() => new Piecewise([(X, null!)]));
    }

    [Fact]
    public void The_derivative_by_a_variable_it_depends_on_is_planned()
    {
        Assert.Equal(new Constant(0), Parabola.Differentiate("y"));
        Assert.Contains("planned for a future version", Assert.Throws<NotSupportedException>(() => Parabola.Differentiate("x")).Message);
    }

    private static Expr Parsed(string input) => ExprParser.Parse(input);

    [Fact]
    public void Parses_values_each_before_its_conditions()
    {
        Assert.Equal(Parabola, Parsed("piecewise(x^2, x < 0, x)"));
        Assert.Equal(new Piecewise([(0, Is(X, Comparison.NotEqual, 0))]), Parsed("piecewise(0, x != 0)"));
        Assert.Equal(new Piecewise([(1, X < 0), (2, X >= 5), (3, Is(X, Comparison.Equal, Y))], 4),
            Parsed("piecewise(1, x<0, 2, x>=5, 3, x=y, 4)"));
        Assert.Equal(2 * Parabola + 1, Parsed("2piecewise(x^2, x < 0, x) + 1"));
        Assert.Equal(new Piecewise([(new Min(X, 1), Y > new Max(X, 2))], Parabola),
            Parsed("piecewise(min(x, 1), y > max(x, 2), piecewise(x^2, x < 0, x))"));
        Assert.Equal(new Piecewise([(new Abs(X), new Abs(X) < 1)], 1), Parsed("piecewise(|x|, |x| < 1, 1)"));
    }

    [Fact]
    public void Parses_chains_and_several_conditions()
    {
        Assert.Equal(new Piecewise([new PiecewiseBranch(1, 0 <= X, X < 1)], 0), Parsed("piecewise(1, 0 <= x < 1, 0)"));
        Assert.Equal(new Piecewise([new PiecewiseBranch(1, X >= 0, X <= 1, 3 > Y, Y > X, X > -(Expr)1)], 0),
            Parsed("piecewise(1, x >= 0 & x <= 1 & 3 > y > x > -1, 0)"));
        Assert.Equal(new Piecewise([new PiecewiseBranch(1, Is(X, Comparison.Equal, Y), Is(Y, Comparison.Equal, 0))]),
            Parsed("piecewise(1, x = y = 0)"));
    }

    [Theory]
    [InlineData("piecewise(x^2, x < 0, x)")]
    [InlineData("piecewise(0, x != 0)")]
    [InlineData("piecewise(1, 0 <= x < 1 & y != 0, 2, x = y = 3, sin(x))")]
    [InlineData("2ln(x) * piecewise(x, x > y)^2")]
    [InlineData("exp(piecewise(1, x >= y + 1, -x))")]
    public void Print_is_parsed_back(string input)
    {
        Assert.Equal(input, Parsed(input).Print());
        Assert.Equal(Parsed(input), Parsed(Parsed(input).Print()));
    }

    [Theory]
    [InlineData("piecewise(x)", "Expected a condition after the value: piecewise(value, condition, ..., otherwise).")]
    [InlineData("piecewise(x, y, z)", "Argument 2 of piecewise must be a condition, such as x < 0.")]
    [InlineData("piecewise(x < 0, x)", "piecewise takes each value before its condition: piecewise(value, condition, ..., otherwise).")]
    [InlineData("piecewise(x, x < 0, y, x)", "Argument 4 of piecewise must be a condition, such as x < 0.")]
    [InlineData("piecewise(x, 0 < x > 1)", "A chain of comparisons goes one way, as 0 <= x < 1; join others with '&'.")]
    [InlineData("piecewise(x, x != y != 1)", "A chain of comparisons goes one way, as 0 <= x < 1; join others with '&'.")]
    [InlineData("piecewise(x, x < 0", "Expected closing ')' after arguments of 'piecewise'.")]
    [InlineData("piecewise(x, x < )", "Unexpected token ')'.")]
    [InlineData("piecewise(x, x < 0, )", "Unexpected token ')'.")]
    [InlineData("piecewise()", "Unexpected token ')'.")]
    [InlineData("piecewise + 1", "Expected '(' after function name 'piecewise'.")]
    [InlineData("piecewise(x, x == 0)", "Unexpected '==' at position 15: equality is written '='.")]
    [InlineData("piecewise(x, x ! 0)", "Unexpected character '!' at position 15.")]
    [InlineData("x < 1", "Unexpected '<': comparisons are only the conditions of piecewise(value, condition, ..., otherwise).")]
    [InlineData("(x >= 1)", "Unexpected '>=': comparisons are only the conditions of piecewise(value, condition, ..., otherwise).")]
    [InlineData("sin(x = 1)", "Unexpected '=': comparisons are only the conditions of piecewise(value, condition, ..., otherwise).")]
    [InlineData("|x != 1|", "Unexpected '!=': comparisons are only the conditions of piecewise(value, condition, ..., otherwise).")]
    [InlineData("x & y", "Unexpected '&': comparisons are only the conditions of piecewise(value, condition, ..., otherwise).")]
    public void Malformed_input_says_what_is_wrong(string input, string message) =>
        Assert.Equal(message, Assert.Throws<FormatException>(() => Parsed(input)).Message);

    [Fact]
    public void Entries_of_a_matrix_and_declared_names()
    {
        Assert.Equal(new Piecewise([(1, new Variable("theta") < 0)], 2), ExprParser.Parse("piecewise(1, theta < 0, 2)", "theta"));
        Assert.Equal(Parabola, Matrix<Expr>.Parse("[[1, piecewise(x^2, x < 0, x)]]")[0, 1]);
    }
}
