namespace Epsilon.Core;

public static partial class Simplifier
{
    private static readonly Dictionary<string, double> NoBindings = [];
    private static readonly Dictionary<string, ComplexNumber> NoComplexBindings = [];

    // A real value (min(1, pi) has no complex one) or a complex one (i, asin(2)).
    private static bool HasValue(Expr constant) =>
        FiniteValue(constant) is not null ||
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

    // Null for an expression with variables too.
    private static double? FiniteValue(Expr constant) =>
        !constant.HasVariables() && RealValue(constant) is { } value && double.IsFinite(value) ? value : null;

    // The sign of a number's value, where that value is clear of the rounding of its largest part:
    // cos(3pi/8) - sin(pi/8) is 0 but evaluates to about 1e-17, and gets no sign.
    private static int? NumericSign(Expr constant) =>
        FiniteValue(constant) is { } value && Math.Abs(value) > 1e-10 * LargestPart(constant) ? Math.Sign(value) : null;

    internal static int? SignOfNumber(Expr constant) =>
        constant is Constant { Value.Sign: var sign } ? sign : NumericSign(constant);

    private static double LargestPart(Expr constant) =>
        constant.Children.Aggregate(
            Math.Abs(FiniteValue(constant) ?? double.PositiveInfinity),
            (largest, part) => Math.Max(largest, LargestPart(part)));

    // Rounding c / period is exact only well away from a half, where the inverse jumps, and for
    // moderate c: then atan(tan(c)) = c - k pi for the nearest k.
    private const double MaxTurns = 1e6;
    private const double TurnMargin = 1e-9;

    private static bool TryTurns(Expr c, double period, out long k, out double offset)
    {
        (k, offset) = (0, 0);
        if (FiniteValue(c) is not { } value)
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

    private static bool IsZero(Expr e) => e is Constant { Value.IsZero: true };

    private static bool IsOne(Expr e) => e is Constant { Value.IsOne: true };

    private static bool IsIntegerConstant(Expr e) => e is Constant { Value.IsInteger: true };

    // BigInteger.IsEven instead of a (long) cast, which overflows for huge integers.
    private static bool IsOddInteger(Rational value) =>
        value.IsInteger && !value.Numerator.IsEven;

    // Exact only if b is a perfect q-th power for e = p/q, 8^(2/3) = 4, or b^((p-1)/2) sqrt(b) for
    // e = p/2, 2^(3/2) = 2sqrt(2). NOT approximated via Math.Pow - an inexact root stays symbolic
    // rather than silently becoming a "precise-looking" but wrong Rational. So does 0^(-1), a
    // division by zero, and so do negative bases: Power is the principal value, unlike the
    // real-valued NthRoot.
    private static Expr? PowerOfNumber(Rational b, Rational e)
    {
        if (b.IsZero && e.Sign < 0 || System.Numerics.BigInteger.Abs(e.Numerator) > MaxExactRootPower)
            return null;
        if (TryExactRoot(b, e.Denominator, out Rational root))
            return root.Pow((int)e.Numerator);
        return b.Sign > 0 && e.Denominator == 2 ? b.Pow((int)((e.Numerator - 1) / 2)) * new Sqrt(b) : null;
    }

    private static Expr ImaginaryUnitPower(System.Numerics.BigInteger n) =>
        (int)((n % 4 + 4) % 4) switch
        {
            0 => 1,
            1 => Expr.I,
            2 => -1,
            _ => -Expr.I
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
