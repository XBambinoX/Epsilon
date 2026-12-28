using Epsilon.Core;

namespace Epsilon.Calculus;

internal sealed partial class IntegrationTable(string variable, int depth, int parts, Dictionary<(string, int, bool, Expr), int> tried)
{
    private readonly Variable _x = new(variable);

    public static Expr? Antiderivative(Expr simplified, string variable) =>
        new IntegrationTable(variable, 0, 0, []).Integrate(simplified)?.Simplify() is { } integral ? FoldNegations(integral) : null;

    public static Expr FoldNegations(Expr e) => e switch
    {
        Negate { Argument: Divide { Numerator: Constant c } quotient } => new Divide(new Constant(-c.Value), FoldNegations(quotient.Denominator)),
        _ when e.Children.Length > 0 => e.WithChildren([.. e.Children.Select(FoldNegations)]),
        _ => e,
    };

    // An integrand that comes back within its own integral, as x^2 abs(x + 2) by parts does once
    // expanded, or that already failed with as many steps by parts left, isn't tried again.
    private Expr? Integrate(Expr f, bool expand = true)
    {
        if (!f.DependsOn(variable))
            return f * _x;

        var key = (variable, depth, expand, f);
        if (tried.TryGetValue(key, out int before) && before <= parts)
            return null;

        tried[key] = parts;
        Expr? integral = Found(f, expand);
        if (integral is not null)
            tried.Remove(key);
        return integral;
    }

    private Expr? Found(Expr f, bool expand)
    {
        Expr? result = f switch
        {
            Variable => new Power(f, 2) / 2,
            Add add => Integrate(add.Left, expand) is { } left && Integrate(add.Right, expand) is { } right ? left + right : null,
            Subtract difference => Integrate(difference.Left, expand) is { } left && Integrate(difference.Right, expand) is { } right
                ? left - right : null,
            Negate negate => Integrate(negate.Argument, expand) is { } g ? -g : null,
            Multiply product when !product.Left.DependsOn(variable) => Integrate(product.Right, expand) is { } g ? product.Left * g : null,
            Multiply product when !product.Right.DependsOn(variable) => Integrate(product.Left, expand) is { } g ? g * product.Right : null,
            Multiply product => Product(product.Left, product.Right) ?? Product(product.Right, product.Left),
            Divide quotient when !quotient.Denominator.DependsOn(variable) =>
                Integrate(quotient.Numerator, expand) is { } g ? g / quotient.Denominator : null,
            Divide { Denominator: Multiply { Left: var factor } denominator } quotient when !factor.DependsOn(variable) =>
                Integrate(quotient.Numerator / denominator.Right, expand) is { } g ? g / factor : null,
            Divide { Denominator: Multiply { Right: var factor } denominator } quotient when !factor.DependsOn(variable) =>
                Integrate(quotient.Numerator / denominator.Left, expand) is { } g ? g / factor : null,
            Divide { Numerator: Multiply { Left: var factor and not Constant } numerator } quotient when !factor.DependsOn(variable) =>
                Integrate(numerator.Right / quotient.Denominator, expand) is { } g ? factor * g : null,
            Divide { Numerator: Multiply { Right: var factor and not Constant } numerator } quotient when !factor.DependsOn(variable) =>
                Integrate(numerator.Left / quotient.Denominator, expand) is { } g ? g * factor : null,
            Divide quotient when PowerOfRatio(quotient) is { } power => Integrate(power, expand),
            Divide quotient when OverSinusoid(quotient.Numerator, quotient.Denominator) is { } g => g,
            Divide quotient when !quotient.Numerator.DependsOn(variable) =>
                PowerOf(quotient.Denominator, -1) is { } g ? quotient.Numerator * g : null,
            Divide quotient => Quotient(quotient.Numerator, quotient.Denominator),
            Power power => PowerOf(power.Base, power.Exponent),
            Sqrt root => PowerOf(root.Argument, new Rational(1, 2)),
            NthRoot root => RootPower(root, 1),
            Ln { Argument: Abs abs } when Slope(abs.Argument) is { } a => (abs.Argument * new Ln(abs) - abs.Argument) / a,
            Min min => Integrate((min.Left + min.Right - new Abs(min.Left - min.Right)) / 2, expand),
            Max max => Integrate((max.Left + max.Right + new Abs(max.Left - max.Right)) / 2, expand),
            UnaryExpr function when Slope(function.Argument) is { } a => Elementary(function) is { } g ? Over(g, a) : null,
            _ => null,
        };

        result ??= ByQuadratic(f);
        result ??= ExponentialProduct(f);
        result ??= PartialFractions(f, overRoots: false);
        result ??= BySubstitution(f);
        result ??= ByBioche(f);
        result ??= ByTrigonometricSubstitution(f);
        result ??= PartialFractions(f, overRoots: true);
        if (result is null && expand && f.Expand() is var expanded && !expanded.Equals(f))
            result = Integrate(expanded, expand: false);

        return result ?? ByExponential(f) ?? ByParts(f) ?? ByLinearizing(f);
    }

