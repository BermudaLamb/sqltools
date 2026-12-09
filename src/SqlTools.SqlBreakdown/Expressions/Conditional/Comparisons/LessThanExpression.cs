namespace SqlTools.SqlBreakdown.Expressions.Conditional.Comparisons;

/// <summary>
/// a is less than b.
/// </summary>
public class LessThanExpression : ComparisonOperatorExpression
{
    public override string Operator => "<";

    public LessThanExpression(Expression a, Expression b) : base(a, b)
    {
    }
}
