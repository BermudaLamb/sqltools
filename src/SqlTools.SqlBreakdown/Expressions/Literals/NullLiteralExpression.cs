using SqlTools.SqlBreakdown.Interfaces.Core;

namespace SqlTools.SqlBreakdown.Expressions.Literals;

/// <summary>
/// Represents a NULL literal value in a SQL expression.
/// </summary>
/// <remarks>
/// NullLiteralExpression generates the NULL keyword in SQL. Automatically created by
/// <see cref="Expression.FromObject"/> when passed a null value. Used in expressions
/// that check for NULL values or set columns to NULL.
/// </remarks>
/// <example>
/// <code language="csharp">
/// // Explicit creation
/// var nullValue = new NullLiteralExpression();
///
/// // Via factory method
/// Expression nullFromObject = Expression.FromObject(null);
///
/// // In expressions (NULL checks)
/// var email = new GenericColumnExpression("Email", "Users");
/// var hasNoEmail = email == new NullLiteralExpression();
/// // Generates: Email IS NULL (visitor converts == NULL to IS NULL)
/// </code>
/// </example>
public class NullLiteralExpression : LiteralExpression
{
    public override T Accept<T>(IVisitor<T> visitor)
    {
        return visitor.VisitNullLiteralExpression(this);
    }
}

