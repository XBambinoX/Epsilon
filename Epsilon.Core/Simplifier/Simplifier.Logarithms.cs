namespace Epsilon.Core;

public static partial class Simplifier
{
    // a = c ln(u) with exactly one logarithm among the factors: -ln(2), ln(x)*y, ln(2)/2.
    private static (Expr Of, Expr Times)? LogarithmMultiple(Expr a) => a switch
    {
        Ln(var u) => (u, 1),
        Negate(var t) when LogarithmMultiple(t) is var (u, c) => (u, -c),
        Divide(var t, var d) when LogarithmMultiple(t) is var (u, c) => (u, c / d),
        Multiply(var l, var r) => (LogarithmMultiple(l), LogarithmMultiple(r)) switch
        {
            (var (u, c), null) => (u, c * r),
            (null, var (u, c)) => (u, l * c),
            _ => null,
        },
        _ => null,
    };

    // exp(a) with the logarithms taken out: exp(c ln(u)) = u^c, and of a sum the terms c ln(u) for
    // numbers c, exp(x + 2ln(y)) = exp(x) * y^2. Undoes ln(exp(x) * y) = x + ln(y) inside
    // exp(ln(exp(x) * y)), and exp(x - ln(exp(x) + 1)) = exp(x) / (exp(x) + 1).
    private static Expr? WithoutLogarithms(Expr a, Context context)
    {
        if (LogarithmMultiple(a) is var (of, times))
            return !PositiveForDomain(of, context) ? null : IsOne(times) ? of : of.Pow(times);
        if (a is not (Add or Subtract))
            return null;

        var rest = new List<(Rational, Expr)>();
        var top = new List<Expr>();
        var bottom = new List<Expr>();
        Rational number = Rational.Zero;
        foreach (var (coefficient, term) in CollectTerms(a, term => term))
        {
            if (term is Constant c)
                number += coefficient * c.Value;
            // Only numbers times a logarithm, like SymPy: exp(1 + x ln(2)) stays, and so do the
            // forms that Calculus Gruntz expands in, exp(-x + exp(w) ln(1/w)).
            else if (term is Ln(var u) && PositiveForDomain(u, context))
            {
                // exp(x - ln(y)) = exp(x) / y, not exp(x) * y^-1.
                Rational scale = coefficient.Abs();
                Expr power = scale.IsOne ? u : u.Pow(scale);
                (coefficient.Sign < 0 ? bottom : top).Add(power);
            }
            else
                rest.Add((coefficient, term));
        }
        if (top.Count == 0 && bottom.Count == 0)
            return null;

        if (rest.Count > 0 || !number.IsZero)
            top.Insert(0, new Exp(BuildSum(rest, number)));
        return Quotient(top, bottom);
    }

    // The exponent of a power of e; null for anything else.
    private static Expr? ExponentOfE(Expr factor) => factor switch
    {
        Exp(var u) => u,
        Power(EulerNumber, var u) => u,
        EulerNumber => 1,
        Sqrt(EulerNumber) => Half,
        Sqrt(Exp(var u)) => Scaled(u, Half),
        Power(Exp(var u), Constant k) => Scaled(u, k.Value),
        Power(Exp(var u), var k) => k * u,
        _ => null,
    };

    private static Expr Scaled(Expr u, Rational k) =>
        u is Constant c ? c.Value * k : k * u;

    // ln(a) with the powers of e of a product or quotient taken out: ln(exp(x) * y / e) =
    // x - 1 + ln(y), ln(exp(x) / y) = x - ln(y). exp(u) > 0 for real u, so both sides are defined
    // at the same points.
    private static Expr? ExponentialsOutside(Expr a)
    {
        Expr? sum = null;
        var top = new List<Expr>();
        var bottom = new List<Expr>();
        bool negative = SplitFactors(a, below: false, nested: true, (factor, below) =>
        {
            if (ExponentOfE(factor) is not { } u)
                (below ? bottom : top).Add(factor);
            else if (below)
                sum = sum is null ? -u : sum - u;
            else
                sum = sum is null ? u : sum + u;
        });

        if (sum is null)
            return null;
        if (top.Count == 0 && bottom.Count > 0)
            return sum - new Ln(Signed(Product(bottom)));
        return top.Count > 0 || negative ? sum + new Ln(Signed(Quotient(top, bottom))) : sum;

        Expr Signed(Expr e) => negative ? -e : e;
    }

    // Higher powers aren't looked for in ln(r^k), nor merged into one logarithm.
    private const int MaxLogarithmPower = 64;
    private const int MaxMergedLogarithmPower = 16;

