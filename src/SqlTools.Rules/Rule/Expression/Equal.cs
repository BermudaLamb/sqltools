namespace SqlTools.Rules.Rule.Expression;

/// <summary>
/// Represents an equality comparison between two expressions.
/// </summary>
public class Equal : Comparison
{
    /// <inheritdoc/>
    public override Type Type => Type.Equal;

    /// <summary>
    /// Initializes a new instance of the <see cref="Equal"/> class.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    public Equal(Expression left, Expression right) : base(left, right) { }

    /// <inheritdoc/>
    public override T Accept<T>(IVisitor<T> visitor) => visitor.VisitEquals(this);
}
