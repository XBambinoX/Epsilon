namespace Epsilon.Core;

public static partial class Simplifier
{
    private static readonly Dictionary<string, double> NoBindings = [];
    private static readonly Dictionary<string, ComplexNumber> NoComplexBindings = [];

    // A real value (min(1, pi) has no complex one) or a complex one (i, asin(2)).
    private static bool HasValue(Expr constant) =>
        RealValue(constant) is { } x && double.IsFinite(x) ||
        ComplexValue(constant) is { } z && double.IsFinite(z.Real) && double.IsFinite(z.Imaginary);

    private static bool IsZeroValue(Expr constant) =>
        RealValue(constant) is { } x ? x == 0 : ComplexValue(constant) == ComplexNumber.Zero;

    private static double? RealValue(Expr constant)
    {
        try { return constant.Evaluate(NoBindings); }
        catch (Exception e) when (e is ArithmeticException or InvalidOperationException or NotSupportedException) { return null; }
    }

    private static ComplexNumber? ComplexValue(Expr constant)
    {
        try { return constant.EvaluateComplex(NoComplexBindings); }
        catch (Exception e) when (e is ArithmeticException or InvalidOperationException or NotSupportedException) { return null; }
    }

    // The sign of a number's value, where that value is clear of the rounding of its largest part:
    // cos(3pi/8) - sin(pi/8) is 0 but evaluates to about 1e-17, and gets no sign.
    private static int? NumericSign(Expr constant)
    {
        if (HasVariables(constant) || RealValue(constant) is not { } value || !double.IsFinite(value))
            return null;

        return Math.Abs(value) > 1e-10 * LargestPart(constant) ? Math.Sign(value) : null;
    }

    internal static int? SignOfNumber(Expr constant) =>
        constant is Constant { Value.Sign: var sign } ? sign : NumericSign(constant);

    private static double LargestPart(Expr constant) =>
        constant.Children.Aggregate(
            RealValue(constant) is { } value && double.IsFinite(value) ? Math.Abs(value) : double.PositiveInfinity,
            (largest, part) => Math.Max(largest, LargestPart(part)));

    private static bool TryEvaluateConstant(Expr e, out double value)
    {
        value = double.NaN;
        if (e.HasVariables())
            return false;
        try
        {
            value = e.Evaluate(new Dictionary<string, double>());
        }
        catch (Exception error) when (error is InvalidOperationException or ArithmeticException or NotSupportedException)
        {
            return false;
        }
        return double.IsFinite(value);
    }

    // Rounding c / period is exact only well away from a half, where the inverse jumps, and for
    // moderate c: then atan(tan(c)) = c - k pi for the nearest k.
    private const double MaxTurns = 1e6;
    private const double TurnMargin = 1e-9;

    private static bool TryTurns(Expr c, double period, out long k, out double offset)
    {
        (k, offset) = (0, 0);
        if (!TryEvaluateConstant(c, out double value))
            return false;

        double turns = value / period;
        if (!double.IsFinite(turns) || Math.Abs(turns) > MaxTurns)
            return false;

        double nearest = Math.Round(turns);
        offset = turns - nearest;
        if (Math.Abs(Math.Abs(offset) - 0.5) < TurnMargin)
            return false;

        k = (long)nearest;
        return true;
    }

    private static readonly Rational Half = new(1, 2);

    private static bool IsConstantOne(Expr e) => e is Constant c && c.Value.IsOne;

    private static bool IsIntegerConstant(Expr e) => e is Constant { Value.IsInteger: true };

    // BigInteger.IsEven instead of a (long) cast, which overflows for huge integers.
    private static bool IsOddInteger(Rational value) =>
        value.IsInteger && !value.Numerator.IsEven;

    private static Expr ImaginaryUnitPower(System.Numerics.BigInteger n) =>
        (int)((n % 4 + 4) % 4) switch
        {
            0 => new Constant(1),
            1 => new ImaginaryUnit(),
            2 => new Constant(-1),
            _ => new Negate(new ImaginaryUnit())
        };

    private static Expr? ShorterSurd(Expr expr) =>
        QuadraticSurd.Of(expr) is { } surd && surd.ToExpr() is var worked && NodeCount(worked) < NodeCount(expr) ? worked : null;

    // s with c = s^2 r, from the square factors of the numerator and the denominator; null if 1.
    private static Rational? SquareFactor(Rational c)
    {
        if (c.IsZero)
            return null;
        var (top, _) = ExactValues.ExtractPowers(System.Numerics.BigInteger.Abs(c.Numerator), 2);
        var (bottom, _) = ExactValues.ExtractPowers(c.Denominator, 2);
        return top.IsOne && bottom.IsOne ? null : new Rational(top, bottom);
    }

    // Guards c^q in TryExactRealRoot against building astronomically large numbers.
    private const int MaxExactRootPower = 1024;

    // nthroot(c, p/q) = c^(q/p), computed exactly: raise |c| to q, take the |p|-th root,
    // invert for negative p. A negative c only has a real root for an odd integer degree
    // (same convention as NthRoot.Evaluate); otherwise it's undefined and left symbolic.
    private static bool TryExactRealRoot(Rational value, Rational degree, out Rational root)
    {
        root = default;
        if (degree.IsZero)
            return false;

        bool negativeBase = value.Sign < 0;
        if (negativeBase && !IsOddInteger(degree))
            return false;

        if (degree.Denominator > MaxExactRootPower)
            return false;

        Rational powered = value.Abs().Pow((int)degree.Denominator);
        if (!TryExactRoot(powered, System.Numerics.BigInteger.Abs(degree.Numerator), out Rational magnitude))
            return false;

        if (degree.Sign < 0)
        {
            if (magnitude.IsZero)
                return false; // nthroot(0, -n) = 1/0
            magnitude = Rational.One / magnitude;
        }

        root = negativeBase ? -magnitude : magnitude;
        return true;
    }

    // Exact n-th root of a non-negative rational: numerator and denominator
    // (coprime by Rational's construction) must each be a perfect n-th power.
    private static bool TryExactRoot(Rational value, System.Numerics.BigInteger n, out Rational root)
    {
        root = default;
        if (value.Sign < 0 || n <= 0) return false;

        int nn;
        try { nn = (int)n; }
        catch (OverflowException) { return false; }

        if (!TryIntegerNthRoot(value.Numerator, nn, out System.Numerics.BigInteger numRoot)) return false;
        if (!TryIntegerNthRoot(value.Denominator, nn, out System.Numerics.BigInteger denRoot)) return false;

        root = new Rational(numRoot, denRoot);
        return true;
    }

    private static bool TryIntegerNthRoot(System.Numerics.BigInteger value, int n, out System.Numerics.BigInteger root)
    {
        root = System.Numerics.BigInteger.Zero;
        if (value.Sign < 0 || n <= 0) return false;
        if (value.IsZero) return true;
        if (n == 1) { root = value; return true; }

        System.Numerics.BigInteger low = 0, high = value;
        while (low <= high)
        {
            System.Numerics.BigInteger mid = (low + high) / 2;
            System.Numerics.BigInteger midPow = System.Numerics.BigInteger.Pow(mid, n);

            if (midPow == value) { root = mid; return true; }
            if (midPow < value) low = mid + 1;
            else high = mid - 1;
        }

        return false;
    }
}
