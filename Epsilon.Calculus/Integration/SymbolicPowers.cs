using Epsilon.Core;
using Epsilon.Solving;

namespace Epsilon.Calculus;

internal static class SymbolicPowers
{
    // x^(n + 1)/(n + 1) isn't the integral of x^n for n = -1, which has one of its own: own gives
    // it, by a map that puts the value of the symbol in.
    public static Expr WithExceptions(Expr integral, IReadOnlyList<string> variables, Func<Func<Expr, Expr>, Expr> own)
    {
        var exceptions = Exponents(integral, variables).Distinct()
            .SelectMany(exponent => Zeros(exponent, integral))
            .Where(zero => DividesByZero(integral.Substitute(zero.Symbol, zero.Value), variables))
            .Distinct().ToList();
        if (exceptions.Count == 0)
            return integral;

        var branches = new List<PiecewiseBranch>
        {
            new(integral, [.. exceptions.Select(e => new Condition(new Variable(e.Symbol), Comparison.NotEqual, e.Value))]),
        };
        foreach (var (symbol, value) in exceptions)
        {
            try
            {
                branches.Add(new PiecewiseBranch(own(e => Quotients(e.Substitute(symbol, value).Simplify())),
                    new Condition(new Variable(symbol), Comparison.Equal, value)));
            }
            catch (Exception e) when (e is NotSupportedException or InvalidOperationException)
            {
            }
        }

        return branches.Count > exceptions.Count
            ? new Piecewise(branches[..^1], branches[^1].Value).Simplify()
            : new Piecewise(branches).Simplify();
    }

    // a n is 0 for a = 0 and for n = 0, but a + n for n = -a alone: by the symbol that needs no
    // division and stands in the fewest places.
    private static IEnumerable<(string Symbol, Expr Value)> Zeros(Expr exponent, Expr integral)
    {
        var zeros = exponent.GetVariables().Order(StringComparer.Ordinal)
            .SelectMany(symbol => new Equation(exponent, 0).Solve(symbol).Solutions, (symbol, zero) => (Symbol: symbol, zero.Index, zero.Value))
            .Where(zero => zero.Index is null).Select(zero => (zero.Symbol, zero.Value))
            .ToLookup(zero => zero.Value.GetVariables().Count == 0);
        return zeros[true].Concat(zeros[false].GroupBy(zero => zero.Symbol)
            .OrderBy(group => group.Any(zero => zero.Value is Divide)).ThenBy(group => Count(integral, group.Key))
            .FirstOrDefault() ?? Enumerable.Empty<(string, Expr)>());
    }

    private static int Count(Expr e, string symbol) =>
        e is Variable v && v.Name == symbol ? 1 : e.Children.Sum(child => Count(child, symbol));

    private static IEnumerable<Expr> Exponents(Expr e, IReadOnlyList<string> variables)
    {
        IEnumerable<Expr> inside = e.Children.SelectMany(child => Exponents(child, variables));
        return e is Power power && variables.Any(power.Base.DependsOn) && !variables.Any(power.Exponent.DependsOn) && power.Exponent.GetVariables().Count > 0
            ? inside.Append(power.Exponent)
            : inside;
    }

    private static bool DividesByZero(Expr e, IReadOnlyList<string> variables)
    {
        Expr? divisor = e switch
        {
            Divide quotient => quotient.Denominator,
            Power { Exponent: Constant { Value.Sign: < 0 } } power => power.Base,
            _ => null,
        };
        return divisor is not null && !variables.Any(divisor.DependsOn) && divisor.Expand() is Constant { Value.IsZero: true }
            || e.Children.Any(child => DividesByZero(child, variables));
    }

    // sin(x)^-1 as 1/sin(x), the form that the table has.
    private static Expr Quotients(Expr e) => e.MapChildren(Quotients) switch
    {
        Power { Exponent: Constant { Value: { Sign: < 0 } k } } power => 1 / new Power(power.Base, -k),
        var other => other,
    };
}
