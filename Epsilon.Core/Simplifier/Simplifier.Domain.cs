namespace Epsilon.Core;

public static partial class Simplifier
{
    // Domain guards. A rewrite that only enlarges the domain (x/x -> 1 gains x = 0) is
    // allowed in Generic mode, but in Strict mode needs a proof from the assumptions.
    // Generic mode still rejects a literal 0, so 0/0 and similar are never folded.
    private static bool NonZeroForDomain(Expr expr, Assumptions assumptions, SimplifyMode mode) =>
        mode == SimplifyMode.Generic
            ? !(expr is Constant c && c.Value.IsZero)
            : expr.IsProvablyNonZero(assumptions);

    private static bool NonNegativeForDomain(Expr expr, Assumptions assumptions, SimplifyMode mode) =>
        mode == SimplifyMode.Generic
            ? !expr.IsProvablyNegative(assumptions)
            : expr.IsProvablyNonNegative(assumptions);

    private static bool PositiveForDomain(Expr expr, Assumptions assumptions, SimplifyMode mode) =>
        mode == SimplifyMode.Generic
            ? !expr.IsProvablyNonPositive(assumptions)
            : expr.IsProvablyPositive(assumptions);

    // For rules that drop u: 0 * u = 0, u/u = 1, sign(exp(u)) = 1. Like 0/0, a u that is undefined
    // whatever the variables are (1/0, x/0, ln(0)) is never dropped, nor is the condition of a
    // Piecewise; Strict mode also needs u provably defined: 0 * ln(x) keeps x > 0.
    internal static bool DefinedForDomain(Expr expr, Assumptions assumptions, SimplifyMode mode) =>
        ScanConstantParts(expr) is not null &&
        DomainConditions(expr, assumptions, mode).Count == 0;

    // Whether expr has variables, or null when a part of it is undefined whatever they are: a
    // part without variables that has no value (1/0, ln(0), 0^(-1/2)), or x/0. With real, sqrt(-3)
    // is undefined too.
    private static bool? ScanConstantParts(Expr expr, bool real = false)
    {
        bool hasVariables = expr.Children.Length == 0 && expr.HasVariables();
        bool lastHasVariables = false; // of a quotient, the denominator

        foreach (Expr child in expr.Children)
        {
            if (ScanConstantParts(child, real) is not { } childHasVariables)
                return null;

            hasVariables |= childHasVariables;
            lastHasVariables = childHasVariables;
        }

        if (!hasVariables)
            return (real ? RealValue(expr) is { } value && double.IsFinite(value) : HasValue(expr)) ? false : null;

        return expr is Divide(_, var d) && !lastHasVariables && IsZeroValue(d) ? null : true;
    }

    private enum DomainKind { NonZero, NonNegative, Positive, CosNonZero, SinNonZero, Defined }

    // What expr needs to have a real value, besides what the assumptions prove: y != 0 for x/y,
    // x > 0 for ln(x), cos(x) != 0 for tan(x). A part these don't describe, like asin(x), needs
    // itself defined. Parts without variables were checked by ScanConstantParts. Generic mode
    // keeps only what a Piecewise needs: that one of its cases holds.
    private static IReadOnlySet<(DomainKind Kind, Expr Of)> DomainConditions(Expr expr, Assumptions assumptions, SimplifyMode mode)
    {
        if (mode == SimplifyMode.Generic && !HasCases(expr))
            return NoDomainConditions;

        var conditions = new HashSet<(DomainKind, Expr)>();
        AddDomainConditions(expr, assumptions, mode, conditions);
        return conditions;
    }

    private static readonly IReadOnlySet<(DomainKind, Expr)> NoDomainConditions = new HashSet<(DomainKind, Expr)>();

