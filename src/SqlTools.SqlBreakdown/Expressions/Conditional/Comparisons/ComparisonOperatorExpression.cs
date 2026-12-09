using SqlTools.SqlBreakdown.Interfaces.Core;

namespace SqlTools.SqlBreakdown.Expressions.Conditional.Comparisons;

/// <summary>
/// A type of <see cref="BooleanExpression"/> that compares two <see cref="Expression"/>s
/// </summary>
public abstract class ComparisonOperatorExpression : BooleanExpression
{
    public abstract string Operator { get; }

    public Expression ExpressionA { get; }
    public Expression ExpressionB { get; }

    protected ComparisonOperatorExpression(Expression a, Expression b)
    {
        ExpressionA = a;
        ExpressionB = b;
    }

    public override T Accept<T>(IVisitor<T> visitor)
    {
        return visitor.VisitComparisonExpression(this);
    }
}
