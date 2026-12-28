using Epsilon.Core;

namespace Epsilon.Calculus;

/// <summary>Definite integrals computed exactly, from an antiderivative.</summary>
public static class ExactIntegrationExtensions
{
    extension(Expr expr)
    {
        /// <summary>
        /// The exact definite integral by the expression's only variable from <paramref name="a"/>
        /// to <paramref name="b"/>. See <see cref="IntegrateExact(Expr, string, Expr, Expr)"/>.
        /// </summary>
        /// <exception cref="ArgumentException">A limit isn't a real number.</exception>
        /// <exception cref="InvalidOperationException">
        /// The expression has more than one variable, or the integral diverges or doesn't exist,
        /// as for the overload with the variable.
        /// </exception>
        /// <exception cref="NotSupportedException">The integral isn't found.</exception>
        public Expr IntegrateExact(Expr a, Expr b) => expr.IntegrateExact(OnlyVariable(expr), a, b);

        /// <summary>
        /// The exact definite integral by the expression's only variable from <paramref name="a"/>
        /// to <paramref name="b"/>, either of which may be infinite. See
        /// <see cref="IntegrateExact(Expr, string, double, double)"/>.
        /// </summary>
        /// <exception cref="ArgumentException">A limit is NaN.</exception>
        /// <exception cref="InvalidOperationException">
        /// The expression has more than one variable, or the integral diverges or doesn't exist.
        /// </exception>
        /// <exception cref="NotSupportedException">The integral isn't found.</exception>
        public Expr IntegrateExact(double a, double b) => expr.IntegrateExact(OnlyVariable(expr), a, b);

        /// <summary>
        /// The exact definite integral by the expression's only variable from <paramref name="a"/>
        /// to <paramref name="b"/>, which may be infinite. See
        /// <see cref="IntegrateExact(Expr, string, Expr, double)"/>.
        /// </summary>
        /// <exception cref="ArgumentException">A limit isn't a real number.</exception>
        /// <exception cref="InvalidOperationException">
        /// The expression has more than one variable, or the integral diverges or doesn't exist.
        /// </exception>
        /// <exception cref="NotSupportedException">The integral isn't found.</exception>
        public Expr IntegrateExact(Expr a, double b) => expr.IntegrateExact(OnlyVariable(expr), a, b);

        /// <summary>
        /// The exact definite integral by the expression's only variable from <paramref name="a"/>,
        /// which may be infinite, to <paramref name="b"/>. See
        /// <see cref="IntegrateExact(Expr, string, double, Expr)"/>.
        /// </summary>
        /// <exception cref="ArgumentException">A limit isn't a real number.</exception>
        /// <exception cref="InvalidOperationException">
        /// The expression has more than one variable, or the integral diverges or doesn't exist.
        /// </exception>
        /// <exception cref="NotSupportedException">The integral isn't found.</exception>
        public Expr IntegrateExact(double a, Expr b) => expr.IntegrateExact(OnlyVariable(expr), a, b);

        /// <summary>
        /// The definite integral by <paramref name="variable"/> from <paramref name="a"/> to
        /// <paramref name="b"/>, exact: F(b) - F(a) for the antiderivative F that
        /// <c>Integrate(variable)</c> finds, so <c>1/(1 + x^2)</c> from 0 to 1 is pi/4. Where F
        /// jumps between the limits while the integrand doesn't, the jumps are taken off, and where
        /// F is undefined at a limit, its limit there is taken: <c>ln(x)</c> from 0 to 1 is -1.
        /// The integral of an odd integrand over an interval symmetric about 0 is 0 where the
        /// integrand is bounded, with an antiderivative or without, and a piecewise integrand is
        /// integrated apart between the points where its cases meet. Other variables are constants,
        /// and the limits may have them where F is continuous everywhere.
        /// </summary>
        /// <exception cref="ArgumentException">
        /// A limit depends on <paramref name="variable"/> or isn't a real number.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// The integral diverges, as 1/x from -1 to 1 does, or the integrand isn't real or defined
        /// on a part of the interval.
        /// </exception>
        /// <exception cref="NotSupportedException">
        /// No antiderivative was found, the limit of the antiderivative at a point where it is
        /// undefined isn't found, or where it is undefined depends on another variable.
        /// </exception>
        public Expr IntegrateExact(string variable, Expr a, Expr b) => Integral(expr, variable, Finite(a, variable), Finite(b, variable));

