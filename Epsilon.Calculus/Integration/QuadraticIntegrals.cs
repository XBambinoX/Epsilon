using Epsilon.Core;

namespace Epsilon.Calculus;

internal sealed class QuadraticIntegrals
{
    private readonly Expr _q, _p, _h, _k, _shifted, _cleared;
    private readonly Rational _m;
    private readonly int? _pSign, _kSign;
    private readonly Expr? _root;

    private QuadraticIntegrals(Expr q, Expr shifted, Expr p, Expr h, Expr k, int? pSign, int? kSign, Expr? root = null)
    {
        _q = q;
        _shifted = shifted;
        // m (x - h) for the denominator m of h: atan((2x - 1)/sqrt(3)) rather than atan((x - 1/2)/sqrt(3/4)).
        _m = h is Constant { Value: var center } ? new Rational(center.Denominator) : Rational.One;
        _cleared = _m.IsOne ? shifted : (_m * shifted).Expand();
        _p = p;
        _h = h;
        _k = k;
        _pSign = pSign;
        _kSign = kSign;
        _root = root;
    }

    // q = p((x - h)^2 + k), a sign null where symbols leave it open.
    public (Expr P, Expr H, Expr K, int? PSign, int? KSign) Vertex => (_p, _h, _k, _pSign, _kSign);

    public static QuadraticIntegrals? Of(Expr q, string variable)
    {
        Expr first, second;
        try
        {
            first = q.Differentiate(variable);
            second = first.Differentiate(variable);
        }
        catch (NotSupportedException)
        {
            return null;
        }

        Expr p = (second / 2).Simplify();
        if (p.DependsOn(variable))
            return null;

        Expr b = first.Substitute(variable, 0).Simplify();
        Expr c = q.Substitute(variable, 0).Simplify();
        if (p.GetVariables().Count + b.GetVariables().Count + c.GetVariables().Count > 0)
            return IntegrationTable.IsPolynomial(q, variable) ? OfSymbols(q, variable, p.Expand(), b, c) : null;

        // Not a polynomial, as ((u + 1/u)/2 + 2) u: undefined at 0, with 0^-1 in c.
        if (!double.IsFinite(b.Evaluate()) || !double.IsFinite(c.Evaluate()))
            return null;

        Expr h = (-b / (2 * p)).Simplify();
        Expr k = (c / p - new Power(h, 2)).Simplify();
        int? pSign = SignOf(p), kSign = SignOf(k);
        if (pSign is not (1 or -1) || kSign is null)
            return null;

        return new QuadraticIntegrals(q, (new Variable(variable) - h).Simplify(), p, h, k, pSign.Value, kSign.Value);
    }

    // For q = p x^2 + b x + c the sign of k is that of p c - b^2/4, whatever that of p.
    private static QuadraticIntegrals? OfSymbols(Expr q, string variable, Expr p, Expr b, Expr c)
    {
        if (p is Constant { Value.IsZero: true })
            return null;

        Expr h = (-b / (2 * p)).Simplify(), d = (p * c - new Power(b, 2) / 4).Expand();
        var (sign, root) = SignedRoot(d) ?? (null, null);
        Expr square = root is null || SymbolicSign.Of(d) is not null ? d : sign!.Value * new Power(root, 2);
        return new QuadraticIntegrals(q, (new Variable(variable) - h).Simplify(), p, h, (square / new Power(p, 2)).Simplify(),
            SymbolicSign.Of(p), sign, root is null ? null : (root / p).Simplify());
    }

    // e as sign r^2, symbols taken as other than 0: a^2 + 1, -4a^2, 2a b - a^2 - b^2; null where
    // the sign is open, as that of a. r may have either sign: that of a^2 is a, not abs(a).
    public static (int? Sign, Expr? Root)? SignedRoot(Expr e)
    {
        if (e.GetVariables().Count == 0)
            return SignOf(e) is { } constant ? (constant, new Sqrt(constant < 0 ? -e : e).Simplify()) : null;

        if (SymbolicSign.Of(e) is { } known)
            return (known, WithoutAbs(new Sqrt((known * e).Simplify()).Simplify()));

        foreach (string symbol in e.GetVariables().Order(StringComparer.Ordinal).Where(symbol => IntegrationTable.IsPolynomial(e, symbol)))
        {
            Expr first = e.Differentiate(symbol), square = (first.Differentiate(symbol) / 2).Simplify();
            Expr linear = first.Substitute(symbol, 0), constant = e.Substitute(symbol, 0);
            if (!square.DependsOn(symbol) && square is not Constant { Value.IsZero: true }
                && (linear * linear - 4 * square * constant).Expand() is Constant { Value.IsZero: true }
                && SignedRoot(square) is ({ } sign, { } root))
                return (sign, (root * new Variable(symbol) + sign * linear / (2 * root)).Simplify());
        }

        return null;
    }

