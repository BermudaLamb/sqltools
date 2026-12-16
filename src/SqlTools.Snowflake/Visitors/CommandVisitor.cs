using SqlTools.SqlBreakdown.Expressions.Conditional;
using SqlServerCommandVisitor = SqlTools.Visitors.SqlServer.CommandVisitor;

namespace SqlTools.Visitors.Snowflake;

/// <summary>
/// Implements the visitor pattern to convert SQL expression objects into Snowflake-compatible SQL command strings.
/// Inherits from SqlServer.CommandVisitor and overrides only the dialect-specific formatting methods.
/// </summary>
public class CommandVisitor : SqlServerCommandVisitor
{
    /// <summary>
    /// Formats an identifier for Snowflake (no special quoting required for standard identifiers).
    /// Returns the identifier without brackets or quotes.
    /// </summary>
    /// <param name="identifier">The identifier to format.</param>
    /// <returns>The unquoted identifier.</returns>
    protected override string FormatIdentifier(string identifier) => identifier;

    /// <summary>
    /// Formats a parameter name for Snowflake using colon prefix.
    /// </summary>
    /// <param name="parameterName">The parameter name to format.</param>
    /// <returns>A SQL string in the format ":parameterName".</returns>
    protected override string FormatParameterName(string parameterName) => $":{parameterName}";

    /// <summary>
    /// Formats a boolean literal for Snowflake using TRUE/FALSE keywords.
    /// </summary>
    /// <param name="value">The boolean value to format.</param>
    /// <returns>The string "TRUE" or "FALSE" in uppercase.</returns>
    protected override string FormatBooleanLiteral(bool value) => value.ToString().ToUpper();

    /// <summary>
    /// Formats a string literal for Snowflake. A backslash escapes the next character there, so backslashes are
    /// doubled along with quotes (#240).
    /// </summary>
    /// <param name="value">The string value to format.</param>
    /// <returns>A SQL string literal enclosed in single quotes.</returns>
    protected override string FormatStringLiteral(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return $"'{value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("'", "''", StringComparison.Ordinal)}'";
    }

    /// <summary>
    /// Formats a case-insensitive LIKE expression for Snowflake using ILIKE keyword.
    /// </summary>
    /// <param name="likeExpression">The LIKE expression to format.</param>
    /// <returns>A SQL string in the format "expression ILIKE pattern".</returns>
    protected override string FormatCaseInsensitiveLike(LikeExpression likeExpression)
    {
        return $"{likeExpression.Subject.Accept(this)} ILIKE {likeExpression.Pattern.Accept(this)}";
    }
}

