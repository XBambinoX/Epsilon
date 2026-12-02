# API reference

Every public type and member of the `Epsilon.Solving` package, version 1.1.0.
All types are in the namespace `Epsilon.Solving`. Each entry has a one-line description; the
[guides](README.md) explain the details, and your IDE shows the full XML documentation for every
member.

A test (`SolvingApiReferenceDocTests`) checks that every public type and member is listed
here.

**Contents:**
[Equations](#equations) -
[Exact solutions](#exact-solutions) -
[Numeric solutions](#numeric-solutions) -
[Inequalities](#inequalities)

The conditions on solutions are the core's `Condition`, with `Left`, `Comparison` and `Right`,
and `Comparison` its enum: `Equal`, `NotEqual`, `Less`, `LessOrEqual`, `Greater`,
`GreaterOrEqual`. The overloads without a variable solve for the only variable of the equation
or inequality (x for one without any), and throw `InvalidOperationException` for more than one.

---

## Equations

### `Equation` (sealed class)

An equation, left = right, to solve for one of its variables.

| Member | Description |
|---|---|
| `Equation(Expr left, Expr right)` | The equation left = right. |
| `Expr Left` | The left side. |
| `Expr Right` | The right side. |
| `static Equation Parse(string input, params string[] variableNames)` | Two expressions in the syntax of `ExprParser.Parse` with `=` between them. Throws `FormatException` without `=`, with two, or for a malformed side, with positions counted from the start of the whole input. |
| `SolutionSet Solve()` / `Solve(string variable, Assumptions? assumptions = null)` | The real solutions, exact. The other variables are parameters; an assumption about the sign of the unknown leaves out the solutions that don't meet it. |
| `SolutionSet SolveComplex()` / `SolveComplex(string variable)` | The complex solutions, exact, of polynomial and rational equations; other functions of the unknown are left unsolved. |
| `NumericSolutionSet<double> SolveNumerically()` / `SolveNumerically(string variable, Assumptions? assumptions = null)` | The real solutions as numbers: the exact ones evaluated, and every real root of a polynomial without a formula. Families stay unsolved. |
| `NumericSolutionSet<double> SolveNumerically(double from, double to)` / `SolveNumerically(string variable, double from, double to, Assumptions? assumptions = null)` | The real solutions in [from, to], the limits possibly infinite: those above, the values of each family there, and the solutions of the rest, found by a scan. Throws `ArgumentException` for a NaN limit or from not below to. |
| `double? FindRoot(double near)` / `FindRoot(string variable, double near)` | A real solution by Newton's method from the guess, or null where it doesn't converge. |
| `NumericSolutionSet<ComplexNumber> SolveComplexNumerically()` / `SolveComplexNumerically(string variable)` | The complex solutions as numbers: the exact ones evaluated, and every root of a polynomial without a formula. |
| `NumericSolutionSet<ComplexNumber> SolveComplexNumerically(ComplexNumber from, ComplexNumber to)` / `SolveComplexNumerically(string variable, ComplexNumber from, ComplexNumber to)` | The complex solutions in the rectangle with the lower left and upper right corners given, those of the rest found by Newton's method from a grid. Throws `ArgumentException` for a corner that isn't finite or out of order. |
| `ComplexNumber? FindComplexRoot(ComplexNumber near)` / `FindComplexRoot(string variable, ComplexNumber near)` | A complex solution by Newton's method from the guess, or null. |
| `string Print()` | The equation as text: `sin(x) = 1 / 2`. |
| `string ToLatex()` | The equation in LaTeX. |

The numeric methods throw `InvalidOperationException` for an equation with a variable other than
the unknown.

## Exact solutions

### `SolutionSet` (sealed class)

The solutions of an equation in one unknown: exact values and families of them, each with the
conditions it holds under, or every value; and the parts that weren't solved.

| Member | Description |
|---|---|
| `string Variable` | The unknown. |
| `IReadOnlyList<Solution> Solutions` | The solutions, each once: numbers in ascending order (complex ones by the real part, then the imaginary part, families by their value at index 0), others in the order found. |
| `bool IsEveryValue` | Whether every value of the unknown is a solution where the equation is defined; `Solutions` is empty then. |
| `IReadOnlyList<Condition> Conditions` | With `IsEveryValue`, where every value is a solution: `x != 0` for x/x = 1, `a = b` for a = b. Empty otherwise. |
| `IReadOnlyList<Expr> Unsolved` | The expressions that must be 0 for the solutions not found; empty if every solution is listed. |
| `bool IsComplete` | Whether nothing is `Unsolved`. |
| `bool IsEmpty` | Whether the equation is known to have no solution. |
| `SolutionSet Within(Expr from, Expr to)` | The solutions in [from, to], the values of each family there one by one; more than ten thousand stay a family with bounds on its index. Throws `ArgumentException` for an end that isn't a finite number or from not below to, `InvalidOperationException` for complex solutions. |
| `string Print()` | `{2, 3}`, `{-b / a} if a != 0`, `{}`, `(-inf, inf)` (`C` over the complex numbers), `{1, ...}`, `{π * k | k in Z, k != 0}`. |
| `string ToLatex()` | The set in LaTeX, `\emptyset` for no solution. |

### `Solution` (sealed class)

One solution, an exact value or a family of them, and the conditions it holds under.

| Member | Description |
|---|---|
| `Expr Value` | The value, with the parameters and, for a family, the index in it: `2 * π * k + π / 6`. |
| `Expr? Period` | For a family, the distance between its values: `2 * π`, positive where it is a number. Null for a single value. |
| `string? Index` | For a family, the name of the integer in `Value`: `k`. Null for a single value. |
| `IReadOnlyList<Condition> Conditions` | What the value needs to be a solution, on the parameters and the index; empty if it always is. |
| `Solution? At(int index)` | A family's value at one index, with the conditions left on the parameters; null where the conditions on the index leave it out. A single value is itself. |
| `string Print()` | The value, a family's start first, and its conditions after `if`: `π / 6 + 2 * π * k`, `-b / a if a != 0`. |
| `string ToLatex()` | The same in LaTeX. |

## Numeric solutions

### `NumericSolutionSet<T>` (sealed class)

The solutions of an equation in one unknown as numbers: `double` over the real numbers,
`ComplexNumber` over the complex ones.

| Member | Description |
|---|---|
| `string Variable` | The unknown. |
| `IReadOnlyList<T> Values` | The solutions, each once, in ascending order (complex ones by the real part, then the imaginary part), to about full double precision. |
| `bool IsEveryValue` | Whether every value of the unknown is a solution where the equation is defined. |
| `IReadOnlyList<Condition> Conditions` | With `IsEveryValue`, where every value is a solution. |
| `IReadOnlyList<Expr> Unsolved` | The expressions that must be 0 for the solutions not found. |
| `bool IsComplete` | Whether nothing is `Unsolved`. |
| `bool IsEmpty` | Whether the equation is known to have no solution. |
| `string Print()` | `{1.1673039782614187}`, `{}`, `(-inf, inf)` (`C` over the complex numbers), `{...}`. |

## Inequalities

### `Inequality` (sealed class)

An inequality, left < right and the like, to solve for one of its variables.

| Member | Description |
|---|---|
| `Inequality(Expr left, Comparison comparison, Expr right)` | The inequality left comparison right: `Less`, `LessOrEqual`, `Greater`, `GreaterOrEqual` or `NotEqual`. Throws `ArgumentException` for `Equal`, an `Equation`. |
| `Inequality(Condition condition)` | The inequality a condition states, as one on the parameters of a solution. Throws `ArgumentException` for an equality. |
| `Expr Left` | The left side. |
| `Comparison Comparison` | How the sides compare. |
| `Expr Right` | The right side. |
| `static Inequality Parse(string input, params string[] variableNames)` | Two expressions in the syntax of `ExprParser.Parse` with `<`, `<=`, `>`, `>=` or `!=` between them. Throws `FormatException` without a comparison, with two, with `=` alone, or for a malformed side, with positions counted from the start of the whole input. |
| `IntervalSet Solve()` / `Solve(string variable, Assumptions? assumptions = null)` | The real solutions, exact, as intervals and points. The other variables are parameters, the solutions given in the cases they make: `(b / a, inf) if a > 0; (-inf, b / a) if a < 0; (-inf, inf) if a = 0 and b < 0` for a x > b, `(-sqrt(a), sqrt(a)) if a >= 0` for x^2 < a. An assumption about the sign of the unknown leaves out the values that don't meet it. |
| `NumericIntervalSet SolveNumerically()` / `SolveNumerically(string variable, Assumptions? assumptions = null)` | The real solutions as intervals with numbers for ends: the exact ones evaluated, and those whose ends are roots of a polynomial without a formula, `(1.1673039782614187, inf)` for x^5 - x - 1 > 0. A family of intervals leaves the inequality unsolved. Throws `InvalidOperationException` for a variable other than the unknown. |
| `NumericIntervalSet SolveNumerically(double from, double to)` / `SolveNumerically(string variable, double from, double to, Assumptions? assumptions = null)` | The real solutions in [from, to], the limits possibly infinite: those above, the intervals of each family there one by one, and where the ends are roots of the rest, those found by a scan, `(0.7390851332151607, 10]` for x - cos(x) > 0 in [-10, 10]. A family with more than a million intervals in the range leaves the inequality unsolved. Throws `ArgumentException` for a NaN limit or from not below to. |
| `string Print()` | The inequality as text: `x^2 - 1 <= 0`. |
| `string ToLatex()` | The inequality in LaTeX. |

### `IntervalSet` (sealed class)

The solutions of an inequality in one unknown: intervals and single points, and families of them
that repeat with a period, each with the conditions it holds under; and the parts that weren't solved.

| Member | Description |
|---|---|
| `string Variable` | The unknown. |
| `IReadOnlyList<Interval> Intervals` | The intervals and points, apart from one another and in ascending order where their ends can be ordered; the families after the single ones. |
| `IReadOnlyList<Condition> Unsolved` | The inequalities in the unknown whose solutions weren't found; empty if every solution is listed. The solutions not listed are among theirs: after `Intersect`, those of each set's own and the bounds of the parts whose ends couldn't be ordered, not even in cases, a family's as one periodic condition, `cos(x) > 0`. |
| `bool IsComplete` | Whether nothing is `Unsolved`. |
| `bool IsEmpty` | Whether the inequality is known to have no solution. |
| `bool IsEveryValue` | Whether every real value is a solution: the one interval (-inf, inf), possibly with conditions on the parameters. |
| `IntervalSet Intersect(IntervalSet other, Assumptions? assumptions = null)` | The values in both, under the conditions of both: `(1, 2)` for x^2 < 4 and x > 1; none where the conditions can't hold together. A family in a single interval is the intervals wholly in it, listed where the interval is bounded, and the parts across its ends; two families meet over a common period. Ends that can't be ordered, as -a and 1, split the values into the cases that order them: `(-a, 1) if a > -1` for x > -a and x < 1, `[a, b] if a <= b` for x >= a and x <= b, which is {a} at a = b. Where those aren't found, as for a family and an end with a parameter, the part between them is left unsolved, its bounds in `Unsolved`. The assumptions order the ends and decide the conditions. Throws `ArgumentException` for a set of another unknown. |
| `IntervalSet Union(IntervalSet other, Assumptions? assumptions = null)` | The values in either: intervals that overlap or touch as one, `(-inf, 1]` for x < 0 and x^2 <= 1, families too, over a common period; those with different conditions, or with ends that can't be ordered, listed apart. Throws `ArgumentException` for a set of another unknown. |
| `IntervalSet Within(Expr from, Expr to)` | The solutions in [from, to], the intervals of each family there listed one by one, `[0, π / 2) U (3 * π / 2, 5 * π / 2)` for cos(x) > 0 in [0, 10], and with more than 10000 of them the family with bounds on its index. An end too close to one of the range to tell from it counts as at it: 2 * π is in [0, 2 * Math.PI]. The assumptions the set was found under order the ends; ends that can't be ordered split the values into cases, as with `Intersect`: `(-a, 1] if a <= 0 and a > -1; [0, 1] if a > 0` for x + a > 0 in [0, 1]. Throws `ArgumentException` for an end that isn't a finite real number or a lower end not below the upper one. |
| `string Print()` | `(-inf, -1) U (1, inf)`, `{0} U [1, inf)`, `{-1, 0, 1}`, `{}`, `...`; conditions shared by intervals next to one another once after them, other groups after `;`; the index of families once at the end: `(-π / 2 + 2 * π * k, π / 2 + 2 * π * k), k in Z`. |
| `string ToLatex()` | The set in LaTeX, `\emptyset` for no solution. |

### `Interval` (sealed class)

An interval of the real line, its ends included or not, possibly unbounded, or a single point; or
a family of them that repeats with a period, as (-π / 2 + 2 * π * k, π / 2 + 2 * π * k) for every
integer k; and the conditions it holds under.

| Member | Description |
|---|---|
| `Expr? Lower` | The lower end; null where the interval is unbounded below. For a family, with `Index` in it. |
| `Expr? Upper` | The upper end; null where the interval is unbounded above. For a family, with `Index` in it. |
| `bool IncludesLower` | Whether the lower end belongs to the interval; false where it is unbounded. |
| `bool IncludesUpper` | Whether the upper end belongs to the interval; false where it is unbounded. |
| `bool IsPoint` | Whether the interval is a single point: `Lower` and `Upper` the same value, both included; `{2 * π * k}` for cos(x) >= 1. |
| `Expr? Period` | For a family, how far apart its intervals are: `2 * π`. Null for a single interval. |
| `string? Index` | For a family, the variable in its ends that takes every integer value. Null for a single interval. |
| `IReadOnlyList<Condition> Conditions` | What the interval needs to be a solution, on the parameters; empty if it always is. For a family, also bounds on its index: `k >= 1`. |
| `Interval? At(int index)` | The interval of a family at one value of its index, null where the bounds on the index leave it out; a single interval is itself. |
| `string Print()` | `[1, inf)`, `(-inf, 2)`, `{0}`, `(b, inf) if a > 0`. |
| `string ToLatex()` | The same in LaTeX. |

### `NumericIntervalSet` (sealed class)

The solutions of an inequality in one unknown as intervals and points with numbers for ends.

| Member | Description |
|---|---|
| `string Variable` | The unknown. |
| `IReadOnlyList<NumericInterval> Intervals` | The intervals and points, apart from one another, in ascending order. |
| `IReadOnlyList<Condition> Unsolved` | The inequalities in the unknown whose solutions weren't found; empty if every solution is listed. The solutions not listed are among theirs. |
| `bool IsComplete` | Whether nothing is `Unsolved`. |
| `bool IsEmpty` | Whether the inequality is known to have no solution. |
| `bool IsEveryValue` | Whether every real value is a solution: the one interval (-inf, inf). |
| `bool Contains(double value)` | Whether the value is in one of the intervals. |
| `string Print()` | `(-inf, 1.1673039782614187)`, `[0, 0.7390851332151607) U (2, inf)`, `{-1, 0, 1}` for points next to one another, `{}`, `...`. |

### `NumericInterval` (sealed class)

An interval of the real line with numbers for ends, included or not, possibly unbounded, or a
single point.

| Member | Description |
|---|---|
| `double Lower` | The lower end; `double.NegativeInfinity` where the interval is unbounded below. |
| `double Upper` | The upper end; `double.PositiveInfinity` where the interval is unbounded above. |
| `bool IncludesLower` | Whether the lower end belongs to the interval; false where it is unbounded. |
| `bool IncludesUpper` | Whether the upper end belongs to the interval; false where it is unbounded. |
| `bool IsPoint` | Whether the interval is a single point, `Lower` and `Upper` the same number. |
| `bool Contains(double value)` | Whether the value is in the interval. |
| `string Print()` | `[0, 1.4142135623730951)`, `(-inf, 2]`, `{1}`. |
