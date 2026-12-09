using System.Diagnostics;

namespace SqlTools.SqlBreakdown.Expressions.Literals;

/// <summary>
/// Base class for typed literal value expressions. Provides strongly-typed access to
/// the literal value through a generic type parameter.
/// </summary>
/// <typeparam name="TValue">The type of the literal value.</typeparam>
/// <remarks>
/// This generic base class enables compile-time type safety for literal values while
/// maintaining a common structure for all literal expressions.
/// </remarks>
[DebuggerDisplay("{Value}")]
public abstract class LiteralValueExpression<TValue> : LiteralExpression
{
    /// <summary>
    /// Gets the strongly-typed literal value.
    /// </summary>
    /// <value>The value of type <typeparamref name="TValue"/>.</value>
    public TValue Value { get; }

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="LiteralValueExpression{TValue}"/> class.
    /// </summary>
    /// <param name="value">The literal value.</param>
    protected LiteralValueExpression(TValue value)
    {
        Value = value;
    }
}

