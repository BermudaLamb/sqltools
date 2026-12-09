using SqlTools.SqlBreakdown.Interfaces.Core;

namespace SqlTools.SqlBreakdown.Expressions.Literals;

/// <summary>
/// Represents a date/time literal value in a SQL expression.
/// </summary>
/// <remarks>
/// DateTimeLiteralExpression stores DateTime values and generates properly formatted
/// date/time literals in SQL. The exact format depends on the SQL dialect being
/// generated. Automatically created through implicit conversion from DateTime or
/// DateOnly values.
/// </remarks>
/// <example>
/// <code language="csharp">
/// // Explicit creation
/// var literal = new DateTimeLiteralExpression(new DateTime(2024, 1, 1));
///
/// // Implicit conversion from DateTime
/// Expression startDate = new DateTime(2024, 1, 1);
///
/// // Implicit conversion from DateOnly
/// Expression today = DateOnly.FromDateTime(DateTime.Today);
///
/// // In expressions
/// var orderDate = new GenericColumnExpression("OrderDate", "Orders");
/// var recentOrders = orderDate >= new DateTime(2024, 1, 1);
/// // Generates: OrderDate >= '2024-01-01' (format varies by SQL dialect)
/// </code>
/// </example>
public class DateTimeLiteralExpression : LiteralValueExpression<DateTime>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DateTimeLiteralExpression"/> class.
    /// </summary>
    /// <param name="value">The DateTime value.</param>
    /// <remarks>
    /// Example:
    /// <code language="csharp">
    /// var literal = new DateTimeLiteralExpression(new DateTime(2024, 1, 1));
    /// // Or use implicit conversion: Expression date = new DateTime(2024, 1, 1);
    /// </code>
    /// </remarks>
    public DateTimeLiteralExpression(DateTime value) : base(value)
    {

    }

    public override T Accept<T>(IVisitor<T> visitor)
    {
        return visitor.VisitDateTimeLiteralExpression(this);
    }
}

