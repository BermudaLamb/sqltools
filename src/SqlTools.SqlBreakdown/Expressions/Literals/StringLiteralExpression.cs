using SqlTools.SqlBreakdown.Interfaces.Core;

namespace SqlTools.SqlBreakdown.Expressions.Literals;

/// <summary>
/// Represents a string literal value in a SQL expression.
/// </summary>
/// <remarks>
/// StringLiteralExpression stores string values and generates properly quoted and
/// escaped string literals in SQL. Automatically created through implicit conversion
/// from string values or via <see cref="Expression.FromObject"/>.
/// </remarks>
/// <example>
/// <code language="csharp">
/// // Explicit creation
/// var literal = new StringLiteralExpression("Electronics");
///
/// // Implicit conversion
/// Expression category = "Electronics";
///
/// // In expressions
/// var categoryCol = new GenericColumnExpression("Category", "Products");
/// var filter = categoryCol == "Electronics";
/// // Generates: Category = 'Electronics'
/// </code>
/// </example>
public class StringLiteralExpression : LiteralValueExpression<string>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="StringLiteralExpression"/> class.
    /// </summary>
    /// <param name="value">The string value.</param>
    /// <remarks>
    /// Example:
    /// <code language="csharp">
    /// var literal = new StringLiteralExpression("Electronics");
    /// // Or use implicit conversion: Expression category = "Electronics";
    /// </code>
    /// </remarks>
    public StringLiteralExpression(string value) : base(value)
    {

    }

    public override T Accept<T>(IVisitor<T> visitor)
    {
        return visitor.VisitStringLiteralExpression(this);
    }
}