    private static Expr? Elementary(UnaryExpr function)
    {
        Expr u = function.Argument;
        return function switch
        {
            Exp => new Exp(u),
            Ln => u * new Ln(u) - u,
            Sin => -new Cos(u),
            Cos => new Sin(u),
            Tan => -new Ln(new Abs(new Cos(u))),
            Cot => new Ln(new Abs(new Sin(u))),
            Sec => new Ln(new Abs(new Sec(u) + new Tan(u))),
            Csc => -new Ln(new Abs(new Csc(u) + new Cot(u))),
            Sinh => new Cosh(u),
            Cosh => new Sinh(u),
            Tanh => new Ln(new Cosh(u)),
            Coth => new Ln(new Abs(new Sinh(u))),
            Sech => new Atan(new Sinh(u)),
            Csch => new Ln(new Abs(new Tanh(u / 2))),
            Asin => u * new Asin(u) + new Sqrt(1 - new Power(u, 2)),
            Acos => u * new Acos(u) - new Sqrt(1 - new Power(u, 2)),
            Atan => u * new Atan(u) - new Ln(1 + new Power(u, 2)) / 2,
            Asinh => u * new Asinh(u) - new Sqrt(new Power(u, 2) + 1),
            Acosh => u * new Acosh(u) - new Sqrt(new Power(u, 2) - 1),
            Atanh => u * new Atanh(u) + new Ln(1 - new Power(u, 2)) / 2,
            Abs => u * new Abs(u) / 2,
            Sign => new Abs(u),
            Floor => Steps(u, new Floor(u), 1),
            Ceiling => Steps(u, new Ceiling(u), -1),
            Round => Steps(u + new Rational(1, 2), new Round(u), 1),
            _ => null,
        };
    }

    // v n - n(n + 1)/2 for n = floor(v) is continuous: at an integer k both sides are k(k - 1)/2.
    // For n = ceiling(v) it is v n - n(n - 1)/2, and round(u) is floor(u + 1/2) but at the
    // halves, where the sides agree whichever way the tie goes.
    private static Expr Steps(Expr v, Expr n, int k) => v * n - n * (n + k) / 2;

    private Expr? PowerOf(Expr b, Expr e)
    {
        if (!b.DependsOn(variable))
            return Slope(e) is { } a ? new Power(b, e) / ((b is EulerNumber ? 1 : new Ln(b)) * a) : null;
        if (e.DependsOn(variable))
            return null;

        if (Slope(b) is { } slope)
        {
            if (Is(e, -1))
                return new Ln(new Abs(b)) / slope;

            Expr raised = (e + 1).Simplify();
            return raised.GetVariables().Count == 0 && raised.Evaluate() < 0
                ? 1 / (raised * slope * new Power(b, (-raised).Simplify()))
                : new Power(b, raised) / (raised * slope);
        }

        return b switch
        {
            Sqrt root => PowerOf(root.Argument, e / 2),
            NthRoot root => RootPower(root, e),
            Exp exp => Integrate(new Exp((exp.Argument * e).Simplify())),
            Power inner when e.Simplify() is Constant { Value.IsInteger: true } && !inner.Exponent.DependsOn(variable) =>
                PowerOf(inner.Base, (inner.Exponent * e).Simplify()),
            UnaryExpr function when e.Simplify() is Constant { Value: var n } && Slope(function.Argument) is { } a =>
                TrigonometricPower(function, n, a),
            _ when QuadraticIntegrals.Of(b, variable) is { } q =>
                Is(e, new Rational(1, 2)) ? q.Sqrt()
                : Is(e, new Rational(-1, 2)) ? q.InverseSqrt()
                : e.Simplify() is Constant { Value: { IsInteger: true, Sign: < 0 } n } && n >= -RationalPolynomial.MaxDegree
                    && (n == -1 ? !HasRationalRoots(b) : RationalPolynomial.Of(b, variable) is null)
                    ? q.ReciprocalPower((int)-n.Numerator)
                : null,
            _ => null,
        };
    }

