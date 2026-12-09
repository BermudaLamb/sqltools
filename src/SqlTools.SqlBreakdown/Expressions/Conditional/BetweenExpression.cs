using SqlTools.SqlBreakdown.Interfaces.Core;

namespace SqlTools.SqlBreakdown.Expressions.Conditional;

/// <summary>
/// Tests whether an expression falls within a specified range (inclusive). Generates
/// SQL BETWEEN clause.
/// </summary>
/// <remarks>
/// BetweenExpression is equivalent to (expr >= lower_bound AND expr &lt;= upper_bound)
/// but generates more concise BETWEEN syntax. Works with numeric, date, and string
/// expressions.
/// </remarks>
/// <example>
/// <code language="csharp">
/// var price = new GenericColumnExpression("Price", "Products");
/// var orderDate = new GenericColumnExpression("OrderDate", "Orders");
///
/// // Numeric range
/// var affordableItems = new BetweenExpression(
///     price,
///     lowerBound: 10.0m,
///     upperBound: 100.0m
/// );
/// // Generates: Price BETWEEN 10.0 AND 100.0
///
/// // Date range
/// var thisYear = new BetweenExpression(
///     orderDate,
///     new DateTime(2024, 1, 1),
///     new DateTime(2024, 12, 31)
/// );
/// // Generates: OrderDate BETWEEN '2024-01-01' AND '2024-12-31'
/// </code>
/// </example>
public class BetweenExpression : BooleanExpression
{
    /// <summary>
    /// Gets the expression to test.
    /// </summary>
    public Expression Expression { get; }

    /// <summary>
    /// Gets the lower bound of the range (inclusive).
    /// </summary>
    public Expression LowerBound { get; }

    /// <summary>
    /// Gets the upper bound of the range (inclusive).
    /// </summary>
    public Expression UpperBound { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="BetweenExpression"/> class.
    /// </summary>
    /// <param name="expression">The expression to test.</param>
    /// <param name="lowerBound">The lower bound (inclusive).</param>
    /// <param name="upperBound">The upper bound (inclusive).</param>
    /// <remarks>
    /// Example:
    /// <code language="csharp">
    /// var price = new GenericColumnExpression("Price", "Products");
    /// var affordable = new BetweenExpression(price, 10.0m, 100.0m);
    /// // Generates: Price BETWEEN 10.0 AND 100.0
    /// </code>
    /// </remarks>
    public BetweenExpression(Expression expression, Expression lowerBound, Expression upperBound)
    {
        Expression = expression;
        LowerBound = lowerBound;
        UpperBound = upperBound;
    }

    public override T Accept<T>(IVisitor<T> visitor)
    {
        return visitor.VisitBetweenExpression(this);
    }
}

