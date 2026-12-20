# Differentiation

```csharp
Expr Differentiate(string variable)
Expr Differentiate()   // for an expression with at most one variable
```

`Differentiate` returns the symbolic derivative, already [simplified](simplification.md)
in the default Generic mode:

```csharp
ExprParser.Parse("sin(x^2)").Differentiate("x").Print();     // 2x * cos(x^2)
ExprParser.Parse("x/(x + 1)").Differentiate("x").Print();    // 1 / (x + 1)^2
ExprParser.Parse("x^x").Differentiate("x").Print();          // x^x * (ln(x) + 1)
```

## Partial and higher derivatives

With several variables, the others are treated as constants. Chain calls for higher and
mixed derivatives:

```csharp
Expr f = ExprParser.Parse("x^2*y^3");

f.Differentiate("x").Differentiate("y").Print();                // 6x * y^2
ExprParser.Parse("x^4").Differentiate("x").Differentiate("x").Print();   // 12x^2
```

The derivative with respect to a variable the expression doesn't contain is exactly `0`.

## Without a variable name

`Differentiate()` uses the expression's only variable, returns `0` for a constant
expression, and throws for two or more variables:

```csharp
ExprParser.Parse("x^3").Differentiate().Print();   // 3x^2
ExprParser.Parse("2pi").Differentiate().Print();   // 0
ExprParser.Parse("x*y").Differentiate();
// InvalidOperationException: Expected exactly 1 variable, found 2: [x, y]. Use the
// explicit-variable overload for multivariable expressions.
```

## Supported functions

| Function | Derivative |
|---|---|
| `x^n`, `a^x`, `u^v` | power rule, exponential rule, and the general rule for `u^v` |
| `exp`, `ln`, `log(x, b)` | `exp(x)`, `1 / x`, `1 / (ln(b) * x)` |
| `sqrt`, `nthroot(x, n)` | `1 / (2sqrt(x))`, `1 / (n * nthroot(x, n)^(n-1))` for constant `n` |
| `sin cos tan cot sec csc` | the usual formulas, e.g. `tan → 1 / cos(x)^2` |
| `asin acos atan` | e.g. `atan → 1 / (x^2 + 1)` |
| all hyperbolic functions and their inverses | e.g. `sinh → cosh(x)` |
| `abs` | `x / abs(x)` — undefined at 0, like the true derivative |
| `floor`, `ceiling`, `round`, `sign` | 0, undefined at the jumps |
| `min`, `max`, `piecewise` | by cases, undefined where two of them meet |

```csharp
ExprParser.Parse("sqrt(x)").Differentiate("x").Print();        // 1 / (2sqrt(x))
ExprParser.Parse("log(x, 2)").Differentiate("x").Print();      // 1 / (ln(2) * x)
ExprParser.Parse("nthroot(x, 3)").Differentiate("x").Print();  // 1 / (3nthroot(x, 3)^2)
ExprParser.Parse("sign(x)").Differentiate("x").Print();        // piecewise(0, x != 0)
ExprParser.Parse("max(x^2, 1)").Differentiate("x").Print();    // piecewise(2x, x^2 > 1, 0, x^2 < 1)
ExprParser.Parse("piecewise(x^2, x < 0, x)").Differentiate("x").Print();
                                                               // piecewise(2x, x < 0, 1, x > 0)
```

Two gaps are listed in [limitations](limitations.md#differentiation).

## Example: a tangent line

The tangent to `f` at `a` is `f(a) + f'(a)(x - a)`:

```csharp
Expr f = ExprParser.Parse("x^2", "x");
Expr df = f.Differentiate("x");

double a = 3;
Expr tangent = f.Evaluate(a) + df.Evaluate(a) * (new Variable("x") - a);
tangent.Simplify().Print();   // 6 * (x - 3) + 9
tangent.Evaluate(4);          // 15
```

`Simplify` doesn't multiply out brackets, so the result stays in point-slope form.
[`Expand`](simplification.md#expanding) does:

```csharp
tangent.Expand().Print();   // 6x - 9
```