    // nthroot(u, n)^m for u linear: n/(n + m) u nthroot(u, n)^m, real wherever the root is,
    // where u^(1 + m/n) would be NaN for u < 0; for m < 0, u nthroot(u, n)^m is nthroot(u, n)^(n + m).
    private Expr? RootPower(NthRoot root, Expr m)
    {
        if (root.Degree is not Constant { Value: { IsInteger: true, Sign: > 0 } } n || Slope(root.Argument) is not { } a || m.GetVariables().Count > 0)
            return null;

        Expr u = root.Argument;
        if (Is(m + n, 0))
            return new Ln(new Abs(u)) / a;

        Expr g = m.Evaluate() < 0 ? new Power(root, n + m) : u * new Power(root, m);
        return n * g / ((n + m) * a);
    }

    // Squares and reciprocals of trigonometric and hyperbolic functions of a linear u.
    private Expr? TrigonometricPower(UnaryExpr function, Rational n, Expr a)
    {
        if (n == -1 && Reciprocal(function) is { } reciprocal)
            return Integrate(reciprocal);
        if (n.IsInteger && n < -1 && n > -RationalPolynomial.MaxDegree && Reciprocal(function) is { } raised)
            return Integrate(new Power(raised, -n));

        Expr u = function.Argument;
        if (n.IsInteger && n > 2 && function is Tan or Cot or Tanh or Coth)
        {
            // tan^n = tan^(n-2) sec^2 - tan^(n-2), each part on its own: as one sum, Simplify
            // writes sec^2 - 1 back as tan^2.
            Expr lower = n == 3 ? function : new Power(function, n - 2);
            Expr square = new Power(function switch
            {
                Tan => new Sec(u),
                Cot => new Csc(u),
                Tanh => new Sech(u),
                _ => new Csch(u),
            }, 2);
            if (Integrate(lower * square) is not { } withSquare || Integrate(lower) is not { } rest)
                return null;
            return function switch
            {
                Tan or Cot => withSquare - rest,
                Tanh => rest - withSquare,
                _ => rest + withSquare,
            };
        }

        // The reductions by parts: sec^n is sec^(n-2) tan / (n - 1) and (n - 2)/(n - 1) of sec^(n-2).
        if (n.IsInteger && n > 2 && function is Sec or Csc or Sech or Csch)
        {
            Expr lower = n == 3 ? function : new Power(function, n - 2);
            Expr boundary = function switch
            {
                Sec => lower * new Tan(u),
                Csc => -lower * new Cot(u),
                Sech => lower * new Tanh(u),
                _ => -lower * new Coth(u),
            };
            Rational share = (n - 2) / (n - 1) * (function is Csch ? -1 : 1);
            return Integrate(lower) is { } rest ? boundary / ((n - 1) * a) + share * rest : null;
        }

        if (n != 2)
            return null;
        Expr? g = function switch
        {
            Sin => u / 2 - new Sin(2 * u) / 4,
            Cos => u / 2 + new Sin(2 * u) / 4,
            Tan => new Tan(u) - u,
            Cot => -new Cot(u) - u,
            Sec => new Tan(u),
            Csc => -new Cot(u),
            Sinh => new Sinh(2 * u) / 4 - u / 2,
            Cosh => new Sinh(2 * u) / 4 + u / 2,
            Tanh => u - new Tanh(u),
            Coth => u - new Coth(u),
            Sech => new Tanh(u),
            Csch => -new Coth(u),
            _ => null,
        };

        return g is null ? null : g / a;
    }

