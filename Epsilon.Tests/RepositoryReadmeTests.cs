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
        Assert.Equal("piecewise(2x, x^2 > 1, 0, x^2 < 1)", ExprParser.Parse("max(x^2, 1)").Differentiate("x").Print());
    }

    [Fact]
    public void Linear_algebra()
    {
        Assert.Equal("a * d - b * c", Matrix<Expr>.Parse("[[a, b], [c, d]]").Determinant().Print());
        Assert.Equal("[[-2, 1], [3/2, -1/2]]", Matrix<Expr>.Parse("[[1, 2], [3, 4]]").Inverse().Print());
        Assert.Equal("[1.5, 1]", Matrix<double>.FromRows([1, 0], [1, 1], [1, 2], [1, 3]).LeastSquares([1, 3, 4, 4]).ToString());
    }

    [Fact]
    public void Calculus()
    {
        Assert.Equal("[3x^2 - 3, 2y]", ExprParser.Parse("x^3 - 3*x + y^2").Gradient("x", "y").Print());
        Assert.Equal("x * exp(x) - exp(x)", ExprParser.Parse("x*exp(x)").Integrate("x").Print());
        Assert.Equal("e", ExprParser.Parse("(1 + 1/x)^x").Limit("x", double.PositiveInfinity).Print());
        Assert.Equal("sqrt(π)", ExprParser.Parse("exp(-x^2)").IntegrateExact("x", double.NegativeInfinity, double.PositiveInfinity).Print());
    }

    [Fact]
    public void Equations_and_inequalities()
    {
        Assert.Equal("{2, 3}", Equation.Parse("x^2 - 5x + 6 = 0").Solve().Print());
        Assert.Equal("{π / 6 + 2 * π * k, 5 * π / 6 + 2 * π * k | k in Z}", Equation.Parse("sin(x) = 1/2").Solve().Print());
        Assert.Equal("{-sqrt(2E / m), sqrt(2E / m)} if m != 0 and E / m >= 0", Equation.Parse("E = m*v^2/2").Solve("v").Print());
        Assert.Equal("[-1, 2)", Inequality.Parse("(x + 1)/(x - 2) <= 0").Solve().Print());
    }
}
