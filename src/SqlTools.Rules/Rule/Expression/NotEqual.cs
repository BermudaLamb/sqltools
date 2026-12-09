namespace SqlTools.Rules.Rule.Expression;

/// <summary>
/// Represents a not-equal comparison between two expressions.
/// </summary>
public class NotEqual : Comparison
{
    /// <inheritdoc/>
    public override Type Type => Type.NotEqual;

    /// <summary>
    /// Initializes a new instance of the <see cref="NotEqual"/> class.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    public NotEqual(Expression left, Expression right) : base(left, right) { }

    /// <inheritdoc/>
    public override T Accept<T>(IVisitor<T> visitor) => visitor.VisitNotEquals(this);
}
