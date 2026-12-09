using SqlTools.SqlBreakdown.Interfaces.Core;

namespace SqlTools.SqlBreakdown.Expressions.Conditional;

/// <summary>
/// Tests whether an expression does NOT match any value in an explicit list of values.
/// Generates SQL NOT IN clause.
/// </summary>
/// <remarks>
/// NotInExpression is the negation of <see cref="InExpression"/> and is equivalent to
/// a series of AND conditions checking inequality with each value in the list. Often
/// created automatically via the NOT operator on InExpression.
/// </remarks>
/// <example>
/// <code language="csharp">
/// var status = new GenericColumnExpression("Status", "Orders");
///
/// // Create NOT IN expression
/// var filter = new NotInExpression(
///     status,
///     "Cancelled",
///     "Rejected",
///     "Pending"
/// );
///
/// // Or use negation operator
/// var inExpr = new InExpression(status, "Cancelled", "Rejected");
/// var notInExpr = !inExpr; // Becomes NotInExpression
///
/// // Generates: WHERE Status NOT IN ('Cancelled', 'Rejected', 'Pending')
/// </code>
/// </example>
public class NotInExpression : BooleanExpression
{
    /// <summary>
    /// Gets the expression to search for in the value list.
    /// </summary>
    public Expression SearchExpression { get; }

    /// <summary>
    /// Gets the array of values to compare against.
    /// </summary>
    public Expression[] ValuesToCompare { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="NotInExpression"/> class.
    /// </summary>
    /// <param name="searchExpression">The expression to search for.</param>
    /// <param name="valuesToCompare">
    /// Expressions representing the values to compare against. The search expression
    /// matches if it does NOT equal any of these values.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="valuesToCompare"/> is null.
    /// </exception>
    /// <remarks>
    /// Example:
    /// <code language="csharp">
    /// var status = new GenericColumnExpression("Status", "Orders");
    /// var filter = new NotInExpression(status, "Cancelled", "Rejected");
    /// // Generates: Status NOT IN ('Cancelled', 'Rejected')
    /// </code>
    /// </remarks>
    public NotInExpression(Expression searchExpression, params Expression[] valuesToCompare)
    {
        SearchExpression = searchExpression;
        ValuesToCompare = valuesToCompare ?? throw new ArgumentNullException(nameof(valuesToCompare));
    }

    public override T Accept<T>(IVisitor<T> visitor)
    {
        return visitor.VisitNotInExpression(this);
    }
}

