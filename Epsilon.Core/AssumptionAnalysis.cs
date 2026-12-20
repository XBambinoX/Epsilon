namespace Epsilon.Core;

/// <summary>
/// Bridges Assumptions (which are keyed by variable name) to arbitrary Expr subtrees,
/// so simplification rules can ask "is this whole expression provably nonzero/positive?"
/// rather than only "is this one variable nonzero?".
///
/// Conservative by design: if it can't prove something, it returns false rather than
/// guessing - a missed simplification is always safer than an incorrect one.
/// </summary>
public static class AssumptionAnalysis
{
    private static bool IsOddInteger(Rational value) => value.IsInteger && value.Numerator % 2 != 0;
    private static bool IsEvenInteger(Rational value) => value.IsInteger && value.Numerator % 2 == 0;

    // A sum is > 0 if no term is below 0 and one is above. One pass over the left spine: proving
    // it for every l of l + r on the way down took time growing with the square of the length.
    private static bool AllTerms(Expr sum, Assumptions assumptions, bool above, bool orZero)
    {
        bool proven = orZero;
        while (true)
        {
            Expr term = sum is Add or Subtract ? sum.Children[1] : sum;
            bool termAbove = sum is Subtract ? !above : above;

            if (!proven && (termAbove ? term.IsProvablyPositive(assumptions) : term.IsProvablyNegative(assumptions)))
                proven = true;
            else if (!(termAbove ? term.IsProvablyNonNegative(assumptions) : term.IsProvablyNonPositive(assumptions)))
                return false;

            if (ReferenceEquals(term, sum))
                return proven;
            sum = sum.Children[0];
        }
    }

    // A product has a sign if every factor has one, and each factor below 0 turns it around. One
    // pass too: asking every l of l * r for both signs took time exponential in the length.
    private static bool AllFactors(Expr product, Assumptions assumptions, bool above, bool orZero)
    {
        bool isZero = false;
        while (true)
        {
            Expr factor = product is Multiply ? product.Children[1] : product;
            bool factorAbove = orZero ? factor.IsProvablyNonNegative(assumptions) : factor.IsProvablyPositive(assumptions);
            bool factorBelow = orZero ? factor.IsProvablyNonPositive(assumptions) : factor.IsProvablyNegative(assumptions);

            if (!factorAbove && !factorBelow)
                return false;
            if (factorAbove && factorBelow)
                isZero = true;
            else if (factorBelow)
                above = !above;

            if (ReferenceEquals(factor, product))
                return above || isZero;
            product = product.Children[0];
        }
    }

    private static bool AllValues(Piecewise piecewise, Assumptions assumptions, Func<Expr, Assumptions, bool> holds) =>
        piecewise.Branches.All(branch => holds(branch.Value, assumptions)) &&
        (piecewise.Otherwise is null || holds(piecewise.Otherwise, assumptions));

    /// <summary>Whether the assumptions prove <paramref name="expr"/> ≠ 0 everywhere it is defined. False means "not proven", not "zero".</summary>
    public static bool IsProvablyNonZero(this Expr expr, Assumptions assumptions) => expr switch
    {
        _ when assumptions.Prove(expr, Comparison.NotEqual) => true,
        Constant c => !c.Value.IsZero,
        Variable v => assumptions.IsNonZero(v.Name),
        Pi => true,
        EulerNumber => true,
        Exp(_) => true,
        Negate(var a) => a.IsProvablyNonZero(assumptions),
        Abs(var a) => a.IsProvablyNonZero(assumptions),
        Multiply(var l, var r) => l.IsProvablyNonZero(assumptions) && r.IsProvablyNonZero(assumptions),
        Divide(var n, var d) => n.IsProvablyNonZero(assumptions) && d.IsProvablyNonZero(assumptions),
        Power(var b, _) => b.IsProvablyNonZero(assumptions),
        Sqrt(var a) => a.IsProvablyNonZero(assumptions),
        NthRoot(var a, _) => a.IsProvablyNonZero(assumptions),
        Piecewise p => AllValues(p, assumptions, IsProvablyNonZero),
        _ => expr.IsProvablyPositive(assumptions) || expr.IsProvablyNegative(assumptions)
    };

    /// <summary>Whether the assumptions prove <paramref name="expr"/> &gt; 0. False means "not proven".</summary>
    public static bool IsProvablyPositive(this Expr expr, Assumptions assumptions) => expr switch
    {
        _ when assumptions.Prove(expr, Comparison.Greater) => true,
        Constant c => c.Value.Sign > 0,
        Variable v => assumptions.IsPositive(v.Name),
        Pi => true,
        EulerNumber => true,
        Exp(_) => true,
        Cosh(_) => true,
        Sech(_) => true,
        Negate(var a) => a.IsProvablyNegative(assumptions),
        Abs(var a) => a.IsProvablyNonZero(assumptions),
        Add or Subtract => AllTerms(expr, assumptions, above: true, orZero: false),
        Multiply => AllFactors(expr, assumptions, above: true, orZero: false),
        Divide(var n, var d) =>
            (n.IsProvablyPositive(assumptions) && d.IsProvablyPositive(assumptions)) ||
            (n.IsProvablyNegative(assumptions) && d.IsProvablyNegative(assumptions)),
        Power(var b, Constant e) when IsEvenInteger(e.Value) => b.IsProvablyNonZero(assumptions),
        Power(var b, Constant e) when IsOddInteger(e.Value) => b.IsProvablyPositive(assumptions),
        Power(var b, _) => b.IsProvablyPositive(assumptions),
        Sqrt(var a) => a.IsProvablyPositive(assumptions),
        NthRoot(var a, Constant n) when IsOddInteger(n.Value) => a.IsProvablyPositive(assumptions),
        Piecewise p => AllValues(p, assumptions, IsProvablyPositive),
        _ => false
    };

