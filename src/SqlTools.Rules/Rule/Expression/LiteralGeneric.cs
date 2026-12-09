namespace SqlTools.Rules.Rule.Expression;

/// <summary>
/// Base class for typed literal rule expressions.
/// </summary>
/// <typeparam name="TValue">The type of the literal value.</typeparam>
public abstract class Literal<TValue> : Literal
    where TValue : notnull
{
    /// <summary>
    /// Gets the strongly-typed literal value.
    /// </summary>
    public new TValue Value { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="Literal{TValue}"/> class.
    /// </summary>
    /// <param name="value">The literal value.</param>
    protected Literal(TValue value) : base(value) => Value = value;
}