        /// <summary>
        /// The exact definite integral by <paramref name="variable"/> from <paramref name="a"/> to
        /// <paramref name="b"/>, either of which may be <see cref="double.PositiveInfinity"/> or
        /// <see cref="double.NegativeInfinity"/>: <c>exp(-x)</c> from 0 to inf is 1, the limit of
        /// the antiderivative there. Without an elementary antiderivative, the classic integrals
        /// come from a table: <c>exp(-x^2)</c> over the line is sqrt(pi), and <c>sin(x)/x</c> from 0
        /// to inf is pi/2. A finite limit is the decimal it prints as. See
        /// <see cref="IntegrateExact(Expr, string, Expr, Expr)"/>.
        /// </summary>
        /// <exception cref="ArgumentException">A limit is NaN.</exception>
        /// <exception cref="InvalidOperationException">
        /// The integral diverges, as 1/x from 1 to inf does, or the integrand isn't real on a part
        /// of the interval.
        /// </exception>
        /// <exception cref="NotSupportedException">
        /// No antiderivative or limit of it is found, as where it oscillates at an infinite limit,
        /// or where it is undefined depends on another variable.
        /// </exception>
        public Expr IntegrateExact(string variable, double a, double b) => Integral(expr, variable, Infinite(a), Infinite(b));

        /// <summary>
        /// The exact definite integral by <paramref name="variable"/> from <paramref name="a"/> to
        /// <paramref name="b"/>, which may be <see cref="double.PositiveInfinity"/> or
        /// <see cref="double.NegativeInfinity"/>. See
        /// <see cref="IntegrateExact(Expr, string, double, double)"/>.
        /// </summary>
        /// <exception cref="ArgumentException">
        /// A limit depends on <paramref name="variable"/>, isn't a real number or is NaN.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// The integral diverges, or the integrand isn't real on a part of the interval.
        /// </exception>
        /// <exception cref="NotSupportedException">The integral isn't found.</exception>
        public Expr IntegrateExact(string variable, Expr a, double b) => Integral(expr, variable, Finite(a, variable), Infinite(b));

        /// <summary>
        /// The exact definite integral by <paramref name="variable"/> from <paramref name="a"/>,
        /// which may be <see cref="double.PositiveInfinity"/> or
        /// <see cref="double.NegativeInfinity"/>, to <paramref name="b"/>. See
        /// <see cref="IntegrateExact(Expr, string, double, double)"/>.
        /// </summary>
        /// <exception cref="ArgumentException">
        /// A limit depends on <paramref name="variable"/>, isn't a real number or is NaN.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// The integral diverges, or the integrand isn't real on a part of the interval.
        /// </exception>
        /// <exception cref="NotSupportedException">The integral isn't found.</exception>
        public Expr IntegrateExact(string variable, double a, Expr b) => Integral(expr, variable, Infinite(a), Finite(b, variable));
    }

    private static string OnlyVariable(Expr expr)
    {
        ArgumentNullException.ThrowIfNull(expr);
        return expr.GetVariables().Count == 0 ? "x" : expr.GetSingleVariable();
    }

    private static Expr Integral(Expr expr, string variable, Bound a, Bound b)
    {
        ArgumentNullException.ThrowIfNull(expr);
        ArgumentNullException.ThrowIfNull(variable);
        return new Definite(expr.Simplify(), variable, a, b).Value();
    }

    private static Bound Finite(Expr limit, string variable)
    {
        ArgumentNullException.ThrowIfNull(limit);
        if (limit.DependsOn(variable))
            throw new ArgumentException($"The limit of integration {limit.Print()} depends on {variable}.");

        Expr simplified = limit.Simplify();
        if (simplified.GetVariables().Count > 0)
            return new Bound(simplified, double.NaN);

        double value;
        try
        {
            value = simplified.Evaluate();
        }
        catch (InvalidOperationException)
        {
            value = double.NaN;
        }

        return double.IsFinite(value)
            ? new Bound(simplified, value)
            : throw new ArgumentException($"The limit of integration {limit.Print()} isn't a real number.");
    }

