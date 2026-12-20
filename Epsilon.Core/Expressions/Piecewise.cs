namespace Epsilon.Core;

/// <summary>
/// An expression given by cases: <c>piecewise(x^2, x &lt; 0, x)</c> is x^2 for x &lt; 0 and x
/// otherwise. The first branch whose conditions hold gives the value.
/// </summary>
/// <remarks>
/// Undefined (NaN) where no branch holds and there is no <see cref="Otherwise"/>, and where a
/// condition that decides has a side without a value, as <c>ln(x) &lt; 0</c> at x = -1.
/// </remarks>
public sealed class Piecewise : Expr
{
    private readonly ImmutableArray<Expr> _children;

    /// <summary>
    /// Branches of one condition each: <c>new Piecewise([(x * x, x &lt; 0), (1, x &gt; 1)], x)</c>.
    /// </summary>
    /// <param name="branches">The values and their conditions, in the order they are tried.</param>
    /// <param name="otherwise">The value where no branch holds; null leaves it undefined there.</param>
    /// <exception cref="ArgumentException">There are no branches.</exception>
    public Piecewise(IReadOnlyList<(Expr Value, Condition Condition)> branches, Expr? otherwise = null)
        : this(Single(branches), otherwise)
    {
    }

    /// <summary>Branches of any number of conditions each.</summary>
    /// <param name="branches">The branches, in the order they are tried.</param>
    /// <param name="otherwise">The value where no branch holds; null leaves it undefined there.</param>
    /// <exception cref="ArgumentException">There are no branches.</exception>
    public Piecewise(IReadOnlyList<PiecewiseBranch> branches, Expr? otherwise = null)
    {
        ArgumentNullException.ThrowIfNull(branches);
        if (branches.Count == 0)
            throw new ArgumentException("A piecewise expression needs at least one branch.", nameof(branches));
        if (branches.Any(branch => branch is null))
            throw new ArgumentNullException(nameof(branches), "A branch is null.");

        Branches = [.. branches];
        Otherwise = otherwise;

        var children = ImmutableArray.CreateBuilder<Expr>();
        foreach (PiecewiseBranch branch in Branches)
        {
            children.Add(branch.Value);
            foreach (Condition condition in branch.Conditions)
                children.AddRange(condition.Left, condition.Right);
        }
        if (otherwise is not null)
            children.Add(otherwise);
        _children = children.ToImmutable();
    }

    private static PiecewiseBranch[] Single(IReadOnlyList<(Expr Value, Condition Condition)> branches)
    {
        ArgumentNullException.ThrowIfNull(branches);
        return [.. branches.Select(branch => new PiecewiseBranch(branch.Value, branch.Condition))];
    }

    /// <summary>The branches, in the order they are tried.</summary>
    public ImmutableArray<PiecewiseBranch> Branches { get; }

    /// <summary>The value where no branch holds, or null if the expression is undefined there.</summary>
    public Expr? Otherwise { get; }

    /// <inheritdoc/>
    public override double Evaluate(IReadOnlyDictionary<string, double> bindings)
    {
        foreach (PiecewiseBranch branch in Branches)
        {
            if (branch.Holds(condition => condition.Holds(bindings)) is not { } holds)
                return double.NaN;
            if (holds)
                return branch.Value.Evaluate(bindings);
        }

        return Otherwise?.Evaluate(bindings) ?? double.NaN;
    }

    /// <inheritdoc/>
    public override ComplexNumber EvaluateComplex(IReadOnlyDictionary<string, ComplexNumber> bindings)
    {
        foreach (PiecewiseBranch branch in Branches)
        {
            if (branch.Holds(condition => condition.Holds(bindings)) is not { } holds)
                return new ComplexNumber(double.NaN, double.NaN);
            if (holds)
                return branch.Value.EvaluateComplex(bindings);
        }

        return Otherwise?.EvaluateComplex(bindings) ?? new ComplexNumber(double.NaN, double.NaN);
    }

    /// <inheritdoc/>
    protected override Expr DifferentiateCore(string variable) =>
        throw new NotSupportedException(
            "The derivative of a piecewise expression is not supported yet (planned for a future version).");

    // Branch by branch the value and both sides of each condition, then Otherwise.
    /// <inheritdoc/>
    public override ImmutableArray<Expr> Children => _children;

