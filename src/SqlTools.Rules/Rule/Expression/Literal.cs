using System.Diagnostics;

namespace SqlTools.Rules.Rule.Expression;

/// <summary>
/// Represents a literal value in a rule expression.
/// </summary>
[DebuggerDisplay("\\{{Value}\\}")]
public class Literal : Expression
{
    /// <summary>
    /// Gets the literal value.
    /// </summary>
    public object Value { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="Literal"/> class.
    /// </summary>
    /// <param name="value">The literal value.</param>
    public Literal(object value) => Value = value;

    /// <inheritdoc/>
    public override T Accept<T>(IVisitor<T> visitor) => visitor.VisitLiteral(this);
}