    private static Bound Infinite(double limit) => double.IsNaN(limit)
        ? throw new ArgumentException("A limit of integration is NaN.")
        : double.IsFinite(limit) ? new Bound(new Constant(limit), new Constant(limit).Evaluate()) : new Bound(null, limit);

    // A limit of integration: exact, with its value where it has no symbols (NaN where it has), or
    // inf or -inf.
    private readonly record struct Bound(Expr? Exact, double Value)
    {
        public bool IsInfinite => Exact is null;

        public string Print() => Exact?.Print() ?? (Value > 0 ? "inf" : "-inf");
    }

    private sealed class Definite(Expr f, string variable, Bound a, Bound b)
    {
        private string Integral => $"The integral of {f.Print()} from {a.Print()} to {b.Print()}";

        public Expr Value()
        {
            if (a.IsInfinite || b.IsInfinite ? a == b : (b.Exact! - a.Exact!).Simplify() is Constant { Value.IsZero: true })
                return 0;

            bool numeric = !double.IsNaN(a.Value) && !double.IsNaN(b.Value);
            var (low, high, sign) = numeric && a.Value > b.Value ? (b, a, -1) : (a, b, 1);
            if (Cases.In(f, variable))
            {
                if (((numeric ? ByCases(low, high, sign) : null) ?? Continued()) is { } value)
                    return Tidied(value);
            }

            if (numeric && f.GetVariables().All(name => name == variable) && !ComplexParts.HasImaginaryUnit(f))
                CheckReal(low, high);

            bool symmetric = a.IsInfinite || b.IsInfinite
                ? a.Value == -b.Value
                : (a.Exact! + b.Exact!).Simplify() is Constant { Value.IsZero: true };
            if (symmetric && Odd() && Bounded(low, high, numeric) && (!a.IsInfinite || Decays()))
                return 0;

            Expr antiderivative;
            try
            {
                antiderivative = f.Integrate(variable);
            }
            catch (NotSupportedException)
            {
                if ((numeric ? Classic(low, high) : null) is { } classic)
                    return Tidied(sign * classic);
                if ((Unfolded() ?? Termwise()) is { } total)
                    return total;
                throw;
            }

            if (Cases.In(antiderivative, variable) && Unfolded() is { } unfolded)
                return unfolded;

            try
            {
                return Cases.Each(antiderivative, variable, part => Difference(part, low, high, sign, numeric));
            }
            catch (NotSupportedException e) when (e.InnerException?.InnerException is Gruntz.UnknownSign && Unsigned(antiderivative) is { } unsigned)
            {
                return Cases.Each(unsigned, variable, part => Difference(part, low, high, sign, numeric));
            }
        }

        // An integrand that is the same for a and -a has the integral for abs(a), whose sign is known.
        private Expr? Unsigned(Expr antiderivative)
        {
            var even = f.GetVariables().Where(name => name != variable && f.Substitute(name, -new Variable(name)).Simplify().Equals(f)).ToList();
            return even.Count == 0 ? null : even.Aggregate(antiderivative, (e, name) => e.Substitute(name, new Abs(new Variable(name))));
        }

        // F(b) - F(a) less the jumps of F between them.
        private Expr Difference(Expr antiderivative, Bound low, Bound high, int sign, bool numeric)
        {
            var parts = Parts(antiderivative);
            var symbols = parts.SelectMany(part => part.GetVariables()).Where(name => name != variable)
                .Concat(numeric || parts.Count == 0 ? [] : new[] { a.Exact, b.Exact }.OfType<Expr>().SelectMany(end => end.GetVariables()))
                .Distinct().ToList();
            if (symbols.Count > 0)
                throw new NotSupportedException(
                    $"{Integral} isn't found: whether its antiderivative {antiderivative.Print()} is undefined or jumps between the limits depends on {string.Join(", ", symbols)}.");

            if (!numeric)
                return Tidied(At(antiderivative, b) - At(antiderivative, a));

            Expr sum = End(antiderivative, high, -1) - End(antiderivative, low, 1);
            foreach (IntegrationPoint point in Inside(antiderivative, low, high))
            {
                // At a decimal next to a pole the antiderivative is finite.
                if (point.Approximate)
                    throw new NotSupportedException(FormattableString.Invariant(
                        $"{Integral} isn't found: its antiderivative {antiderivative.Print()} may be undefined at {variable} = {point.Value}, a point that isn't found exactly."));

                var at = new Bound(point.Exact, point.Value);
                Expr left = OneSided(antiderivative, at, -1), right = OneSided(antiderivative, at, 1);
                if (Tidied(left - right) is var jump && !Negligible(jump, left))
                    sum += jump;
            }

            return Tidied(sign * sum);
        }

