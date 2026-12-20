# Numeric integration

`Integrate(a, b)` computes a definite integral numerically: to about 10 digits by default,
usually to all 16, or it throws. It doesn't return a number for an integral that diverges.
An exact value from the antiderivative is `IntegrateExact`, see
[Exact definite integrals](exact-integration.md).
The last digit or two of the results shown here can differ on another system: the nodes of the
rules come from sinh, cosh and tanh, which C libraries round differently in the last bit.

## Definite integrals

```csharp
ExprParser.Parse("x^2").Integrate(0, 1);                          // 0.33333333333333326
ExprParser.Parse("exp(-x^2/2)/sqrt(2*pi)").Integrate(-1, 1);      // 0.6826894921370859
ExprParser.Parse("x^2").Integrate(1, 0);                          // -0.33333333333333326
```

For b < a the integral is the negative of the one from b to a. With the variable named, the
expression may have other names than x:

```csharp
ExprParser.Parse("exp(-t^2)").Integrate("t", double.NegativeInfinity, double.PositiveInfinity);   // 1.7724538509055159
```

The expression must not have other variables, which have no values to compute with; substitute
them first:

```csharp
ExprParser.Parse("a*x").Integrate("x", 0, 1);
// ArgumentException: The expression has the variable 'a' besides 'x': substitute a value for it first.
ExprParser.Parse("a*x").Substitute("a", 3).Integrate("x", 0, 1);   // 1.4999999999999998
```

## Infinite limits

```csharp
ExprParser.Parse("exp(-x)").Integrate(0, double.PositiveInfinity);                            // 0.9999999999999994
ExprParser.Parse("1/(1 + x^2)").Integrate(double.NegativeInfinity, double.PositiveInfinity);   // 3.1415926535897927
```

A finite interval may be as long. Where its integral has the weight next to an end, a piece that
doesn't converge is split not in the middle but at the geometric mean of the weight's distance
from that end and the width, here at 1e150, 1e75 and so on:

```csharp
ExprParser.Parse("exp(-x^2)").Integrate(0, 1e300);   // 0.8862269254527574
```

## Singularities

The integrand may be infinite at the limits or inside the interval, as long as the integral
converges:

```csharp
ExprParser.Parse("ln(x)/sqrt(x)").Integrate(0, 1);         // -4
ExprParser.Parse("x^(-0.9)").Integrate(0, 1);              // 10
ExprParser.Parse("(1 - x)^(-1/2)").Integrate(0, 1);        // 2
ExprParser.Parse("1/sqrt(1 - x^2)").Integrate(-1, 1);      // 3.141592653589763

ExprParser.Parse("abs(x)^(-2/3)").Integrate(-1, 8);        // 8.999999999999998
ExprParser.Parse("1/sqrt(abs(x))").Integrate(-1, 4);       // 6
ExprParser.Parse("abs(x - 0.3)^(-1/2)").Integrate(0, 1);   // 2.768765168078484
ExprParser.Parse("sin(x)/x").Integrate(-1, 1);             // 1.8921661407343664
```

The points inside are found in the expression. The interval is split at the zeros of
denominators, of the bases of fractional and negative powers and of the arguments of roots,
logarithms and abs, at the poles of tan, cot, sec and csc, and at the edges of the domains of
the inverse functions. These zeros are exact where the part that vanishes is linear, a sine or
cosine of a linear argument, or a polynomial with linear and quadratic factors, and are found
numerically otherwise. At an exact zero the integrand is shifted there symbolically: next to pi,
sin(x) is -sin(d) of the distance d, and next to sqrt(2), x^2 - 2 is 2 sqrt(2) d + d^2, with
nothing rounded:

```csharp
ExprParser.Parse("1/sqrt(abs(sin(x)))").Integrate(0, 4);     // 7.120606397869798
ExprParser.Parse("1/sqrt(abs(x^2 - 2))").Integrate(0, 2);    // 2.45216991381447
```

## Kinks, jumps and peaks

The interval is also split at kinks and jumps (abs, sign, min and max, floor, ceiling and round
of linear arguments, and where a piecewise expression changes its case), at the peaks and steps of exponentials, sech, cosh, tanh and atan,
so a normal density far from 0 is found, and where the polynomials among the parts above turn,
as the denominator of a narrow peak of a rational function does. Far out the nodes are too
sparse to land on a peak this narrow, and every value they would see is 0:

```csharp
ExprParser.Parse("abs(x)").Integrate(-1, 2);                    // 2.499999999999999
ExprParser.Parse("min(x, 1 - x)").Integrate(0, 1);             // 0.24999999999999992
ExprParser.Parse("floor(x)").Integrate(0, 3.5);                 // 4.500000000000001
ExprParser.Parse("piecewise(x^2, x < 1, 3)").Integrate(0, 2);   // 3.3333333333333353
ExprParser.Parse("piecewise(1, 0 < x < 1, 0)").Integrate(-10, 10);   // 1
ExprParser.Parse("exp(-(x - 200)^2)").Integrate(double.NegativeInfinity, double.PositiveInfinity);   // 1.772453850905513
ExprParser.Parse("sech(10*(x - 1000))^2").Integrate(double.NegativeInfinity, double.PositiveInfinity);   // 0.19999999999998613
ExprParser.Parse("1/(1 + 1e10*(x - 1000)^2)").Integrate(-1e300, 1e300);   // 3.1415926535897935E-05
```

A single point where the integrand is undefined doesn't matter, such as the integers in the
derivative of x floor(x), piecewise(floor(x), x != floor(x)):

