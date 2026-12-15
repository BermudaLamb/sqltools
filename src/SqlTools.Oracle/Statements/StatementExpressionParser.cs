using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Expressions.Literals;
using SqlTools.SqlBreakdown.Interfaces;
using SqlServerStatementExpressionParser = SqlTools.Statements.SqlServer.StatementExpressionParser;

namespace SqlTools.Statements.Oracle;

/// <summary>
/// Oracle-specific SQL statement parser that follows Oracle SQL naming and coding conventions (#170).
/// Extends the base SQL parser to read Oracle's tokens (double-quoted identifiers, <c>:name</c> and <c>:1</c>
/// bind parameters) and Oracle naming conventions (unquoted names are upper case).
/// </summary>
public class StatementExpressionParser : SqlServerStatementExpressionParser
{
    /// <summary>
    /// Creates an Oracle-specific statement reader for tokenizing SQL.
    /// </summary>
    /// <param name="sqlStatement">The SQL statement to tokenize.</param>
    /// <returns>An Oracle StatementReader instance.</returns>
    protected override IStatementReader CreateStatementReader(string sqlStatement) => new StatementReader(sqlStatement);

    /// <summary>
    /// Parses a factor, reading a bind parameter (<c>:name</c> or <c>:1</c>) as a parameter literal.
    /// </summary>
    /// <param name="reader">The SQL statement reader positioned at the start of the factor.</param>
    /// <returns>An <see cref="Expression"/> representing the parsed factor.</returns>
    protected override Expression GrabFactor(IStatementReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        if (reader.TokenType != TokenType.Parameter)
        {
            return base.GrabFactor(reader);
        }

        var parameterName = reader.TokenValue;
        reader.Read();
        return new ParameterLiteralExpression(parameterName);
    }

    /// <summary>
    /// Extracts the column ID from an Oracle token string.
    /// Handles both numeric identifiers (e.g., "1_REVENUE") and non-numeric identifiers (e.g., "REVENUE")
    /// by using hash codes for non-numeric identifiers.
    /// </summary>
    /// <param name="columnToken">The column token string.</param>
    /// <returns>The extracted or generated column ID.</returns>
    protected override int GetColumnIdFromToken(string columnToken)
    {
        ArgumentNullException.ThrowIfNull(columnToken);
        if (columnToken.Length > 0 && char.IsDigit(columnToken[0]))
        {
            return int.Parse(columnToken.Split('_')[0], System.Globalization.CultureInfo.InvariantCulture);
        }

        // For non-numeric column identifiers, use a hash code as ID
        return Math.Abs(columnToken.GetHashCode());
    }

    /// <summary>
    /// Gets the default column name for unknown column IDs in Oracle.
    /// Oracle stores unquoted identifiers in upper case.
    /// </summary>
    /// <param name="columnToken">The column token string.</param>
    /// <returns>The column name in uppercase.</returns>
    protected override string GetDefaultColumnName(string columnToken)
    {
        ArgumentNullException.ThrowIfNull(columnToken);
        return columnToken.ToUpperInvariant();
    }
}
