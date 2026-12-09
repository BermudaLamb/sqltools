using SqlTools.SqlBreakdown.Interfaces.Core;

namespace SqlTools.SqlBreakdown.Expressions.Conditional.Logical;

/// <summary>
/// Matches both expressions (a and b).
/// </summary>
public class AndExpression : LogicalOperatorExpression
{
    public BooleanExpression ExpressionA { get; }
    public BooleanExpression ExpressionB { get; }

    public AndExpression(BooleanExpression a, BooleanExpression b)
    {
        ExpressionA = a ?? throw new ArgumentNullException(nameof(a));
        ExpressionB = b ?? throw new ArgumentNullException(nameof(b));
    }

    public override T Accept<T>(IVisitor<T> visitor)
    {
        return visitor.VisitAndExpression(this);
    }
}