    // sin^n u / cos^n u is tan^n u, and so for cot, tanh and coth.
    private static Expr? PowerOfRatio(Divide quotient)
    {
        static (UnaryExpr Function, Expr Exponent)? Split(Expr e) => e switch
        {
            UnaryExpr function => (function, 1),
            Power { Base: UnaryExpr function, Exponent: Constant } power => (function, power.Exponent),
            _ => null,
        };

        if (Split(quotient.Numerator) is not var (top, n) || Split(quotient.Denominator) is not var (bottom, m)
            || !n.Equals(m) || !top.Argument.Equals(bottom.Argument))
            return null;

        Expr u = top.Argument;
        Expr? ratio = (top, bottom) switch
        {
            (Sin, Cos) => new Tan(u),
            (Cos, Sin) => new Cot(u),
            (Sinh, Cosh) => new Tanh(u),
            (Cosh, Sinh) => new Coth(u),
            _ => null,
        };

        return ratio is null ? null : new Power(ratio, n);
    }

    private static Expr? Reciprocal(UnaryExpr function)
    {
        Expr u = function.Argument;
        return function switch
        {
            Sin => new Csc(u),
            Cos => new Sec(u),
            Tan => new Cot(u),
            Cot => new Tan(u),
            Sec => new Cos(u),
            Csc => new Sin(u),
            Sinh => new Csch(u),
            Cosh => new Sech(u),
            Tanh => new Coth(u),
            Coth => new Tanh(u),
            Sech => new Cosh(u),
            Csch => new Sinh(u),
            Exp => new Exp(-u),
            _ => null,
        };
    }

    // Products of functions of linear arguments: sec u tan u and its kin, and sin and cos by
    // the product-to-sum formulas.
    private Expr? Product(Expr left, Expr right)
    {
        static (Expr Base, Expr Exponent) Split(Expr e) => e switch
        {
            Power power => (power.Base, power.Exponent),
            Sqrt root => (root.Argument, new Rational(1, 2)),
            _ => (e, 1),
        };

        var (leftBase, leftExponent) = Split(left);
        var (rightBase, rightExponent) = Split(right);
        if (leftBase.Equals(rightBase) && !leftExponent.DependsOn(variable) && !rightExponent.DependsOn(variable))
            return PowerOf(leftBase, (leftExponent + rightExponent).Simplify());

        // An exponential times sinh or cosh, which come back to themselves by parts with the same rate.
        if (left is Exp or Power { Base: EulerNumber } && right is Sinh or Cosh)
        {
            Expr w = ((UnaryExpr)right).Argument;
            Expr other = right is Sinh ? -new Exp(-w) : new Exp(-w);
            return Integrate((left * (new Exp(w) + other) / 2).Expand());
        }

        if (left is not UnaryExpr f || right is not UnaryExpr g || Slope(f.Argument) is not { } a || Slope(g.Argument) is null)
            return null;

        Expr u = f.Argument, v = g.Argument;
        Expr sum = Linear(u + v), difference = Linear(u - v);
        bool same = Linear(u).Equals(Linear(v));

        return (f, g) switch
        {
            (Sec, Tan) when same => new Sec(u) / a,
            (Csc, Cot) when same => -new Csc(u) / a,
            (Sech, Tanh) when same => -new Sech(u) / a,
            (Csch, Coth) when same => -new Csch(u) / a,
            (Sin, Cos) => Integrate((new Sin(sum) + new Sin(difference)) / 2),
            (Sin, Sin) => Integrate((new Cos(difference) - new Cos(sum)) / 2),
            (Cos, Cos) => Integrate((new Cos(difference) + new Cos(sum)) / 2),
            _ => null,
        };
    }

    // A polynomial over one of no higher degree is divided out first; then linear over a
    // quadratic or over the square root of one.
    private Expr? Quotient(Expr numerator, Expr denominator)
    {
        if (Coefficients(numerator) is { } n && Coefficients(denominator) is { Length: > 1 } d && n.Length >= d.Length)
        {
            var (quotient, remainder) = DividePolynomials(n, d);
            if (Integrate(Polynomial(quotient)) is not { } whole)
                return null;
            if (remainder.All(c => c is Constant { Value.IsZero: true }))
                return whole;

            return Integrate(Polynomial(remainder) / denominator) is { } rest ? whole + rest : null;
        }

        if (Slope(numerator) is not { } alpha)
            return null;

        Expr beta = numerator.Substitute(variable, 0).Simplify();
        if (QuadraticIntegrals.Of(denominator, variable) is { } q)
            return HasRationalRoots(denominator) && RationalPolynomial.Of(numerator, variable) is not null ? null : q.LinearOver(alpha, beta);

        Expr? radicand = denominator switch
        {
            Sqrt root => root.Argument,
            Power power when Is(power.Exponent, new Rational(1, 2)) => power.Base,
            _ => null,
        };

        return radicand is not null && QuadraticIntegrals.Of(radicand, variable) is { } r ? r.LinearOverSqrt(alpha, beta) : null;
    }

