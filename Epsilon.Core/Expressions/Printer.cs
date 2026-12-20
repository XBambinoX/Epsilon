namespace Epsilon.Core;

/// <summary>Formats expressions as readable plain-text math.</summary>
public static class Printer
{
    /// <summary>
    /// Formats the expression compactly, with terms by descending degree and minimal parentheses,
    /// e.g. <c>3x^2 - 4x + 1</c> or <c>x^2 / 2 + sin(x)</c>. The output can be
    /// parsed back by <see cref="ExprParser.Parse"/>. <see cref="object.ToString"/> instead shows the
    /// tree with every operation parenthesized, which is useful for debugging.
    /// </summary>
    public static string Print(this Expr expr) => PrintInternal(expr, 0);

    private const int NegatePrecedence = 3;

    private static int Precedence(Expr expr) => expr switch
    {
        Add or Subtract => 1,
        Multiply or Divide => 2,
        Negate => 3,
        Power => 4,

        // A constant prints as it would parse: "1/2" is really a division and "-2" a
        // negation, so they need the same parentheses, e.g. x ^ (1/2) and (-2) ^ x.
        Constant c when !c.Value.IsInteger => 2,
        Constant c when c.Value.Sign < 0 => 3,

        _ => 5
    };

    private static string PrintInternal(Expr expr, int parentPrecedence)
    {
        int myPrecedence = Precedence(expr);

        string result = expr switch
        {
            Constant c => c.Value.ToString(),
            Variable v => v.Name,
            Pi => "π",
            EulerNumber => "e",
            ImaginaryUnit => "i",

            Negate(var a) =>
                $"-{PrintInternal(a, 2)}",

            // The whole Add/Subtract chain at once, in display order: x^2 + 2x + 1.
            Add or Subtract =>
                SumTerms.Join(SumTerms.InDisplayOrder(expr), term => PrintInternal(term, myPrecedence)),

            Multiply(var l, var r) =>
                PrintMultiply(l, r),

            Divide(var n, var d) =>
                $"{PrintInternal(n, myPrecedence)} / {PrintInternal(d, myPrecedence + 1)}",

            // The exponent is parsed as a unary expression, so a leading minus needs no
            // parentheses there (x ^ -1), but anything looser than negation does (x ^ (1/2)).
            Power(var b, var e) =>
                $"{PrintInternal(b, myPrecedence + 1)}^{PrintInternal(e, NegatePrecedence)}",

            Sin(var a) => $"sin({PrintInternal(a, 0)})",
            Cos(var a) => $"cos({PrintInternal(a, 0)})",
            Tan(var a) => $"tan({PrintInternal(a, 0)})",
            Cot(var a) => $"cot({PrintInternal(a, 0)})",
            Sec(var a) => $"sec({PrintInternal(a, 0)})",
            Csc(var a) => $"csc({PrintInternal(a, 0)})",

            Asin(var a) => $"asin({PrintInternal(a, 0)})",
            Acos(var a) => $"acos({PrintInternal(a, 0)})",
            Atan(var a) => $"atan({PrintInternal(a, 0)})",

            Sinh(var a) => $"sinh({PrintInternal(a, 0)})",
            Cosh(var a) => $"cosh({PrintInternal(a, 0)})",
            Tanh(var a) => $"tanh({PrintInternal(a, 0)})",

            Asinh(var a) => $"asinh({PrintInternal(a, 0)})",
            Acosh(var a) => $"acosh({PrintInternal(a, 0)})",
            Atanh(var a) => $"atanh({PrintInternal(a, 0)})",

            Coth(var a) => $"coth({PrintInternal(a, 0)})",
            Sech(var a) => $"sech({PrintInternal(a, 0)})",
            Csch(var a) => $"csch({PrintInternal(a, 0)})",

            Exp(var a) => $"exp({PrintInternal(a, 0)})",
            Ln(var a) => $"ln({PrintInternal(a, 0)})",
            Sqrt(var a) => $"sqrt({PrintInternal(a, 0)})",

            NthRoot(var a, var n) =>
                $"nthroot({PrintInternal(a, 0)}, {PrintInternal(n, 0)})",

            Abs(var a) => $"abs({PrintInternal(a, 0)})",
            Sign(var a) => $"sign({PrintInternal(a, 0)})",
            Floor(var a) => $"floor({PrintInternal(a, 0)})",
            Ceiling(var a) => $"ceiling({PrintInternal(a, 0)})",
            Round(var a) => $"round({PrintInternal(a, 0)})",

            Min(var l, var r) =>
                $"min({PrintInternal(l, 0)}, {PrintInternal(r, 0)})",

            Max(var l, var r) =>
                $"max({PrintInternal(l, 0)}, {PrintInternal(r, 0)})",

            Piecewise piecewise => piecewise.Text(part => PrintInternal(part, 0)),

            _ => expr.ToString() ?? string.Empty
        };

        return myPrecedence < parentPrecedence
            ? $"({result})"
            : result;
    }