```csharp
ExprParser.Parse("x*floor(x)").Differentiate("x").Integrate(0, 3);   // 3
```

A piece that doesn't converge, around a sharp peak, is split in two until the peak is next to
the end of a piece. The exact value of this one is 3140.306899023443:

```csharp
ExprParser.Parse("1/(sin(x)^2 + 1e-6)").Integrate(-1, 1);   // 3140.3068990234406
```

## Oscillating integrands

Towards an infinity, an integrand that oscillates through sines and cosines of linear arguments
is taken apart: its mean over a period, which doesn't oscillate, and the waves left about it,
summed over the steps where they keep their sign. So an integral that converges only because
its waves cancel has a value too:

```csharp
ExprParser.Parse("sin(x)/x").Integrate(0, double.PositiveInfinity);           // 1.5707963267948968
ExprParser.Parse("cos(x)/(1 + x^2)").Integrate(0, double.PositiveInfinity);   // 0.5778636748954608
ExprParser.Parse("sin(x)^2/x^2").Integrate(0, double.PositiveInfinity);       // 1.5707963267948963
```

It diverges where the waves don't die out, or the mean doesn't: sin(x)^2/x is 1/(2x) on average.

```csharp
ExprParser.Parse("sin(x)").Integrate(0, double.PositiveInfinity);        // InvalidOperationException
ExprParser.Parse("sin(x)^2/x").Integrate(1, double.PositiveInfinity);    // InvalidOperationException
```

The periods of the sines and cosines must be rational multiples of each other, as those of
sin(x) and cos(2x/3) are; see [Known limitations](limitations.md#numeric-integration) for the
others.

## Divergent integrals

An integral that diverges throws, at any tolerance, where a sum cut off at some point would
give a finite number:

```csharp
ExprParser.Parse("1/x").Integrate(0, 1);
// InvalidOperationException: The integral diverges at x = 0, or converges there too slowly for double precision.
ExprParser.Parse("1/x").Integrate(1, double.PositiveInfinity);
// InvalidOperationException: The integral diverges at infinity, or converges there too slowly for double precision.
ExprParser.Parse("tan(x)").Integrate(0, 2);
// InvalidOperationException: The integral diverges at x = 1.5707963267948966, or converges there too slowly for double precision.
```

A convergent integral can get the same message: x^(-0.999) on [0, 1] converges to 1000, but
most of that lies closer to 0 than the smallest double:

```csharp
ExprParser.Parse("x^(-0.999)").Integrate(0, 1);   // InvalidOperationException
```

## The tolerance

The last argument is the accuracy asked for, relative to the integral of the absolute value of
the integrand; by default 1e-10. Next to a singularity at a point that isn't a double and isn't
found exactly, such as pi as a limit, x can't come closer to it than its rounding, which limits
the accuracy to about 1e-8. Asked for more, `Integrate` says so; asked for less, it gives the
result:

```csharp
ExprParser.Parse("1/sqrt(sin(x))").Integrate(0, Math.PI);
// InvalidOperationException: The integrand is singular next to x = 3.141592653589793, at a point that isn't a double, which limits the accuracy to about 1.1E-07.
ExprParser.Parse("1/sqrt(sin(x))").Integrate(0, Math.PI, 1e-6);   // 5.2441150944578965
```

The exact value is 5.244115108584239.

## Other errors

| Call | Throws |
|---|---|
| `ExprParser.Parse("sqrt(x)").Integrate(-1, 1)` | `InvalidOperationException`: The integrand is not a real number at x = -0.5. |
| `ExprParser.Parse("sin(1/x)").Integrate(0, 1)` | `InvalidOperationException`: The integral over [0, 9.313225746154785E-10] didn't converge: ... |
| `ExprParser.Parse("x*y").Integrate(0, 1)` | `InvalidOperationException`: the expression has two variables: name the one to integrate by |
| `ExprParser.Parse("x^2").Integrate(0, 1, 0)` | `ArgumentOutOfRangeException`: The tolerance must be between 0 and 1. |

## How it works

The interval is split at the points above, and each piece is integrated by the tanh-sinh rule,
or by exp-sinh towards an infinity. Their nodes crowd towards the ends of a piece double
exponentially, so a singularity there costs only a few more of them. The nodes are measured by
their distance from an end, which is exact down to the smallest double. Where the integrand is
singular at an end, it is shifted there symbolically: next to 1, (1 - x)^(-1/2) becomes d^(-1/2)
of the distance d, where 1 - x would be 0 for every d below 1e-16. So it is on a piece far
narrower than its distance from 0, where x would be rounded to more than 2^-32 of the width: over
[1e8 - 1/2, 1e8], x - 1e8 becomes d - 1/2. The step is halved until two
estimates agree. Before that, the last term towards each end must be negligible, since a
divergent integral has terms that don't die out.

Towards an infinity where the integrand oscillates, the period next to the last of those points
is a piece like the others, and the rest is taken apart in the phase. With the arguments of the
sines and cosines written in a variable of their own, the mean over a period comes out exactly at
any x, even where x is rounded to more than the period, and exp-sinh integrates it. What is left
is split into parts that change sign every half period, every quarter, every eighth and so on:
the odd harmonics, those twice an odd number and so on. The integrals of a part over those steps
alternate and die out, and Wynn's epsilon algorithm finds their sum from a few dozen of them. The
waves far out must be negligible, or the integral diverges: summed, those of sin(x) would give 1.
