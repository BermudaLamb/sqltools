namespace SqlTools.SqlBreakdown.Expressions.Conditional.Comparisons;

/// <summary>
/// a is equal to b.
/// </summary>
public class EqualToExpression : ComparisonOperatorExpression
{
    public override string Operator => "=";

    public EqualToExpression(Expression a, Expression b) : base(a, b)
    {
    }
}