        // The sum over the stretches between the points where the cases meet, null where those
        // aren't found.
        private Expr? ByCases(Bound low, Bound high, int sign)
        {
            if (Cases.Split(f, variable, low.Exact, high.Exact) is not { } stretches)
                return null;

            try
            {
                Expr sum = 0;
                foreach (var (from, to, value, _, _) in stretches)
                {
                    Bound start = from is null ? low : Finite(from, variable), end = to is null ? high : Finite(to, variable);
                    if (value is null)
                        throw new InvalidOperationException($"{Integral} doesn't exist: the integrand isn't defined from {start.Print()} to {end.Print()}.");
                    sum += Cases.Each(value, variable, part => new Definite(part, variable, start, end).Value());
                }

                return sign * sum;
            }
            catch (NotSupportedException)
            {
                if (Termwise() is { } total)
                    return total;
                throw;
            }
        }

        // With abs, sign, min and max as cases, which have integrals where the whole has none.
        private Expr? Unfolded()
        {
            Expr unfolded = Cases.Unfolded(f, variable);
            try
            {
                return Cases.In(unfolded, variable) && !Cases.In(f, variable) ? new Definite(unfolded, variable, a, b).Value() : null;
            }
            catch (NotSupportedException)
            {
                return null;
            }
        }

        // F(b) - F(a) for an antiderivative F without jumps, wherever the symbols put the limits
        // and the points where the cases meet; null where F may be undefined somewhere.
        private Expr? Continued()
        {
            if (Cases.Integrals(f, variable) is not { } integrals || integrals.Any(stretch => stretch.Value is null || Parts(stretch.Value).Count > 0))
                return null;

            Expr whole = Cases.Joined(integrals, variable);
            Expr At(Bound end) => end.IsInfinite
                ? Cases.Each(integrals[end.Value > 0 ? ^1 : 0].Value!, variable, part => OneSided(part, end, 0))
                : whole.Substitute(variable, end.Exact!);
            return At(b) - At(a);
        }

        // The integrals without an elementary antiderivative that are known over the line, the
        // half-line from 0, (-inf, 0] by x -> -x, [0, 1], [0, pi/2] and [0, pi], and an even
        // integrand over the line as twice that over the half-line and back.
        private Expr? Classic(Bound low, Bound high)
        {
            bool Zero(Bound end) => end.Exact is Constant { Value.IsZero: true };
            bool At(Bound end, Expr point) => !end.IsInfinite && (end.Exact! - point).Simplify() is Constant { Value.IsZero: true };
            Expr? HalfLine(Expr g) => ClassicIntegrals.HalfLine(g, variable) ?? (Even(g) && ClassicIntegrals.Line(g, variable) is { } line ? line / 2 : null);

            try
            {
                if (low.IsInfinite && high.IsInfinite)
                    return ClassicIntegrals.Line(f, variable) ?? (Even(f) && HalfLine(f) is { } half ? 2 * half : null);
                if (Zero(low) && high.IsInfinite)
                    return HalfLine(f);
                if (low.IsInfinite && Zero(high))
                    return HalfLine(f.Substitute(variable, -new Variable(variable)).Simplify());
                if (Zero(low) && At(high, 1))
                    return ClassicIntegrals.Unit(f, variable);
                if (Zero(low) && At(high, new Pi() / 2))
                    return ClassicIntegrals.LogSine(f, variable, wholeTurn: false);
                if (Zero(low) && At(high, new Pi()))
                    return ClassicIntegrals.LogSine(f, variable, wholeTurn: true);
                return null;
            }
            catch (Gruntz.UnknownSign e)
            {
                throw new NotSupportedException($"{Integral} isn't found: it depends on the sign of {e.Constant.Print()}.", e);
            }
        }

