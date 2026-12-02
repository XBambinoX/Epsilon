# Changelog

All notable changes to the `Epsilon.Solving` package are documented here.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the
project follows [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.1.0] - 2026-12-02

Inequalities in one unknown. It needs `Epsilon` 1.4.0 or later, as 1.0.0 did, and
keeps the API of 1.0.0.

### Added

- **Inequalities.** `Inequality`, from two expressions and a `Comparison`, from a `Condition`,
  or read by `Inequality.Parse("x^2 - 1 <= 0")` with `<`, `<=`, `>`, `>=` or `!=`, with its
  `Left`, `Comparison` and `Right`, `Print` and `ToLatex`. `Solve()` and
  `Solve(variable, assumptions)` give an `IntervalSet`. It lists the intervals and points where
  the inequality holds and both sides are defined, apart from one another and in ascending
  order: `(-inf, -1) U (1, inf)`, with points next to one another in one brace, `{-1, 1}`. Its
  `Unsolved` lists the inequalities whose solutions weren't found. Solved are:
  - polynomial and rational inequalities, by the sign between their roots and poles. A root
    repeated an even number of times keeps the sign, and a pole is never a solution;
  - inequalities in roots, logarithms, exponentials, absolute values and inverse functions,
    where both sides are defined, with the ends of the domain among the points that split the
    line;
  - `!=`, which holds everywhere but at the roots;
  - periodic inequalities, solved over one period, as families of intervals, one for every
    integer k: `(2 * π * k, π + 2 * π * k), k in Z` for sin(x) > 0. Families of points are
    found too: `{2 * π * k}, k in Z` for cos(x) >= 1.
- **Intervals.** An `Interval` has its `Lower` and `Upper` ends, null where it is unbounded,
  `IncludesLower`, `IncludesUpper`, `IsPoint`, and the `Conditions` it holds under. A family
  also has its `Period` and `Index`, and `At(index)` gives one of its intervals.
- **Set operations.** `IntervalSet.Intersect` and `Union` combine solution sets, families
  included, which meet over a common period. `Within(from, to)` lists the intervals of each
  family in a range.
- **Parameters.** An inequality with parameters is solved case by case, each interval with the
  conditions it holds under: `(b / a, inf) if a > 0; (-inf, b / a) if a < 0; (-inf, inf) if a = 0 and b < 0`
  for a x > b. Where none of the cases holds, there is no solution. Ends that can't be ordered
  split `Intersect` and `Within` into the cases that order them: `[a, b] if a <= b` for x >= a
  and x <= b. Assumptions about the parameters and the unknown decide the cases.
- **Numeric inequalities.** `Inequality.SolveNumerically`, with a range or without one, gives a
  `NumericIntervalSet` of `NumericInterval`s with doubles for ends. It holds the exact solutions
  evaluated and the intervals whose ends are roots of a polynomial without a formula:
  `(1.1673039782614187, inf)` for x^5 - x - 1 > 0. In a range it also lists the intervals of
  each family, and finds by a scan the ends that aren't found exactly: `(0.7390851332151607, 10]`
  for x - cos(x) > 0 in [-10, 10]. `Contains` tells whether a number is a solution.
- **Documentation**: a new guide, [inequalities](docs/inequalities.md). Inequalities were added
  to [numeric solutions](docs/numeric-solutions.md), [getting started](docs/getting-started.md)
  and the package README. The [API reference](docs/api-reference.md) and the
  [known limitations](docs/limitations.md) were brought up to date. Every example is checked by
  a test.

### Fixed

- A family of solutions with pi in the argument kept its period unsimplified, and families half a
  period apart weren't merged: sin(2 pi x) = 0 gave `{k, 1/2 + 4π^2 * k / (2 * π)^2 | k in Z}`, and
  now gives `{k / 2 | k in Z}`. cos(2 pi x) = 0 now gives `{1/4 + k / 2 | k in Z}`.

## [1.0.0] - 2026-11-23

The first release. It needs `Epsilon` 1.4.0 or later, whose root finding it takes over.

### Added

- **Equations.** `Equation`, from two expressions or read by `Equation.Parse("sin(x) = 1/2")`,
  with its `Left` and `Right` sides, `Print` and `ToLatex`.
- **Exact solutions.** `Solve()` and `Solve(variable, assumptions)` over the real numbers, and
  `SolveComplex()` and `SolveComplex(variable)` over the complex ones, give a `SolutionSet`: the
  solutions each once, numbers in ascending order, or every value with the conditions where
  the equation holds, and in `Unsolved` the parts that weren't solved. No step enlarges the
  domain, so a root of a denominator, or a value where a logarithm is undefined, is no
  solution. Solved are:
  - polynomial and rational equations: linear and quadratic ones, cubics in radicals by
    Cardano's formula or with cosines, quartics whose resolvent cubic has a rational root, and
    polynomials of higher degree that factor into those, a repeated root once;
  - equations in exp, ln, powers, roots, abs, the inverse trigonometric functions and the
    hyperbolic functions and their inverses, undone by their inverses branch by branch, each
    with what it needs of the other side, as exp(u) = c a c > 0;
  - equations in sin, cos, tan, cot, sec and csc, as families of solutions, one value for every
    integer k, with families half a period apart merged into one, and conditions on k where
    only some of its values are solutions;
  - equations with roots of the unknown, raised to powers until a polynomial is left, without
    the solutions that adds;
  - polynomials in one function of the unknown, solved for that function first, with
    exponentials of one base, as 4^x and 2^x or exp(2x) and exp(-x), and roots of one
    radicand, as x^(2/3) and x^(1/3) or sqrt(x) and x, brought to one of them.
- **Parameters.** The other variables of an equation are parameters, and each solution has in
  its `Conditions` those on them it needs, as the core's `Condition`: `{b / a} if a != 0`. They
  are put as simply as found, and assumptions about the parameters decide them. An assumption
  about the sign of the unknown leaves out the solutions that don't meet it.
- **Families of solutions.** A `Solution` that is a family has its `Period` and its `Index`,
  and `At(index)` gives one of its values. `SolutionSet.Within(from, to)` lists the values in a
  range.
- **Numeric solutions.** `SolveNumerically` and `SolveComplexNumerically` give a
  `NumericSolutionSet<double>` or `NumericSolutionSet<ComplexNumber>`: the exact solutions
  evaluated and every root of a polynomial without a formula, and with a range of the real
  line, infinite limits allowed, or a rectangle of the complex plane, the values of each family
  there and the solutions of the rest, found by a scan or by Newton's method from a grid.
  `FindRoot` and `FindComplexRoot` look near a guess. They take over the root finding of
  `Epsilon` 1.3.0; the [core changelog](../Epsilon.Core/CHANGELOG.md#140---2026-11-23) has the
  replacement of each method.

### Known limitations

See [Known limitations](docs/limitations.md).

[Unreleased]: https://github.com/XBambinoX/Epsilon/compare/solving-v1.1.0...HEAD
[1.1.0]: https://github.com/XBambinoX/Epsilon/releases/tag/solving-v1.1.0
[1.0.0]: https://github.com/XBambinoX/Epsilon/releases/tag/solving-v1.0.0
