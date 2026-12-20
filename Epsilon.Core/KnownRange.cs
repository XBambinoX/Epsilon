namespace Epsilon.Core;

// Where the conditions of a Piecewise put an expression u: between the bounds, where there are any,
// and at none of the excluded values. The bounds have no variables; they need not be rational.
internal sealed record KnownRange(KnownRange.Bound? Lower, KnownRange.Bound? Upper, ImmutableHashSet<Expr> Excluded)
{
    internal readonly record struct Bound(Expr Value, bool Open);

    private static readonly Constant Zero = new(0);

    public static readonly KnownRange All = new(null, null, []);
    public static readonly KnownRange Positive = All with { Lower = new(Zero, Open: true) };
    public static readonly KnownRange Negative = All with { Upper = new(Zero, Open: true) };
    public static readonly KnownRange NonNegative = All with { Lower = new(Zero, Open: false) };
    public static readonly KnownRange NonPositive = All with { Upper = new(Zero, Open: false) };
    public static readonly KnownRange NonZero = All with { Excluded = [Zero] };
    public static readonly KnownRange Natural = All with { Lower = new(new Constant(1), Open: false) };

    // Whether u compares so with value; null where the range doesn't tell.
    public bool? Decide(Comparison comparison, Expr value) => comparison switch
    {
        Comparison.Less => IsBelow(value, orEqual: false) ? true : IsAbove(value, orEqual: true) ? false : null,
        Comparison.LessOrEqual => IsBelow(value, orEqual: true) ? true : IsAbove(value, orEqual: false) ? false : null,
        Comparison.Equal =>
            IsBelow(value, orEqual: false) || IsAbove(value, orEqual: false) || Excluded.Contains(value) ? false :
            IsBelow(value, orEqual: true) && IsAbove(value, orEqual: true) ? true : null,
        _ => !Decide(comparison.Opposite(), value),
    };

    // The range where the comparison holds too. It must not contradict what is known.
    public KnownRange And(Comparison comparison, Expr value)
    {
        switch (comparison)
        {
            case Comparison.Equal:
                return new KnownRange(new Bound(value, Open: false), new Bound(value, Open: false), Excluded);

            case Comparison.NotEqual:
                return this with
                {
                    Lower = Lower is { } lower && Compare(lower.Value, value) == 0 ? new Bound(value, Open: true) : Lower,
                    Upper = Upper is { } upper && Compare(upper.Value, value) == 0 ? new Bound(value, Open: true) : Upper,
                    Excluded = Excluded.Add(value),
                };
        }

        var bound = new Bound(value, comparison is Comparison.Less or Comparison.Greater || Excluded.Contains(value));
        return comparison is Comparison.Less or Comparison.LessOrEqual
            ? this with { Upper = Upper is { } old && !IsTighter(bound, old, -1) ? old : bound }
            : this with { Lower = Lower is { } least && !IsTighter(bound, least, 1) ? least : bound };
    }

    // The only value u can have, or null.
    public Expr? Value => Lower is { Open: false } lower && Upper is { Open: false } upper && Compare(lower.Value, upper.Value) == 0
        ? lower.Value
        : null;

    // What the range says about the sign of u.
    public Signing Signing =>
        Decide(Comparison.Greater, Zero) == true ? Signing.Positive :
        Decide(Comparison.Less, Zero) == true ? Signing.Negative :
        Decide(Comparison.Equal, Zero) == true ? Signing.Zero :
        Decide(Comparison.GreaterOrEqual, Zero) == true ? Signing.NonNegative :
        Decide(Comparison.LessOrEqual, Zero) == true ? Signing.NonPositive :
        Decide(Comparison.NotEqual, Zero) == true ? Signing.NonZero :
        Signing.Unknown;

    private bool IsBelow(Expr value, bool orEqual) =>
        Upper is { } upper && Compare(upper.Value, value) is { } sign && (sign < 0 || sign == 0 && (orEqual || upper.Open));

    private bool IsAbove(Expr value, bool orEqual) =>
        Lower is { } lower && Compare(lower.Value, value) is { } sign && (sign > 0 || sign == 0 && (orEqual || lower.Open));

    private static bool IsTighter(Bound bound, Bound old, int way) =>
        Compare(bound.Value, old.Value) is { } sign && (sign == way || sign == 0 && bound.Open);

    private static int? Compare(Expr a, Expr b) =>
        a is Constant { Value: var x } && b is Constant { Value: var y } ? Math.Sign(x.CompareTo(y)) :
        a.Equals(b) ? 0 :
        Simplifier.SignOfNumber(new Subtract(a, b).Simplify());
}