    private static void AddDomainConditions(Expr expr, Assumptions assumptions, SimplifyMode mode, HashSet<(DomainKind, Expr)> conditions)
    {
        if (!HasVariables(expr))
            return;

        switch (expr)
        {
            case not Piecewise when mode == SimplifyMode.Generic:
                break;
            case Variable or Add or Subtract or Multiply or Negate or Exp or Sin or Cos or Atan or Sinh or Cosh or Tanh
                or Asinh or Sech or Abs or Sign or Floor or Ceiling or Round or Min or Max:
                break;
            case Divide(_, var d):
                AddNonZero(d, assumptions, conditions);
                break;
            case Power(var b, Constant e) when e.Value.IsInteger:
                if (e.Value.Sign < 0)
                    AddNonZero(b, assumptions, conditions);
                break;
            case Power(var b, Constant e):
                AddSign(e.Value.Sign > 0 ? DomainKind.NonNegative : DomainKind.Positive, b, assumptions, conditions);
                break;
            case Power(var b, _):
                AddSign(DomainKind.Positive, b, assumptions, conditions);
                break;
            case Sqrt(var a):
                AddSign(DomainKind.NonNegative, a, assumptions, conditions);
                break;
            case NthRoot(var a, Constant n) when n.Value.IsInteger:
                if (n.Value.Numerator.IsEven)
                    AddSign(DomainKind.NonNegative, a, assumptions, conditions);
                break;
            case Ln(var a):
                AddSign(DomainKind.Positive, a, assumptions, conditions);
                break;
            case Tan or Sec:
                conditions.Add((DomainKind.CosNonZero, ((UnaryExpr)expr).Argument));
                break;
            case Cot or Csc:
                conditions.Add((DomainKind.SinNonZero, ((UnaryExpr)expr).Argument));
                break;
            case Coth or Csch:
                AddNonZero(((UnaryExpr)expr).Argument, assumptions, conditions);
                break;
            // What a branch needs, it needs only where it is taken.
            case Piecewise(_, var otherwise):
                if (otherwise is null || expr.Children.Any(child => DomainConditions(child, assumptions, mode).Count > 0))
                    conditions.Add((DomainKind.Defined, expr));
                return;
            default:
                conditions.Add((DomainKind.Defined, expr));
                break;
        }

        foreach (Expr child in expr.Children)
            AddDomainConditions(child, assumptions, mode, conditions);
    }

    // u != 0 as conditions on its factors: x^2 * y != 0 is x != 0 and y != 0, the same as 1/x needs.
    private static void AddNonZero(Expr expr, Assumptions assumptions, HashSet<(DomainKind, Expr)> conditions)
    {
        switch (expr)
        {
            case Multiply(var l, var r):
                AddNonZero(l, assumptions, conditions);
                AddNonZero(r, assumptions, conditions);
                break;
            case Negate or Abs or Sqrt or Divide or Power(_, Constant { Value.Sign: > 0 }):
                AddNonZero(expr.Children[0], assumptions, conditions);
                break;
            default:
                if (HasVariables(expr) && !expr.IsProvablyNonZero(assumptions))
                    conditions.Add((DomainKind.NonZero, expr));
                break;
        }
    }

    private static void AddSign(DomainKind kind, Expr expr, Assumptions assumptions, HashSet<(DomainKind, Expr)> conditions)
    {
        bool proven = kind == DomainKind.Positive ? expr.IsProvablyPositive(assumptions) : expr.IsProvablyNonNegative(assumptions);
        if (!proven)
            conditions.Add((kind, expr));
    }

    // u > 0 also gives u != 0 and u >= 0, and the two together give it.
    private static bool IsImplied((DomainKind Kind, Expr Of) condition, IReadOnlySet<(DomainKind, Expr)> known) =>
        known.Contains(condition) ||
        condition.Kind is DomainKind.NonZero or DomainKind.NonNegative && known.Contains((DomainKind.Positive, condition.Of)) ||
        condition.Kind is DomainKind.Positive && known.Contains((DomainKind.NonZero, condition.Of)) &&
            known.Contains((DomainKind.NonNegative, condition.Of));

    // Whether what the parts need is still needed after a rewrite: in Strict mode
    // (y sqrt(x) + y)/(sqrt(x) + 1) = y only where x >= 0.
    private static bool KeepsDomain(Expr[] parts, Expr after, Assumptions assumptions, SimplifyMode mode)
    {
        if (mode == SimplifyMode.Generic && !Array.Exists(parts, HasCases))
            return true;

        var domain = DomainConditions(after, assumptions, mode);
        return parts.All(part => DomainConditions(part, assumptions, mode).All(condition => IsImplied(condition, domain)));
    }

    private static bool HasVariables(Expr expr) => expr.HasVariables();
}
