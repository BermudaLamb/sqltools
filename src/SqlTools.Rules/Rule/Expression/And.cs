using System.Diagnostics;

namespace SqlTools.Rules.Rule.Expression;

/// <summary>
/// Represents a logical AND operation between two BoolExpr expressions.
/// </summary>
[DebuggerDisplay("{Left} AND {Right}")]
public class And : Logical
{
    /// <summary>
    /// Initializes a new instance of the <see cref="And"/> class.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    public And(BoolExpr left, BoolExpr right) : base(left, right) { }

    /// <inheritdoc/>
    public override T Accept<T>(IVisitor<T> visitor) => visitor.VisitAnd(this);
}
