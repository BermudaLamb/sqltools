namespace SqlTools.SqlBreakdown.Expressions.Conditional.Comparisons;

/// <summary>
/// a is less than or equal to b.
/// </summary>
public class LessThanOrEqualToExpression : ComparisonOperatorExpression
{
    public override string Operator => "<=";

    public LessThanOrEqualToExpression(Expression a, Expression b) : base(a, b)
    {
    }
}
