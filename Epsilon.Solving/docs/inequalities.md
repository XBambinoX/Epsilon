# Inequalities

An inequality compares two expressions with `<`, `<=`, `>`, `>=` or `!=`. `Solve` gives the
values where it holds, exactly, as intervals and points of the real line, and as families of them
where a periodic function repeats.

## Writing an inequality

`Inequality.Parse` reads two expressions with one comparison between them. A lone `=` makes an
[equation](solution-sets.md#writing-an-equation), and `Inequality.Parse` throws
`FormatException` for it. `new Inequality(left, comparison, right)` takes two expressions and a
`Comparison`. `new Inequality(condition)` takes the core's `Condition`, which is what the
conditions of a solution are:

```csharp
Inequality square = Inequality.Parse("x^2 - 1 <= 0");
Inequality line = new Inequality(ExprParser.Parse("2x + 1"), Comparison.Greater, 0);

square.Print();          // x^2 - 1 <= 0
square.ToLatex();        // x^{2} - 1 \leq 0
line.Solve().Print();    // (-1/2, inf)

Condition needs = Equation.Parse("x^2 = a").Solve("x").Solutions[0].Conditions[0];   // a >= 0
new Inequality(needs).Solve("a").Print();   // [0, inf)
```

## The solutions

`Solve()` solves for the only variable and `Solve("x")` for the one named. The `IntervalSet` it
gives lists the `Intervals` where the inequality holds, apart from one another and in ascending
order. Each interval has a `Lower` and an `Upper` end, null where it is unbounded, and says
whether each end is included:

```csharp
IntervalSet set = Inequality.Parse("x^2 - 1 > 0").Solve();
Interval right = set.Intervals[1];

set.Print();              // (-inf, -1) U (1, inf)
right.Lower.Print();      // 1
right.Upper;              // null
right.IncludesLower;      // false
```

A single point is an interval with both ends the same, and its `IsPoint` is true. Points next to
one another print in one brace:

```csharp
Inequality.Parse("x^2 <= 0").Solve().Print();           // {0}
Inequality.Parse("(x^2 - 1)^2 <= 0").Solve().Print();   // {-1, 1}
Inequality.Parse("x^2*(x - 1) >= 0").Solve().Print();   // {0} U [1, inf)
```

`IsEveryValue` says that every real value is a solution, and `IsEmpty` that none is:

```csharp
Inequality.Parse("x^2 + 1 > 0").Solve().Print();   // (-inf, inf)
Inequality.Parse("x^2 + 1 < 0").Solve().Print();   // {}
```

What isn't solved is in `Unsolved`, and printed as `...`:

```csharp
IntervalSet unknown = Inequality.Parse("x > cos(x)").Solve();

unknown.IsComplete;             // false
unknown.Unsolved[0].Print();    // x > cos(x)
unknown.Print();                // ...
```

## Polynomials and rational inequalities

The roots and the poles split the line into stretches where the sign doesn't change. The
inequality holds on some of them, and at the roots where it allows equality. A root repeated an
even number of times doesn't change the sign, and a pole is never a solution:

```csharp
Inequality.Parse("x^3 - 6x^2 + 11x - 6 >= 0").Solve().Print();   // [1, 2] U [3, inf)
Inequality.Parse("(x - 1)^2*(x + 2) > 0").Solve().Print();       // (-2, 1) U (1, inf)
Inequality.Parse("(x + 1)/(x - 2) <= 0").Solve().Print();        // [-1, 2)
Inequality.Parse("1/x < 1").Solve().Print();                     // (-inf, 0) U (1, inf)
Inequality.Parse("x^2 - 2x - 1 > 0").Solve().Print();            // (-inf, 1 - sqrt(2)) U (sqrt(2) + 1, inf)
```

The roots are those [`Solve`](polynomials.md) gives for the equation, so a polynomial without a
formula, as x^5 - x - 1, leaves the inequality unsolved. [`SolveNumerically`](numeric-solutions.md#inequalities)
gives its roots as numbers. `!=` holds everywhere but at the roots:

```csharp
Inequality.Parse("x^3 != x").Solve().Print();   // (-inf, -1) U (-1, 0) U (0, 1) U (1, inf)
```

## Functions

An inequality holds only where both sides are defined, and the ends of the domain split the line
too:

```csharp
Inequality.Parse("sqrt(x + 2) > x").Solve().Print();            // [-2, 2)
Inequality.Parse("ln(x) < 1").Solve().Print();                  // (0, e)
Inequality.Parse("exp(x) >= 2").Solve().Print();                // [ln(2), inf)
Inequality.Parse("atan(x) > 1").Solve().Print();                // (tan(1), inf)
Inequality.Parse("sqrt(x) + sqrt(x + 1) > 3").Solve().Print();  // (16/9, inf)
Inequality.Parse("x/x > 0").Solve().Print();                    // (-inf, 0) U (0, inf)
Inequality.Parse("abs(x - 1) < 2").Solve().Print();             // (-1, 3)
Inequality.Parse("abs(x) > x").Solve().Print();                 // (-inf, 0)
```

Functions that jump, as floor(x), aren't solved, and neither is an inequality whose equation
isn't, as x > cos(x).

## Periodic inequalities

An inequality in sin, cos, tan and the other periodic functions holds on a family of intervals,
one interval for every integer k. The index is printed once, at the end. The interval at k = 0
is the one whose midpoint is nearest 0:

```csharp
Inequality.Parse("sin(x) > 0").Solve().Print();       // (2 * π * k, π + 2 * π * k), k in Z
Inequality.Parse("cos(x) > 0").Solve().Print();       // (-π / 2 + 2 * π * k, π / 2 + 2 * π * k), k in Z
Inequality.Parse("sin(x) <= 1/2").Solve().Print();    // [-7 * π / 6 + 2 * π * k, π / 6 + 2 * π * k], k in Z
Inequality.Parse("tan(x) > 1").Solve().Print();       // (π / 4 + π * k, π / 2 + π * k), k in Z
Inequality.Parse("sin(x)^2 < 1/4").Solve().Print();   // (-π / 6 + π * k, π / 6 + π * k), k in Z
Inequality.Parse("cos(x) >= 1").Solve().Print();      // {2 * π * k}, k in Z
```

The ends of a family's interval have the index in them. Its `Period` is how far apart the
intervals are, its `Index` is the name of the integer, and `At` gives the interval at one
index:

```csharp
Interval family = Inequality.Parse("cos(x) > 0").Solve().Intervals[0];

family.Lower.Print();     // 2 * π * k - π / 2
family.Period.Print();    // 2 * π
family.Index;             // k
family.At(1).Print();     // (3 * π / 2, 5 * π / 2)
```

`Period` and `Index` are null for a single interval.

## The values in a range

`Within` gives the solutions in [from, to], with the intervals of each family there listed one by
one. A family with more than ten thousand intervals in the range stays a family, with bounds on
its index. An end too close to an end of the range to tell from it counts as at it, as with
[equations](functions.md#the-values-in-a-range):

```csharp
IntervalSet cosines = Inequality.Parse("cos(x) > 0").Solve();

cosines.Within(0, 10).Print();   // [0, π / 2) U (3 * π / 2, 5 * π / 2)
Inequality.Parse("sin(x) >= 0").Solve().Within(0, 2 * Math.PI).Print();   // [0, π] U {2 * π}
Inequality.Parse("sin(x) > 0").Solve().Within(0, 1e6).Print();
// (2 * π * k, π + 2 * π * k) if k >= 0 and k <= 159154, k in Z
```

## Intersections and unions

`Intersect` gives the values in both sets, and `Union` those in either. Together they solve
several inequalities in one unknown at once:

```csharp
IntervalSet small = Inequality.Parse("x^2 < 4").Solve();
IntervalSet positive = Inequality.Parse("x > 1").Solve();

small.Intersect(positive).Print();   // (1, 2)
Inequality.Parse("x < 0").Solve().Union(Inequality.Parse("x^2 <= 1").Solve()).Print();   // (-inf, 1]
```

Two families meet over a common period, and a family in a single interval is cut to it:

```csharp
IntervalSet sines = Inequality.Parse("sin(x) > 0").Solve();

sines.Intersect(cosines).Print();   // (2 * π * k, π / 2 + 2 * π * k), k in Z
sines.Union(cosines).Print();       // (-π / 2 + 2 * π * k, π + 2 * π * k), k in Z
cosines.Intersect(Inequality.Parse("x^2 < 25").Solve()).Print();
// (-5, -3 * π / 2) U (-π / 2, π / 2) U (3 * π / 2, 5)
```

Both sets must be of one unknown, or `ArgumentException` is thrown.

## Parameters

The other variables are parameters, and an inequality with parameters is solved case by case.
Each interval has the `Conditions` it holds under, and the groups of intervals with the same
conditions are separated by `;`:

```csharp
Inequality.Parse("a*x > b").Solve("x").Print();
// (b / a, inf) if a > 0; (-inf, b / a) if a < 0; (-inf, inf) if a = 0 and b < 0
Inequality.Parse("x^2 > a").Solve("x").Print();
// (-inf, -sqrt(a)) U (sqrt(a), inf) if a >= 0; (-inf, inf) if a < 0
Inequality.Parse("(x - a)*(x - b) <= 0").Solve("x").Print();   // [a, b] if a <= b; [b, a] if a > b
Inequality.Parse("exp(x) > a").Solve("x").Print();             // (ln(a), inf) if a > 0; (-inf, inf) if a <= 0
Inequality.Parse("sqrt(x) < a").Solve("x").Print();            // [0, a^2) if a >= 0
```

Unlike the solutions of an [equation](parameters.md), the cases cover every value of the
parameters. Where none of them holds there is no solution, as at a = 0 and b >= 0 for a x > b.
The conditions are the core's `Condition`:

```csharp
Interval first = Inequality.Parse("a*x > b").Solve("x").Intervals[0];

first.Print();                    // (b / a, inf) if a > 0
first.Conditions[0].Print();      // a > 0
```

A region of the plane is solved this way, one variable at a time. The condition on x is the
outer variable's range:

```csharp
Inequality.Parse("y^2 <= 1 - x^2").Solve("y").Print();
// [-sqrt(-x^2 + 1), sqrt(-x^2 + 1)] if x >= -1 and x <= 1
```

Assumptions about the parameters leave out the cases they decide:

```csharp
Inequality.Parse("a*x > b").Solve("x", Assumptions.None.AssumePositive("a")).Print();   // (b / a, inf)
Inequality.Parse("x^2 < a").Solve("x", Assumptions.None.AssumeNegative("a")).Print();   // {}
```

Where `Intersect` and `Within` meet ends that can't be ordered, as -a and 1, they split the values
into the cases that order them:

```csharp
Inequality.Parse("x > -a").Solve("x").Intersect(Inequality.Parse("x < 1").Solve("x")).Print();   // (-a, 1) if a > -1
Inequality.Parse("x >= a").Solve("x").Intersect(Inequality.Parse("x <= b").Solve("x")).Print();  // [a, b] if a <= b
Inequality.Parse("x + a > 0").Solve("x").Within(0, 1).Print();
// (-a, 1] if a <= 0 and a > -1; [0, 1] if a > 0
```

## As numbers

`SolveNumerically` gives the solutions as intervals with numbers for ends, and in a range finds
those that `Solve` doesn't. See [numeric solutions](numeric-solutions.md#inequalities):

```csharp
Inequality.Parse("x^5 - x - 1 > 0").SolveNumerically().Print();         // (1.1673039782614187, inf)
Inequality.Parse("x - cos(x) > 0").SolveNumerically(-10, 10).Print();   // (0.7390851332151607, 10]
```

## Text and LaTeX

`Print` gives the set as text, as in the examples above, and `ToLatex` gives it in LaTeX:

```csharp
Inequality.Parse("x^2 - 1 > 0").Solve().ToLatex();   // \left(-\infty, -1\right) \cup \left(1, \infty\right)
Inequality.Parse("x^2 + 1 < 0").Solve().ToLatex();   // \emptyset
```
