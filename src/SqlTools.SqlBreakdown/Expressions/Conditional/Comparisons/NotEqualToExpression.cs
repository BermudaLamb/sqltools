namespace SqlTools.SqlBreakdown.Expressions.Conditional.Comparisons;

/// <summary>
/// a is not equal to b.
/// </summary>
public class NotEqualToExpression : ComparisonOperatorExpression
{
    public override string Operator => "!=";

    public NotEqualToExpression(Expression a, Expression b) : base(a, b)
    {
    }
}
