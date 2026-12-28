using Epsilon.Core;

namespace Epsilon.Calculus;

internal static class SymbolicSign
{
    // The sign that e has for all real symbols other than 0, as a^2 + 1 and -1/a^2; null where
    // there is none.
    public static int? Of(Expr e) => e switch
    {
        Constant constant => constant.Value.Sign,
        Negate negate => -Of(negate.Argument),
        Multiply or Divide => Of(e.Children[0]) * Of(e.Children[1]),
        Add when Of(e.Children[0]) is { } sign && Of(e.Children[1]) == sign => sign,
        _ when IsNonNegative(e) => 1,
        _ when IsNonNegative((-e).Simplify()) => -1,
        _ => null,
    };

    private static bool IsNonNegative(Expr e) => new Abs(e).Simplify().Equals(e);
}