    // ln(1/2) = -ln(2), ln(9) = 2ln(3), ln(4/9) = 2ln(2/3); ln(2/3) and ln(6) stay.
    private static Expr? LogarithmOfRational(Rational q)
    {
        if (q.Sign <= 0 || q.IsOne)
            return null;
        if (q.Numerator.IsOne)
            return -new Ln(new Rational(q.Denominator));

        long bits = Math.Max(q.Numerator.GetBitLength(), q.Denominator.GetBitLength());
        for (int k = (int)Math.Min(MaxLogarithmPower, bits); k >= 2; k--)
            if (TryExactRoot(q, k, out Rational root))
                return k * new Ln(root);
        return null;
    }

    // a ln(p) + b ln(q) = a ln(p q^(b/a)) for numbers p, q > 0 where b is a multiple of a:
    // (1/2) ln(1/2) - (1/2) ln(1/3) = (1/2) ln(3/2), ln(6) - ln(2) - ln(3) = 0.
    private static void MergeLogarithms(List<(Rational Coefficient, Expr Term)> terms)
    {
        var logs = new List<int>();
        for (int i = 0; i < terms.Count; i++)
            if (terms[i].Term is Ln(Constant { Value.Sign: > 0 }))
                logs.Add(i);
        if (logs.Count < 2)
            return;

        Rational unit = logs.Select(i => terms[i].Coefficient.Abs()).Min();
        Rational product = Rational.One;
        foreach (int i in logs)
        {
            Rational ratio = terms[i].Coefficient / unit;
            if (!ratio.IsInteger || ratio.Abs() > MaxMergedLogarithmPower)
                return;
            product *= ((Constant)((Ln)terms[i].Term).Argument).Value.Pow((int)ratio.Numerator);
        }

        for (int j = logs.Count - 1; j >= 1; j--)
            terms.RemoveAt(logs[j]);
        if (product.IsOne)
            terms.RemoveAt(logs[0]);
        else
            terms[logs[0]] = (unit, new Ln(product));
    }

    // ln(A) and ln(B) of sums of numbers times powers of e with A = e^k B add up as
    // ln(e^m N) = m + ln(N), N with the lowest power e^0: ln(exp(-1) + 1) - ln(e + 1) = -1.
    // A logarithm without a partner keeps its form.
    private static void MergeExponentialLogarithms(List<(Rational Coefficient, Expr Term)> terms, ref Rational constant)
    {
        if (terms.Count(static t => t.Term is Ln(Add or Subtract)) < 2)
            return;

        var groups = new Dictionary<Expr, List<(int Index, Rational Shift)>>();
        for (int i = 0; i < terms.Count; i++)
            if (terms[i].Term is Ln(var sum and (Add or Subtract)) && ExponentialSum(sum) is var (normal, shift))
            {
                if (!groups.TryGetValue(normal, out var members))
                    groups[normal] = members = [];
                members.Add((i, shift));
            }

        var removed = new HashSet<int>();
        foreach (var (normal, members) in groups)
        {
            if (members.Count < 2)
                continue;
            Rational total = Rational.Zero;
            Expr log = new Ln(normal);
            foreach (var (index, shift) in members)
            {
                total += terms[index].Coefficient;
                constant += terms[index].Coefficient * shift;
                if (shift.IsZero)
                    log = terms[index].Term;
            }
            terms[members[0].Index] = (total, log);
            removed.UnionWith(members.Skip(1).Select(m => m.Index));
            if (total.IsZero)
                removed.Add(members[0].Index);
        }
        RemoveTerms(terms, removed);
    }

    // A sum of numbers times e^q for rational q as e^m N, N with e^0 as its lowest power.
    private static (Expr Normal, Rational Shift)? ExponentialSum(Expr sum)
    {
        var powers = new SortedDictionary<Rational, Rational>();
        foreach (var (coefficient, term) in CollectTerms(sum, term => term))
        {
            var (exponent, factor) = term is Constant c ? (0, coefficient * c.Value) : ((ExponentOfE(term) as Constant)?.Value, coefficient);
            if (exponent is not { } q)
                return null;
            powers[q] = powers.GetValueOrDefault(q) + factor;
        }

        var nonzero = powers.Where(p => !p.Value.IsZero).ToList();
        if (nonzero.Count < 2)
            return null;
        Rational lowest = nonzero[0].Key;
        var parts = nonzero.Skip(1).Select(p => (p.Value, (Expr)new Exp(p.Key - lowest))).ToList();
        return (BuildSum(parts, nonzero[0].Value), lowest);
    }
}
