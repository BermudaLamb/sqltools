namespace SqlTools.SqlBreakdown.Expressions.Literals;

/// <summary>
/// Abstract base class for all literal value expressions in SQL queries. Literal
/// expressions represent constant values directly embedded in the SQL.
/// </summary>
/// <remarks>
/// Literal expressions include numeric values, strings, dates, booleans, and NULL.
/// These values are rendered directly in the SQL output rather than being passed as
/// parameters. For parameterized values, use <see cref="ParameterExpression"/> instead.
/// </remarks>
/// <example>
/// <code language="csharp">
/// // Literal expressions are typically created via implicit conversions
/// Expression num = 42.5m; // NumberLiteralExpression
/// Expression text = "example"; // StringLiteralExpression
/// Expression date = DateTime.Now; // DateTimeLiteralExpression
/// Expression nullValue = Expression.FromObject(null); // NullLiteralExpression
/// </code>
/// </example>
public abstract class LiteralExpression : Expression
{

}