    private static string PrintMultiply(Expr left, Expr right)
    {
        var factors = new List<Expr>();
        FlattenMultiply(left, factors);
        FlattenMultiply(right, factors);
        factors = SumTerms.FactorsInDisplayOrder(factors);

        Constant? constant = null;
        int constantCount = 0;
        var rest = new List<Expr>(factors.Count);

        foreach (var factor in factors)
        {
            if (factor is Constant c)
            {
                constant ??= c;
                constantCount++;
            }
            else
            {
                rest.Add(factor);
            }
        }

        // A fractional coefficient is written as a division, the form Simplify gives c * pi:
        // x / 2, -3ln(y) / 4, (x + 1) / 2, so that pi / 4 prints one way whichever tree it is.
        if (constantCount == 1 && rest.Count > 0 && !constant!.Value.IsInteger)
            return $"{PrintScaled(new Rational(constant.Value.Numerator), rest)} / {constant.Value.Denominator}";

        // An integer coefficient is written next to the first factor (2x, -3x^2, 2cos(x) * y);
        // everything else keeps an explicit " * ". Juxtaposing two non-constant factors could
        // re-tokenize into something else: a * sinh(x) would print as "asinh(x)", and variables
        // c, o, s as "cos". A 0 kept in front of a factor (0 * ln(x) in Strict mode) stays apart
        // too: "0x" would look like a hexadecimal number.
        bool canUseImplicit = constantCount <= 1 &&
                              constant?.Value.IsZero != true &&
                              rest.Count > 0 &&
                              CanBeImplicitFactor(rest[0]);

        return canUseImplicit
            ? PrintScaled(constant?.Value ?? Rational.One, rest)
            : string.Join(" * ", factors.Select(f => PrintInternal(f, 3)));
    }

    // An integer coefficient times the factors: 2x * y, -sin(x), 3 * 2^x, -(x + 1) * y.
    private static string PrintScaled(Rational coefficient, List<Expr> factors)
    {
        string sign = coefficient.Sign < 0 ? "-" : "";
        var absCoefficient = coefficient.Abs();
        Expr head = factors[0];

        string first = CanBeImplicitFactor(head)
            ? $"{(absCoefficient.IsOne ? "" : absCoefficient.ToString())}{PrintInternal(head, Precedence(head))}"
            : absCoefficient.IsOne ? PrintInternal(head, 3) : $"{absCoefficient} * {PrintInternal(head, 3)}";

        return sign + string.Join(" * ", factors.Skip(1).Select(f => PrintInternal(f, 3)).Prepend(first));
    }

    private static void FlattenMultiply(Expr expr, List<Expr> factors)
    {
        if (expr is Multiply(var l, var r))
        {
            FlattenMultiply(l, factors);
            FlattenMultiply(r, factors);
        }
        else
        {
            factors.Add(expr);
        }
    }

    private static bool CanBeImplicitFactor(Expr expr) => expr switch
    {
        Variable => true,

        // 3x^2, 3sin(x)^2, 3(x + 1)^2 - but not 3 * 2^x, which would read as 32^x.
        Power(Constant b, _) when b.Value.IsInteger && b.Value.Sign >= 0 => false,
        Power => true,

        Sin or Cos or Tan or Cot or Sec or Csc
            or Asin or Acos or Atan
            or Sinh or Cosh or Tanh
            or Asinh or Acosh or Atanh
            or Coth or Sech or Csch
            or Exp or Ln or Sqrt or NthRoot
            or Abs or Sign or Floor or Ceiling or Round
            or Min or Max or Piecewise => true,

        _ => false
    };
}