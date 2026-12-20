<div align="center">

![Epsilon](assets/icon.png)

# Epsilon

[![CI](https://github.com/XBambinoX/Epsilon/actions/workflows/ci.yml/badge.svg)](https://github.com/XBambinoX/Epsilon/actions/workflows/ci.yml)
[![.NET](https://img.shields.io/badge/.NET-10.0-512BD4)](https://dotnet.microsoft.com/)
[![License: MIT](https://img.shields.io/badge/license-MIT-green)](LICENSE.txt)

</div>

**Symbolic math for .NET**: exact formulas, derivatives, integrals, equations and matrices, with no
dependencies beyond the .NET base library.

## Core

```csharp
using Epsilon.Core;

Expr f = ExprParser.Parse("x^3 - 2x^2 + x", "x");

f.Differentiate("x").Print();                        // 3x^2 - 4x + 1
f.TryFactorReal("x").Factored.Print();               // x * (x - 1)^2
ExprParser.Parse("cos(3pi/4)").Simplify().Print();   // -sqrt(2) / 2
ExprParser.Parse("max(x^2, 1)").Differentiate("x").Print();   // piecewise(2x, x^2 > 1, 0, x^2 < 1)
```

## Calculus

```csharp
using Epsilon.Calculus;

ExprParser.Parse("x^3 - 3*x + y^2").Gradient("x", "y").Print();                // [3x^2 - 3, 2y]
ExprParser.Parse("x*exp(x)").Integrate("x").Print();                           // x * exp(x) - exp(x)
ExprParser.Parse("(1 + 1/x)^x").Limit("x", double.PositiveInfinity).Print();   // e
ExprParser.Parse("exp(-x^2)").IntegrateExact("x", double.NegativeInfinity, double.PositiveInfinity).Print();   // sqrt(π)
```

## Equations and inequalities

```csharp
using Epsilon.Solving;

Equation.Parse("x^2 - 5x + 6 = 0").Solve().Print();         // {2, 3}
Equation.Parse("sin(x) = 1/2").Solve().Print();             // {π / 6 + 2 * π * k, 5 * π / 6 + 2 * π * k | k in Z}
Equation.Parse("E = m*v^2/2").Solve("v").Print();           // {-sqrt(2E / m), sqrt(2E / m)} if m != 0 and E / m >= 0
Inequality.Parse("(x + 1)/(x - 2) <= 0").Solve().Print();   // [-1, 2)
```

## Linear algebra

```csharp
using Epsilon.LinearAlgebra;

Matrix<Expr>.Parse("[[a, b], [c, d]]").Determinant().Print();   // a * d - b * c
Matrix<Expr>.Parse("[[1, 2], [3, 4]]").Inverse().Print();       // [[-2, 1], [3/2, -1/2]]
Matrix<double>.FromRows([1, 0], [1, 1], [1, 2], [1, 3]).LeastSquares([1, 3, 4, 4]);   // [1.5, 1]
```

## Packages

| Package | What it does | Documentation | NuGet |
|---|---|---|---|
| [Epsilon](Epsilon.Core/README.md) | The core: parsing, exact simplification, derivatives, factoring, expressions given by cases, LaTeX, compiling to fast delegates | [Guides](Epsilon.Core/docs/README.md), [API](Epsilon.Core/docs/api-reference.md) | [![NuGet](https://img.shields.io/nuget/v/Epsilon)](https://www.nuget.org/packages/Epsilon) |
| [Epsilon.Calculus](Epsilon.Calculus/README.md) | Gradients and Hessians, series, limits, antiderivatives, definite and line integrals, exact and numeric | [Guides](Epsilon.Calculus/docs/README.md), [API](Epsilon.Calculus/docs/api-reference.md) | [![NuGet](https://img.shields.io/nuget/v/Epsilon.Calculus)](https://www.nuget.org/packages/Epsilon.Calculus) |
| [Epsilon.Solving](Epsilon.Solving/README.md) | Equations and inequalities in one unknown: exact, with conditions on the parameters, or numeric | [Guides](Epsilon.Solving/docs/README.md), [API](Epsilon.Solving/docs/api-reference.md) | [![NuGet](https://img.shields.io/nuget/v/Epsilon.Solving)](https://www.nuget.org/packages/Epsilon.Solving) |
| [Epsilon.LinearAlgebra](Epsilon.LinearAlgebra/README.md) | Symbolic, exact and numeric matrices: determinants, inverses, decompositions, least squares; 3D transforms and quaternions; C# code generation | [Guides](Epsilon.LinearAlgebra/docs/README.md), [API](Epsilon.LinearAlgebra/docs/api-reference.md) | [![NuGet](https://img.shields.io/nuget/v/Epsilon.LinearAlgebra)](https://www.nuget.org/packages/Epsilon.LinearAlgebra) |

They need .NET 10. Each brings the core with it, and `Epsilon.Calculus` all the others:

```bash
dotnet add package Epsilon.Calculus
```

## Design principles

- **Exact first.** Rationals instead of doubles; exact factoring or none at all.
- **Never wrong, sometimes unsimplified.** A rule that needs a condition is applied only when the
  condition is known to hold.
- **No dependencies.** Only the .NET base library.
- **Documented.** Every example in the documentation is checked by a test.

## Roadmap

Planned, in this order:

1. **Equations**: systems of equations.
2. **Calculus**: double, triple and surface integrals, contour integrals, Fourier series.
3. **Measure theory**: the Jordan and Lebesgue measures, the Lebesgue integral.
4. **Transforms**: Fourier, Laplace, wavelets.
5. **Probability theory**: under consideration.

The core keeps improving alongside them: see [its roadmap](Epsilon.Core/README.md#roadmap).

## Building from source

```bash
git clone https://github.com/XBambinoX/Epsilon.git
cd Epsilon
dotnet test
```

See [CONTRIBUTING](CONTRIBUTING.md) for bug reports and changes, and the [changelog](CHANGELOG.md).

## License

[MIT](LICENSE.txt), copyright (c) 2026 Max Zakharov.