    /// <inheritdoc/>
    public override Expr WithChildren(IReadOnlyList<Expr> children)
    {
        if (children.Count != _children.Length)
            throw ChildCountMismatch(_children.Length, children.Count);
        if (_children.Select((child, i) => ReferenceEquals(child, children[i])).All(same => same))
            return this;

        int next = 0;
        var branches = new List<PiecewiseBranch>(Branches.Length);
        foreach (PiecewiseBranch branch in Branches)
        {
            Expr value = children[next++];
            var conditions = new List<Condition>(branch.Conditions.Length);
            foreach (Condition condition in branch.Conditions)
                conditions.Add(new Condition(children[next++], condition.Comparison, children[next++]));
            branches.Add(new PiecewiseBranch(value, conditions));
        }

        return new Piecewise(branches, Otherwise is null ? null : children[next]);
    }

    /// <inheritdoc/>
    protected override bool PayloadEquals(Expr other) => ComparePayload(other) == 0;

    /// <inheritdoc/>
    protected override int PayloadHashCode()
    {
        var hash = new HashCode();
        hash.Add(Otherwise is null);
        foreach (PiecewiseBranch branch in Branches)
        {
            hash.Add(branch.Conditions.Length);
            foreach (Condition condition in branch.Conditions)
                hash.Add(condition.Comparison);
        }
        return hash.ToHashCode();
    }

    /// <inheritdoc/>
    protected internal override int ComparePayload(Expr other)
    {
        var that = (Piecewise)other;

        int compare = Branches.Length.CompareTo(that.Branches.Length);
        for (int i = 0; compare == 0 && i < Branches.Length; i++)
        {
            ImmutableArray<Condition> left = Branches[i].Conditions, right = that.Branches[i].Conditions;
            compare = left.Length.CompareTo(right.Length);
            for (int j = 0; compare == 0 && j < left.Length; j++)
                compare = left[j].Comparison.CompareTo(right[j].Comparison);
        }

        return compare != 0 ? compare : (Otherwise is null).CompareTo(that.Otherwise is null);
    }

    /// <summary>Deconstructs the node for positional patterns: <c>case Piecewise(var branches, var otherwise):</c>.</summary>
    public void Deconstruct(out ImmutableArray<PiecewiseBranch> branches, out Expr? otherwise) =>
        (branches, otherwise) = (Branches, Otherwise);

    /// <inheritdoc/>
    public override string ToString() => Text(expr => expr.ToString() ?? "");

    internal string Text(Func<Expr, string> print)
    {
        IEnumerable<string> parts = Branches.Select(branch => $"{print(branch.Value)}, {Condition.Text(branch.Conditions, print)}");
        if (Otherwise is not null)
            parts = parts.Append(print(Otherwise));
        return $"piecewise({string.Join(", ", parts)})";
    }

    internal string Latex(Func<Expr, string> print)
    {
        IEnumerable<string> rows = Branches.Select(branch => $"{print(branch.Value)} & \\text{{if }} {Condition.Latex(branch.Conditions, print)}");
        if (Otherwise is not null)
            rows = rows.Append($"{print(Otherwise)} & \\text{{otherwise}}");
        return $"\\begin{{cases}} {string.Join(" \\\\ ", rows)} \\end{{cases}}";
    }
}

/// <summary>One case of a <see cref="Piecewise"/>: a value and the conditions it holds under.</summary>
public sealed class PiecewiseBranch
{
    /// <summary>
    /// The value <paramref name="value"/> where all the <paramref name="conditions"/> hold:
    /// <c>new PiecewiseBranch(1, x &gt;= 0, x &lt;= 1)</c>.
    /// </summary>
    /// <exception cref="ArgumentException">There are no conditions.</exception>
    public PiecewiseBranch(Expr value, params IReadOnlyList<Condition> conditions)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(conditions);
        if (conditions.Count == 0)
            throw new ArgumentException("A branch needs at least one condition.", nameof(conditions));
        if (conditions.Any(condition => condition is null))
            throw new ArgumentNullException(nameof(conditions), "A condition is null.");

        Value = value;
        Conditions = [.. conditions];
    }

    /// <summary>The value of the branch.</summary>
    public Expr Value { get; }

    /// <summary>The conditions, which must all hold.</summary>
    public ImmutableArray<Condition> Conditions { get; }

    /// <summary>Deconstructs the branch: <c>foreach (var (value, conditions) in piecewise.Branches)</c>.</summary>
    public void Deconstruct(out Expr value, out ImmutableArray<Condition> conditions) =>
        (value, conditions) = (Value, Conditions);

    // Null where it isn't known: one condition has no value and none of the others fails, so the
    // order of the conditions doesn't matter.
    internal bool? Holds(Func<Condition, bool?> holds)
    {
        bool? all = true;
        foreach (Condition condition in Conditions)
        {
            bool? one = holds(condition);
            if (one == false)
                return false;
            all &= one;
        }
        return all;
    }
}
