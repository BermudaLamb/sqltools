using SqlTools.SqlBreakdown.Interfaces.Core;

namespace SqlTools.SqlBreakdown.Expressions.Literals;

/// <summary>
/// Represents a numeric literal value in a SQL expression.
/// </summary>
/// <remarks>
/// NumberLiteralExpression stores decimal values and generates unquoted numeric literals
/// in SQL. Automatically created through implicit conversion from decimal values or via
/// <see cref="Expression.FromObject"/> for various numeric types.
/// </remarks>
/// <example>
/// <code language="csharp">
/// // Explicit creation
/// var literal = new NumberLiteralExpression(42.5m);
///
/// // Implicit conversion
/// Expression price = 99.99m;
///
/// // In expressions
/// var column = new GenericColumnExpression("Price", "Products");
/// var discounted = column * 0.8m; // 0.8m becomes NumberLiteralExpression
/// // Generates: Price * 0.8
/// </code>
/// </example>
public class NumberLiteralExpression : LiteralValueExpression<decimal>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="NumberLiteralExpression"/> class.
    /// </summary>
    /// <param name="value">The numeric value.</param>
    /// <remarks>
    /// Example:
    /// <code language="csharp">
    /// var literal = new NumberLiteralExpression(42.5m);
    /// // Or use implicit conversion: Expression price = 99.99m;
    /// </code>
    /// </remarks>
    public NumberLiteralExpression(decimal value) : base(value)
    {

    }

    public override T Accept<T>(IVisitor<T> visitor)
    {
        return visitor.VisitNumberLiteralExpression(this);
    }

    /// <summary>
    /// Implicitly converts a <see cref="NumberLiteralExpression"/> to its decimal value.
    /// </summary>
    /// <param name="numberExp">The number literal expression.</param>
    public static implicit operator decimal(NumberLiteralExpression numberExp) => numberExp.Value;
}

