namespace SqlTools.SqlBreakdown.Expressions.Conditional.Comparisons;

/// <summary>
/// a is greater than or equal to b.
/// </summary>
public class GreaterThanOrEqualToExpression : ComparisonOperatorExpression
{
    public override string Operator => ">=";

    public GreaterThanOrEqualToExpression(Expression a, Expression b) : base(a, b)
    {
    }
}