        // A sum term by term, where each term converges.
        private Expr? Termwise()
        {
            var terms = new List<Expr>();
            Terms(f, false, terms);
            if (terms.Count < 2)
                return null;

            try
            {
                return Tidied(terms.Aggregate((Expr)0, (sum, term) => sum + new Definite(term.Simplify(), variable, a, b).Value()));
            }
            catch (Exception e) when (e is InvalidOperationException or NotSupportedException)
            {
                return null;
            }
        }

        private bool Even(Expr g)
        {
            Expr difference = g.Substitute(variable, -new Variable(variable)).Simplify() - g;
            return difference.Simplify() is Constant { Value.IsZero: true } || difference.Expand().Simplify() is Constant { Value.IsZero: true };
        }

        private List<Expr> Parts(Expr e) =>
            [.. Breakpoints.SingularParts(e, variable, double.NaN, double.NaN).Where(part => part.DependsOn(variable) && !IsNeverZero(part))];

        // x^2 + a^2 and products and powers of such, with symbols other than 0.
        private bool IsNeverZero(Expr e)
        {
            if (e is Multiply or Sqrt or Power { Exponent: Constant })
                return e.Children.All(part => !part.DependsOn(variable) || IsNeverZero(part));

            var terms = new List<Expr>();
            Terms(e, negated: false, terms);
            return terms.All(term => SymbolicSign.Of(term) == 1) && terms.Any(term => !term.DependsOn(variable));
        }

        // The integrand is real or not all the way between the points where it is undefined.
        private void CheckReal(Bound low, Bound high)
        {
            double[] ends = [low.Value, .. Inside(f, low, high).Select(point => point.Value), high.Value];
            for (int i = 0; i + 1 < ends.Length; i++)
            {
                double p = ends[i], q = ends[i + 1];
                double middle = double.IsInfinity(p) && double.IsInfinity(q) ? 0
                    : double.IsInfinity(p) ? q - Math.Max(1, Math.Abs(q))
                    : double.IsInfinity(q) ? p + Math.Max(1, Math.Abs(p))
                    : p / 2 + q / 2;
                if (double.IsNaN(f.Evaluate((variable, middle))))
                    throw new InvalidOperationException(FormattableString.Invariant(
                        $"{Integral} doesn't exist: the integrand isn't real at {variable} = {middle}."));
            }
        }

        private bool Odd()
        {
            Expr sum = f.Substitute(variable, -new Variable(variable)).Simplify() + f;
            return sum.Simplify() is Constant { Value.IsZero: true } || sum.Expand().Simplify() is Constant { Value.IsZero: true };
        }

        // Where the integrand has a finite limit from inside the interval at each point it may be
        // undefined at, it is bounded there.
        private bool Bounded(Bound low, Bound high, bool numeric)
        {
            var parts = Parts(f);
            if (parts.Count == 0)
                return true;
            if (!numeric || parts.Any(part => part.GetVariables().Any(name => name != variable)))
                return false;

            var inside = Inside(f, low, high);
            if (inside.Any(point => point.Approximate))
                return false;

            var sides = inside.SelectMany(point => new[] { (point.Exact, -1), (point.Exact, 1) }).ToList();
            if (!low.IsInfinite && Breakpoints.SingularAt(f, variable, low.Exact!))
                sides.Add((low.Exact!, 1));
            if (!high.IsInfinite && Breakpoints.SingularAt(f, variable, high.Exact!))
                sides.Add((high.Exact!, -1));

            try
            {
                return sides.All(side => f.Limit(variable, side.Item1, side.Item2 < 0 ? LimitDirection.Left : LimitDirection.Right).Kind == LimitKind.Finite);
            }
            catch (Exception e) when (e is InvalidOperationException or NotSupportedException)
            {
                return false;
            }
        }

