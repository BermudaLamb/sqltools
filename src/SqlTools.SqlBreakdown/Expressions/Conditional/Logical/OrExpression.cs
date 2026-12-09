using SqlTools.SqlBreakdown.Interfaces.Core;

namespace SqlTools.SqlBreakdown.Expressions.Conditional.Logical;

/// <summary>
/// Matches either expression.
/// </summary>
public class OrExpression : LogicalOperatorExpression
{
    public BooleanExpression ExpressionA { get; }
    public BooleanExpression ExpressionB { get; }

    public OrExpression(BooleanExpression a, BooleanExpression b)
    {
        ExpressionA = a ?? throw new ArgumentNullException(nameof(a));
        ExpressionB = b ?? throw new ArgumentNullException(nameof(b));
    }

    public override T Accept<T>(IVisitor<T> visitor)
    {
        return visitor.VisitOrExpression(this);
    }
}

