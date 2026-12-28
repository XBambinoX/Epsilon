using Epsilon.Core;

namespace Epsilon.Calculus;

internal sealed partial class IntegrationTable
{
    // P q^s for a polynomial P and a quadratic q = p x^2 + b x + c with symbols, s or 2s an
    // integer: P = Q q + R leaves Q q^(s + 1), with a lower degree, and R q^s with a linear R.
    private Expr? ByQuadratic(Expr f)
    {
        var factors = new List<Expr>();
        Flatten(f, factors);
        if (factors.Where(factor => !IsPolynomial(factor, variable)).ToList() is not [var other] || PowerAndBase(other) is not var (q, s)
            || !(2 * s).IsInteger || s.Abs() > RationalPolynomial.MaxDegree || QuadraticIntegrals.Of(q, variable) is not { } integrals
            || !(integrals.HasSymbols || (s.IsInteger ? RationalPolynomial.Of(q, variable) is null : integrals.Vertex.KSign == 0)))
            return null;

        Expr polynomial = factors.Where(factor => factor != other).Aggregate((Expr)1, (product, factor) => product * factor);
        if (integrals.Vertex is { KSign: 0 } square)
        {
            if (s.IsInteger)
                return Integrate((polynomial * new Power(square.P, s) * new Power(_x - square.H, 2 * s)).Simplify());
            Expr t = _x - square.H;
            return Coefficients(polynomial.Substitute(variable, _x + square.H).Expand()) is { } shifted ? TimesPower(shifted
                .Select((a, i) => a * new Power(t, i + 1) * (i + 1 + 2 * s is { IsZero: false } n ? 1 / (Expr)n : new Ln(new Abs(t))))
                .Aggregate((sum, term) => sum + term), s) : null;
        }

        if (Coefficients(polynomial) is not { } top || Coefficients(q) is not [var c, var b, var p])
            return null;

        // 4 p c - b^2, or p c for b = 0.
        int four = IsZero(b) ? 4 : 1;
        Expr delta = (IsZero(b) ? p * c : 4 * p * c - b * b).Expand();
        if (SymbolicSign.Of(delta) is null && QuadraticIntegrals.SignedRoot(delta) is ({ } sign, { } root))
            delta = sign * new Power(root, 2);

        // Names for 1/p and 1/delta until the end, so that there are only polynomials till then.
        var overP = new Variable(FreshName(f));
        var overDelta = new Variable(FreshName(f + overP));
        Rational last = s.IsInteger ? -1 : new Rational(-1, 2), lowest = s < last ? s + 1 : last + 1;
        Expr slope = 2 * p * _x + b, algebraic = 0, logarithm = 0, share = 0;
        for (Rational k = s; ; k += 1)
        {
            if (k == 0)
            {
                algebraic += Raised(0) * top.Select((a, i) => a * new Power(_x, i + 1) / (i + 1)).Aggregate((sum, term) => sum + term);
                break;
            }

            var (quotient, rest) = top.Length < 3 ? ([], [.. top, 0]) : DividePolynomials(top, [c * overP, b * overP, 1]);
            Expr alpha = rest[1] * overP / 2;
            if (k == -1)
                logarithm = alpha;
            else
                algebraic += alpha * Raised(k + 1) / (k + 1);

            var (part, more) = Reduced(k);
            algebraic += (rest[0] - alpha * b) * part;
            share += (rest[0] - alpha * b) * more;
            if (quotient.Length == 0)
                break;
            top = [.. quotient.Select(a => a * overP)];
        }

        Expr result = TimesPower(Cleared(algebraic), lowest) + Cleared(logarithm) * new Ln(new Abs(q));
        share = Cleared(share).Simplify();
        return IsZero(share) ? result : (s.IsInteger ? integrals.Reciprocal() : integrals.InverseSqrt()) is { } known ? result + share * known : null;

        Expr TimesPower(Expr e, Rational k) => k < 0 ? e / new Power(q, -k) : e * new Power(q, k);

        Expr Raised(Rational k) => new Power(q, k - lowest);

        // The integral of q^k as q^lowest times a polynomial and a share of that of q^last.
        (Expr Part, Expr Share) Reduced(Rational k)
        {
            if (k == last)
                return (0, 1);
            var (part, more) = Reduced(k > last ? k - 1 : k + 1);
            return k > last
                ? (overP * (slope * Raised(k) + k * four * delta * part) / (4 * k + 2), overP * k * four * delta * more / (4 * k + 2))
                : (overDelta * ((4 * k + 6) * p * part - slope * Raised(k + 1)) / (four * (k + 1)), overDelta * (4 * k + 6) * p * more / (four * (k + 1)));
        }

        Expr Cleared(Expr e)
        {
            var (n, i) = Without(e, overP, p);
            (n, int j) = Without(n, overDelta, delta);
            n = n.Expand();
            foreach (var (divisor, power) in new[] { (p, i), (delta, j) }.OrderBy(divisor => HasSum(divisor.Item1)))
                n = HasSum(divisor) ? n / new Power(divisor, power) : Over(n, new Power(divisor, power).Expand());
            return n;
        }

        static bool HasSum(Expr e) => e is Add or Subtract || e.Children.Any(HasSum);

        static (Expr Numerator, int Power) Without(Expr e, Variable inverse, Expr value)
        {
            Expr[] coefficients = Coefficients(e, inverse)!;
            int degree = coefficients.Length - 1;
            return (coefficients.Select((a, i) => a * new Power(value, degree - i)).Aggregate((sum, term) => sum + term), degree);
        }

        static (Expr Base, Rational Exponent)? PowerAndBase(Expr e) => e switch
        {
            Sqrt sqrt => (sqrt.Argument, new Rational(1, 2)),
            Power { Exponent: Constant { Value: var k } } power => PowerAndBase(power.Base) is not var (b, s) ? null
                : k.IsInteger || s.IsOne ? (b, s * k) : null,
            _ => (e, 1),
        };
    }
}
