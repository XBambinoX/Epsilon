using Xunit;
using Epsilon.Calculus;
using Epsilon.Core;
using Epsilon.LinearAlgebra;
using Epsilon.Solving;

namespace Epsilon.Tests;

// Every example in the repository README.md, which gives a few examples per package.
public class RepositoryReadmeExamplesTests
{
    [Fact]
    public void Core()
    {
        Expr f = ExprParser.Parse("x^3 - 2x^2 + x", "x");

        Assert.Equal("3x^2 - 4x + 1", f.Differentiate("x").Print());
        Assert.Equal("x * (x - 1)^2", f.TryFactorReal("x").Factored.Print());
        Assert.Equal("-sqrt(2) / 2", ExprParser.Parse("cos(3pi/4)").Simplify().Print());
    }

    [Fact]
    public void Linear_algebra()
    {
        var m = Matrix<Expr>.Parse("[[a, b], [c, d]]");

        Assert.Equal("a * d - b * c", m.Determinant().Print());
        Assert.Equal("[[-2, 1], [3/2, -1/2]]", Matrix<Expr>.Parse("[[1, 2], [3, 4]]").Inverse().Print());
        Assert.Equal(2, Matrix<double>.FromRows([1, 2, 3], [4, 5, 6], [7, 8, 9]).Rank());
        Assert.Equal("[1.5, 1]", Matrix<double>.FromRows([1, 0], [1, 1], [1, 2], [1, 3]).LeastSquares([1, 3, 4, 4]).ToString());
        Assert.Equal("[2, 3, 4]", Matrix4x4<double>.Translation((1, 2, 3)).TransformPoint((1, 1, 1)).ToString());
    }

    [Fact]
    public void Calculus()
    {
        var f = ExprParser.Parse("x^3 - 3*x + y^2");

        Assert.Equal("[3x^2 - 3, 2y]", f.Gradient("x", "y").Print());
        Assert.Equal(CriticalPointKind.LocalMinimum, f.ClassifyCriticalPoint(("x", 1), ("y", 0)));
        Assert.Equal("x * exp(x) - exp(x)", ExprParser.Parse("x*exp(x)").Integrate("x").Print());
        Assert.Equal("ln(abs((x - 1) / (x + 1))) / 2", ExprParser.Parse("1/(x^2 - 1)").Integrate("x").Print());
        Assert.Equal("e", ExprParser.Parse("(1 + 1/x)^x").Limit("x", double.PositiveInfinity).Print());
        Assert.Equal("sqrt(π)", ExprParser.Parse("exp(-x^2)").IntegrateExact("x", double.NegativeInfinity, double.PositiveInfinity).Print());
        Assert.Equal(-4, ExprParser.Parse("ln(x)/sqrt(x)").Integrate(0, 1));
    }

    [Fact]
    public void Equations_and_inequalities()
    {
        Assert.Equal("{2, 3}", Equation.Parse("x^2 - 5x + 6 = 0").Solve().Print());
        Assert.Equal("{π / 6 + 2 * π * k, 5 * π / 6 + 2 * π * k | k in Z}", Equation.Parse("sin(x) = 1/2").Solve().Print());
        Assert.Equal("{0, 1}", Equation.Parse("4^x - 3*2^x + 2 = 0").Solve().Print());
        Assert.Equal("{-sqrt(2E / m), sqrt(2E / m)} if m != 0 and E / m >= 0", Equation.Parse("E = m*v^2/2").Solve("v").Print());
        Assert.Equal("{0.7390851332151607}", Equation.Parse("x = cos(x)").SolveNumerically(-10, 10).Print());

        Assert.Equal("[-1, 2)", Inequality.Parse("(x + 1)/(x - 2) <= 0").Solve().Print());
        Assert.Equal("(2 * π * k, π + 2 * π * k), k in Z", Inequality.Parse("sin(x) > 0").Solve().Print());
        Assert.Equal("(b / a, inf) if a > 0; (-inf, b / a) if a < 0; (-inf, inf) if a = 0 and b < 0", Inequality.Parse("a*x > b").Solve("x").Print());
    }
}