        // |f| <= c / x^(3/2) for x large enough, so its integral to inf converges, and that to
        // -inf as well where f is odd.
        private bool Decays()
        {
            try
            {
                return (new Power(new Variable(variable), new Constant(new Rational(3, 2))) * f)
                    .Limit(variable, double.PositiveInfinity).Kind == LimitKind.Finite;
            }
            catch (Exception e) when (e is InvalidOperationException or NotSupportedException)
            {
                return false;
            }
        }

        // The antiderivative at a limit that may have symbols, where it is continuous everywhere.
        private Expr At(Expr antiderivative, Bound end) =>
            end.IsInfinite ? OneSided(antiderivative, end, 0) : antiderivative.Substitute(variable, end.Exact!);

        private Expr End(Expr antiderivative, Bound end, int side)
        {
            if (!end.IsInfinite && !Breakpoints.SingularAt(antiderivative, variable, end.Exact!))
            {
                try
                {
                    return antiderivative.Substitute(variable, end.Exact!).Simplify();
                }
                catch (ArithmeticException)
                {
                }
            }

            return OneSided(antiderivative, end, side);
        }

        private Expr OneSided(Expr antiderivative, Bound point, int side)
        {
            string at = point.IsInfinite ? $"as {variable} -> {point.Print()}" : $"at {variable} = {point.Print()} from the {(side < 0 ? "left" : "right")}";
            Limit limit;
            try
            {
                limit = point.IsInfinite
                    ? antiderivative.Limit(variable, point.Value)
                    : antiderivative.Limit(variable, point.Exact!, side < 0 ? LimitDirection.Left : LimitDirection.Right);
            }
            catch (InvalidOperationException e)
            {
                throw new InvalidOperationException($"{Integral} doesn't exist: its antiderivative {antiderivative.Print()} isn't real {at}.", e);
            }
            catch (NotSupportedException e) when (e.InnerException is Gruntz.UnknownSign unknown)
            {
                throw new NotSupportedException($"{Integral} isn't found: it depends on the sign of {unknown.Constant.Print()}.", e);
            }
            catch (NotSupportedException e)
            {
                throw new NotSupportedException($"{Integral} isn't found: the limit of its antiderivative {antiderivative.Print()} {at} isn't found.", e);
            }

            return limit.Kind == LimitKind.Finite
                ? limit.Value
                : throw new InvalidOperationException($"{Integral} diverges {(point.IsInfinite ? $"at {point.Print()}" : $"at {variable} = {point.Print()}")}.");
        }

        // A root found numerically next to a limit is that limit.
        private List<IntegrationPoint> Inside(Expr e, Bound low, Bound high) =>
            [.. Breakpoints.Singular(e, variable, low.Value, high.Value).Where(point => !Near(point.Value, low.Value) && !Near(point.Value, high.Value))];

        private static bool Near(double x, double y) =>
            Math.Abs(x - y) <= 4 * (Math.BitIncrement(Math.Max(Math.Abs(x), Math.Abs(y))) - Math.Max(Math.Abs(x), Math.Abs(y)));

        private static Expr Tidied(Expr e)
        {
            Expr tidy = SeriesExpander.Tidy(e);
            return QuadraticSurd.Of(tidy) is { } surd ? surd.ToExpr() : tidy;
        }

        private static void Terms(Expr e, bool negated, List<Expr> terms)
        {
            switch (e)
            {
                case Add sum:
                    Terms(sum.Left, negated, terms);
                    Terms(sum.Right, negated, terms);
                    break;
                case Subtract difference:
                    Terms(difference.Left, negated, terms);
                    Terms(difference.Right, !negated, terms);
                    break;
                case Negate negate:
                    Terms(negate.Argument, !negated, terms);
                    break;
                default:
                    terms.Add(negated ? -e : e);
                    break;
            }
        }

        private static bool Negligible(Expr jump, Expr scale)
        {
            if (jump is Constant { Value.IsZero: true })
                return true;
            if (jump.GetVariables().Count > 0 || scale.GetVariables().Count > 0)
                return false;

            try
            {
                return Math.Abs(jump.Evaluate()) <= 1e-13 * Math.Max(1, Math.Abs(scale.Evaluate()));
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }
    }
}
