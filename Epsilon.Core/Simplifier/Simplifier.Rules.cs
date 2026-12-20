namespace Epsilon.Core;

public static partial class Simplifier
{
    // The rules for a node whose children are simplified already; sums never get here, as
    // SimplifySum handles a whole Add/Subtract chain at once. Null from a rule: it doesn't apply.
    private static Expr ApplyRules(Expr expr, Context context) => expr switch
    {
        Negate negation => SimplifyNegation(negation, context),
        Multiply product => SimplifyProduct(product, context),
        Divide quotient => SimplifyQuotient(quotient, context),
        Power power => SimplifyPower(power, context),
        Sqrt root => SimplifySquareRoot(root, context),
        NthRoot root => SimplifyNthRoot(root),
        Exp(var a) => WithoutLogarithms(a, context) ?? ExactValues.Of(expr),
        Ln(var a) => ExponentialsOutside(a) ?? ExactValues.Of(expr) ?? (a is Constant c ? LogarithmOfRational(c.Value) : null),
        Abs(var a) => SimplifyAbsoluteValue(a, context) ?? WithPositiveArgument((Abs)expr),
        Sign(var a) => SignOf(a, context) ?? WithPositiveArgument((Sign)expr),
        Floor(Constant c) => c.Value.Floor(),
        Ceiling(Constant c) => c.Value.Ceiling(),
        Round(Constant c) => c.Value.Round(),
        Min(var a, var b) => Decide(a <= b, context) is { } smaller ? smaller ? a : b : null,
        Max(var a, var b) => Decide(a <= b, context) is { } smaller ? smaller ? b : a : null,
        Variable x => context.Assumptions.ValueOf(x),
        // sin(pi/6) = 1/2, asin(1/2) = pi/6 and similar.
        UnaryExpr f => ExactValues.Of(f) ?? ArgumentOfInverse(f, context.Mode) ?? WithPositiveArgument(f),
        _ => null,
    } ?? expr;

    private static Expr? SimplifyNegation(Negate negation, Context context) => negation.Argument switch
    {
        Multiply => CombineProductFactors(negation, context) ?? ExactValues.Of(negation),
        Negate(var a) => a,
        // -(a - b) = b - a: a minus in front of a sum goes into its terms.
        Add or Subtract => Negated(negation.Argument),
        // -(-2/y) = 2/y, -(-y/2) = y/2: the minus cancels the sign of the numerator.
        Divide(var n, var d) when ConstantFactor(n).Sign < 0 => -n / d,
        _ => ExactValues.Of(negation),
    };

    // abs(pi - 1) = pi - 1, sign(1 - pi) = -1: a number takes the sign of its value.
    private static Expr? SimplifyAbsoluteValue(Expr a, Context context) =>
        QuadraticSurd.Of(a) is { } surd ? surd.Abs.ToExpr() :
        a.IsProvablyNonNegative(context.Assumptions) ? a :
        a.IsProvablyNonPositive(context.Assumptions) ? -a :
        NumericSign(a) is { } sign ? sign > 0 ? a : -a :
        null;

    private static Expr? SignOf(Expr a, Context context) =>
        (QuadraticSurd.Of(a)?.Sign ?? NumericSign(a)) is { } sign ? sign :
        a.IsProvablyPositive(context.Assumptions) && DefinedForDomain(a, context) ? 1 :
        a.IsProvablyNegative(context.Assumptions) && DefinedForDomain(a, context) ? -1 :
        null;

    // f(g(x)) for a function and its inverse: x for real x, or where g is defined.
    private static Expr? ArgumentOfInverse(UnaryExpr f, SimplifyMode mode)
    {
        if (f.Argument is not UnaryExpr { Argument: var x } g)
            return null;

        switch (f, g)
        {
            case (Tan, Atan) or (Sinh, Asinh) or (Asinh, Sinh) or (Atanh, Tanh):
                return x;

            case (Sin, Asin) or (Cos, Acos) or (Tanh, Atanh):
                return IsInside(x, -1, 1, mode) ? x : null;

            case (Cosh, Acosh):
                return IsInside(x, 1, double.PositiveInfinity, mode) ? x : null;

            case (Acosh, Cosh):
                return new Abs(x);

            // atan(tan(10)) = 10 - 3pi, asin(sin(c)) = (-1)^k (c - k pi), acos(cos(c)) = |c - 2m pi|.
            case (Atan, Tan) when TryTurns(x, Math.PI, out long k, out _):
                return x - k * Expr.PI;

            case (Asin, Sin) when TryTurns(x, Math.PI, out long k, out _):
                return k % 2 == 0 ? x - k * Expr.PI : k * Expr.PI - x;

            case (Acos, Cos) when TryTurns(x, 2 * Math.PI, out long m, out double offset) && Math.Abs(offset) > TurnMargin:
                return offset > 0 ? x - 2 * m * Expr.PI : 2 * m * Expr.PI - x;

            default:
                return null;
        }
    }

    // Generic mode: anything but a number outside [low, high]; Strict mode: a number inside.
    private static bool IsInside(Expr a, double low, double high, SimplifyMode mode) =>
        FiniteValue(a) is { } value ? value >= low && value <= high : mode == SimplifyMode.Generic;

    // sin(-u) = -sin(u), cos(-u) = cos(u), also for a sum with only negative terms:
    // sin(-x - 1) = -sin(x + 1). A sum with both signs keeps its form: sin(1 - x) stays.
    private static Expr? WithPositiveArgument(UnaryExpr f)
    {
        bool isEven = f is Cos or Sec or Cosh or Sech or Abs;
        bool isOdd = f is Sin or Tan or Cot or Csc or Sinh or Tanh or Coth or Csch or Asin or Atan or Asinh or Atanh or Sign;
        if (!isEven && !isOdd || !HasNegativeSign(f.Argument))
            return null;

        Expr positive = f.WithChildren([-f.Argument]);
        return isOdd ? -positive : positive;
    }

    // -u, a negative number, a product with a negative coefficient, a quotient with one on top, or
    // a sum of only such terms (the minus that was distributed over it).
    private static bool HasNegativeSign(Expr u) =>
        ConstantFactor(u).Sign < 0 || u is Divide(var n, _) && ConstantFactor(n).Sign < 0 ||
        u is Add or Subtract && AllTermsNegative(u, negated: false);

    // As the terms CollectTerms gives, without building them: the left spine of a long sum in a
    // loop, and out at the first term that isn't negative.
    private static bool AllTermsNegative(Expr sum, bool negated)
    {
        for (; sum is Add or Subtract; sum = sum.Children[0])
            if (!AllTermsNegative(sum.Children[1], negated ^ (sum is Subtract)))
                return false;

        var (k, term) = ExtractCoefficient(sum);
        int sign = (term is Constant c ? k * c.Value : k).Sign;
        return (negated ? -sign : sign) < 0;
    }
}
