namespace SqlTools.SqlBreakdown.Expressions.Conditional.Comparisons;

/// <summary>
/// a is greater than b.
/// </summary>
public class GreaterThanExpression : ComparisonOperatorExpression
{
    public override string Operator => ">";

    public GreaterThanExpression(Expression a, Expression b) : base(a, b)
    {
    }
}