    // Left to partial fractions, as are powers of quadratics with rational coefficients: (x + 3)/(x^2 - 1)
    // is 2ln|x - 1| - ln|x + 1|.
    private bool HasRationalRoots(Expr quadratic) => RationalPolynomial.Of(quadratic, variable) is { } p && p.RationalRoots().Any();

    // The coefficients of a polynomial in the variable, lowest degree first, as its derivatives
    // at 0 over k!; null for anything that isn't built as a polynomial.
    private Expr[]? Coefficients(Expr polynomial) => Coefficients(polynomial, _x);

    private static Expr[]? Coefficients(Expr polynomial, Variable x)
    {
        string variable = x.Name;
        if (!IsPolynomial(polynomial, variable))
            return null;

        var coefficients = new List<Expr>();
        Expr derivative = polynomial;
        for (int k = 0; ; k++)
        {
            coefficients.Add((derivative.Substitute(variable, 0) / Factorial(k)).Simplify());
            if (!derivative.DependsOn(variable))
                break;
            derivative = derivative.Differentiate(variable);
        }

        while (coefficients.Count > 1 && coefficients[^1] is Constant { Value.IsZero: true })
            coefficients.RemoveAt(coefficients.Count - 1);

        return [.. coefficients];
    }

    public static bool IsPolynomial(Expr e, string variable) => !e.DependsOn(variable) || e switch
    {
        Variable => true,
        Add or Subtract or Multiply or Negate => e.Children.All(child => IsPolynomial(child, variable)),
        Divide quotient => !quotient.Denominator.DependsOn(variable) && IsPolynomial(quotient.Numerator, variable),
        Power power => power.Exponent is Constant { Value: { IsInteger: true, Sign: >= 0 } } && IsPolynomial(power.Base, variable),
        _ => false,
    };

    private static Expr Factorial(int k) => Enumerable.Range(1, k).Aggregate(Rational.One, (product, i) => product * i);

    // Long division of coefficient lists: n = quotient d + remainder, the remainder of lower degree than d.
    private static (Expr[] Quotient, Expr[] Remainder) DividePolynomials(Expr[] n, Expr[] d)
    {
        int degree = d.Length - 1;
        var remainder = (Expr[])n.Clone();
        var quotient = new Expr[n.Length - degree];
        for (int k = quotient.Length - 1; k >= 0; k--)
        {
            quotient[k] = (remainder[k + degree] / d[degree]).Simplify();
            for (int j = 0; j <= degree; j++)
                remainder[k + j] = (remainder[k + j] - quotient[k] * d[j]).Simplify();
        }

        return (quotient, remainder[..degree]);
    }

    private Expr Polynomial(Expr[] coefficients) =>
        coefficients.Select((c, k) => c * new Power(_x, k)).Aggregate((sum, term) => sum + term).Simplify();

    // u' when u is linear in the variable: a derivative that is a constant other than 0.
    private Expr? Slope(Expr u)
    {
        if (!u.DependsOn(variable) || Derivative(u) is not { } slope || slope.DependsOn(variable) || slope is Constant { Value.IsZero: true })
            return null;

        return slope.GetVariables().Count > 0 || slope.Evaluate() != 0 ? slope : null;
    }

    private Expr? Derivative(Expr u)
    {
        try
        {
            return u.Differentiate(variable);
        }
        catch (NotSupportedException)
        {
            return null;
        }
    }

    private static bool Is(Expr e, Rational value) => e.Simplify() is Constant c && c.Value == value;

    // Divided term by term, which Simplify doesn't do: (u acos(u) - sqrt(1 - u^2)) / (1/2) for u = x/2.
    private static Expr Over(Expr g, Expr a) => g switch
    {
        Add sum => Over(sum.Left, a) + Over(sum.Right, a),
        Subtract difference => Over(difference.Left, a) - Over(difference.Right, a),
        _ => (g / a).Simplify(),
    };
}