    private static Expr WithoutAbs(Expr root) => root switch
    {
        Abs abs => abs.Argument,
        Multiply or Divide => root.MapChildren(WithoutAbs),
        _ => root,
    };

    public Expr? Reciprocal() => _kSign switch
    {
        null => null,
        not 0 when _root is not null => _kSign > 0
            ? new Atan(_cleared / (_m * _root)) / (_p * _root)
            : new Ln(new Abs((_cleared - _m * _root).Expand() / (_cleared + _m * _root).Expand())) / (2 * _p * _root).Expand(),
        > 0 => Over(new Atan(Over(_cleared, new Sqrt(Cleared(_k)))), _p * new Sqrt(_k)),
        < 0 => Over(Logarithm(_cleared, new Sqrt(Cleared(-_k))), 2 * _p * new Sqrt((-_k).Simplify())),
        _ => -1 / (_p * _shifted),
    };

    // ln|(t - r)/(t + r)|, with the denominator of r = n sqrt(d)/m cleared: (2x - sqrt(2))/(2x + sqrt(2)).
    private static Expr Logarithm(Expr t, Expr r)
    {
        if (QuadraticSurd.Of(r) is { A.IsZero: true, B: var b } surd && !b.Denominator.IsOne)
        {
            var m = new Rational(b.Denominator);
            (t, r) = ((m * t).Expand(), new QuadraticSurd(0, b * m, surd.D).ToExpr());
        }

        return new Ln(new Abs((t - r) / (t + r)));
    }

    // e/r for a constant r: times n sqrt(d) where 1/r is that for an integer n, sqrt(2) x for
    // x/sqrt(1/2), else over r, x/sqrt(2).
    private static Expr Over(Expr e, Expr r) =>
        QuadraticSurd.Of(1 / r) is { A.IsZero: true, B: { IsInteger: true, IsZero: false } } inverse ? inverse.ToExpr() * e : e / r;

    // The reduction: that of 1/q^n is (t/q^(n-1) + (2n - 3) times that of 1/q^(n-1)) / (2(n - 1) k p), t = x - h.
    public Expr? ReciprocalPower(int n) => n == 1 ? Reciprocal()
        : _kSign == 0 ? -1 / ((2 * n - 1) * new Power(_p, n) * new Power(_shifted, 2 * n - 1))
        : ReciprocalPower(n - 1) is { } lower ? (_cleared / new Power(_q, n - 1) / _m + (2 * n - 3) * lower) / (2 * (n - 1) * _k * _p) : null;

    public Expr? InverseSqrt() => (_pSign, _kSign) switch
    {
        (> 0, > 0) when HasSymbols => new Asinh(Scaled) / new Sqrt(_p),
        // Where k > 0 the root is nowhere real.
        (< 0, < 0 or null) when HasSymbols => new Asin(Scaled) / new Sqrt(-_p),
        (> 0, > 0) => Over(new Asinh(Over(_cleared, new Sqrt(Cleared(_k)))), new Sqrt(_p)),
        (> 0, 0) => Over(new Sign(_shifted) * new Ln(new Abs(_shifted)), new Sqrt(_p)),
        (> 0, _) => Over(new Ln(new Abs(new Sqrt(_p) * _shifted + new Sqrt(_q))), new Sqrt(_p)),
        (< 0, < 0) => Over(new Asin(Over(_cleared, new Sqrt(Cleared(-_k)))), new Sqrt((-_p).Simplify())),
        _ => null,
    };

    public Expr? Sqrt() => InverseSqrt() is { } inverse ? _shifted / 2 * new Sqrt(_q) + _k * _p / 2 * inverse : null;

    public Expr? LinearOver(Expr alpha, Expr beta) => Reciprocal() is { } reciprocal
        ? alpha / (2 * _p) * new Ln(_pSign > 0 && _kSign > 0 ? _q : new Abs(_q)) + (beta + alpha * _h) * reciprocal
        : null;

    public Expr? LinearOverSqrt(Expr alpha, Expr beta) =>
        InverseSqrt() is { } inverse ? alpha / _p * new Sqrt(_q) + (beta + alpha * _h) * inverse : null;

    public bool HasSymbols => _q.GetVariables().Count > 1;

    // t/sqrt(|k|), as sqrt(|p|) t/sqrt(p k): abs(a) x/abs(b) for a^2 x^2 + b^2.
    private Expr Scaled => new Sqrt(_pSign < 0 ? -_p : _p) * _shifted / new Sqrt((_p * _k).Simplify());

    private Expr Cleared(Expr k) => (_m.IsOne ? k : _m * _m * k).Simplify();

    private static int? SignOf(Expr constant)
    {
        if (constant is Constant { Value.IsZero: true })
            return 0;

        double value = constant.Evaluate();
        return double.IsNaN(value) ? null : Math.Sign(value);
    }
}