    /// <summary>Whether the assumptions prove <paramref name="expr"/> ≥ 0. False means "not proven".</summary>
    public static bool IsProvablyNonNegative(this Expr expr, Assumptions assumptions) => expr switch
    {
        _ when assumptions.Prove(expr, Comparison.GreaterOrEqual) => true,
        Constant c => c.Value.Sign >= 0,
        Variable v => assumptions.IsNonNegative(v.Name),
        Pi => true,
        EulerNumber => true,
        Exp(_) => true,
        Negate(var a) => a.IsProvablyNonPositive(assumptions),
        Abs(_) => true,
        Add or Subtract => AllTerms(expr, assumptions, above: true, orZero: true),
        Multiply => AllFactors(expr, assumptions, above: true, orZero: true),
        Divide(var n, var d) =>
            (n.IsProvablyNonNegative(assumptions) && d.IsProvablyPositive(assumptions)) ||
            (n.IsProvablyNonPositive(assumptions) && d.IsProvablyNegative(assumptions)),
        Power(_, Constant e) when IsEvenInteger(e.Value) => true,
        Power(var b, Constant e) when IsOddInteger(e.Value) => b.IsProvablyNonNegative(assumptions),
        Power(var b, _) => b.IsProvablyNonNegative(assumptions),
        Sqrt(_) => true,
        NthRoot(_, Constant n) when IsEvenInteger(n.Value) => true,
        NthRoot(var a, _) => a.IsProvablyNonNegative(assumptions),
        Piecewise p => AllValues(p, assumptions, IsProvablyNonNegative),
        _ => expr.IsProvablyPositive(assumptions)
    };

    /// <summary>Whether the assumptions prove <paramref name="expr"/> ≤ 0. False means "not proven".</summary>
    public static bool IsProvablyNonPositive(this Expr expr, Assumptions assumptions) => expr switch
    {
        _ when assumptions.Prove(expr, Comparison.LessOrEqual) => true,
        Constant c => c.Value.Sign <= 0,
        Variable v => assumptions.IsNonPositive(v.Name),
        Negate(var a) => a.IsProvablyNonNegative(assumptions),
        Add or Subtract => AllTerms(expr, assumptions, above: false, orZero: true),
        Multiply => AllFactors(expr, assumptions, above: false, orZero: true),
        Divide(var n, var d) =>
            (n.IsProvablyNonNegative(assumptions) && d.IsProvablyNegative(assumptions)) ||
            (n.IsProvablyNonPositive(assumptions) && d.IsProvablyPositive(assumptions)),
        // Odd integer exponent (any sign): sign of the result follows the base.
        Power(var b, Constant e) when IsOddInteger(e.Value) => b.IsProvablyNonPositive(assumptions),
        NthRoot(var a, Constant n) when IsOddInteger(n.Value) => a.IsProvablyNonPositive(assumptions),
        Piecewise p => AllValues(p, assumptions, IsProvablyNonPositive),
        _ => expr.IsProvablyNegative(assumptions)
    };

    /// <summary>Whether the assumptions prove <paramref name="expr"/> &lt; 0. False means "not proven".</summary>
    public static bool IsProvablyNegative(this Expr expr, Assumptions assumptions) => expr switch
    {
        _ when assumptions.Prove(expr, Comparison.Less) => true,
        Constant c => c.Value.Sign < 0,
        Variable v => assumptions.IsNegative(v.Name),
        Negate(var a) => a.IsProvablyPositive(assumptions),
        Add or Subtract => AllTerms(expr, assumptions, above: false, orZero: false),
        Multiply => AllFactors(expr, assumptions, above: false, orZero: false),
        Divide(var n, var d) =>
            (n.IsProvablyPositive(assumptions) && d.IsProvablyNegative(assumptions)) ||
            (n.IsProvablyNegative(assumptions) && d.IsProvablyPositive(assumptions)),

        Power(var b, Constant e) when IsOddInteger(e.Value) => b.IsProvablyNegative(assumptions),
        NthRoot(var a, Constant n) when IsOddInteger(n.Value) => a.IsProvablyNegative(assumptions),
        Piecewise p => AllValues(p, assumptions, IsProvablyNegative),
        _ => false
    };
}