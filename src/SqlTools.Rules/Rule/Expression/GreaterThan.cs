namespace SqlTools.Rules.Rule.Expression;

/// <summary>
/// Represents a greater-than comparison between two expressions.
/// </summary>
public class GreaterThan : Comparison
{
    /// <inheritdoc/>
    public override Type Type => Type.GreaterThan;

    /// <summary>
    /// Initializes a new instance of the <see cref="GreaterThan"/> class.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    public GreaterThan(Expression left, Expression right) : base(left, right) { }

    /// <inheritdoc/>
    public override T Accept<T>(IVisitor<T> visitor) => visitor.VisitGreaterThan(this);
}
