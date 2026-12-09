using SqlTools.SqlBreakdown.Interfaces.Core;

namespace SqlTools.SqlBreakdown.Expressions.Conditional.Logical;

/// <summary>
/// Logical Expression that returns true if the given expression is NOT matched.
/// </summary>
public class NotExpression : LogicalOperatorExpression
{
    public BooleanExpression ExpressionA { get; }

    public NotExpression(BooleanExpression a)
    {
        ExpressionA = a ?? throw new ArgumentNullException(nameof(a));
    }

    public override T Accept<T>(IVisitor<T> visitor)
    {
        return visitor.VisitNotExpression(this);
    }
}

