using System.Diagnostics.CodeAnalysis;

namespace SqlTools.Rules.Rule.Expression;

/// <summary>
/// Provides implicit conversion operators and comparison operators for rule expressions.
/// </summary>
#pragma warning disable CS0660, CS0661
[SuppressMessage("Major Code Smell", "S3875:\"operator==\" should not be overloaded on reference types", Justification = "Intentional DSL syntax: `expr1 == expr2` constructs a Comparison rule expression, not a bool. The existing CS0660/CS0661 pragma documents the deliberate omission of Equals/GetHashCode for the same reason.")]
public partial class Expression
#pragma warning restore CS0660, CS0661
{
    /// <summary>
    /// Implicitly converts a decimal value to a rule expression.
    /// </summary>
    /// <param name="value">The decimal value to convert.</param>
    public static implicit operator Expression(decimal value) => new NumberLiteral(value);

    /// <summary>
    /// Implicitly converts a string value to a rule expression.
    /// </summary>
    /// <param name="value">The string value to convert.</param>
    public static implicit operator Expression(string value) => new StringLiteral(value);

    /// <summary>
    /// Creates an equality comparison rule expression.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <returns>An equality comparison rule expression.</returns>
    public static Comparison operator ==(Expression left, Expression right) => new Equal(left, right);

    /// <summary>
    /// Creates a not-equal comparison rule expression.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <returns>A not-equal comparison rule expression.</returns>
    public static Comparison operator !=(Expression left, Expression right) => new NotEqual(left, right);

    /// <summary>
    /// Creates an equality comparison rule expression.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <returns>An equality comparison rule expression.</returns>
    public static Equal Equal(Expression left, Expression right) => new(left, right);
}
