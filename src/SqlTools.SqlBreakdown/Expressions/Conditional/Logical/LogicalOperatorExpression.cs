namespace SqlTools.SqlBreakdown.Expressions.Conditional.Logical;

/// <summary>
/// Logical operators return the result of a particular Boolean operation on one or two input expressions.  They can only be used as a
/// predicate (e.g. in the WHERE clause). Input expressions must be <see cref="BooleanExpression"/>.
/// </summary>
public abstract class LogicalOperatorExpression : BooleanExpression
{

}
