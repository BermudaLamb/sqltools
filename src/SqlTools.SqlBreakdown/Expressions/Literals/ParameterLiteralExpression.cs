using SqlTools.SqlBreakdown.Interfaces.Core;

namespace SqlTools.SqlBreakdown.Expressions.Literals;

/// <summary>
/// Represents a parameter placeholder in a SQL expression.
/// Supports named parameters (@param, :param) and positional parameters ($1, $2).
/// </summary>
/// <remarks>
/// ParameterLiteralExpression stores parameter placeholders used in parameterized SQL queries.
/// Common formats include:
/// - PostgreSQL positional: $1, $2, $3
/// - Named (SQL Server style): @userId, @amount
/// - Named (Oracle/PostgreSQL style): :userId, :amount
/// </remarks>
/// <example>
/// <code language="csharp">
/// // Positional parameter
/// var param1 = new ParameterLiteralExpression("$1");
///
/// // Named parameter (SQL Server style)
/// var userId = new ParameterLiteralExpression("@userId");
///
/// // Named parameter (Oracle/PostgreSQL style)
/// var userIdColon = new ParameterLiteralExpression(":userId");
/// </code>
/// </example>
public class ParameterLiteralExpression : LiteralValueExpression<string>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ParameterLiteralExpression"/> class.
    /// </summary>
    /// <param name="parameterName">The parameter name including its prefix (e.g., "$1", "@userId", ":userId").</param>
    public ParameterLiteralExpression(string parameterName) : base(parameterName)
    {
    }

    public override T Accept<T>(IVisitor<T> visitor)
    {
        return visitor.VisitParameterLiteralExpression(this);
    }
}

