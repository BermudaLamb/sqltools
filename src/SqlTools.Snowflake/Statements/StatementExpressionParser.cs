using SqlTools.SqlBreakdown.Interfaces;
using SqlServerStatementExpressionParser = SqlTools.Statements.SqlServer.StatementExpressionParser;

namespace SqlTools.Statements.Snowflake;

/// <summary>
/// Snowflake-specific SQL statement parser that follows Snowflake SQL naming and coding conventions.
/// Extends the base SQL parser to handle Snowflake-specific syntax including double-quoted identifiers
/// and Snowflake naming conventions (typically uppercase).
/// </summary>
public class StatementExpressionParser : SqlServerStatementExpressionParser
{
    /// <summary>
    /// Creates a Snowflake-specific statement reader for tokenizing SQL.
    /// </summary>
    /// <param name="sqlStatement">The SQL statement to tokenize.</param>
    /// <returns>A Snowflake StatementReader instance.</returns>
    protected override IStatementReader CreateStatementReader(string sqlStatement) => new StatementReader(sqlStatement);

    /// <summary>
    /// Extracts the column ID from a Snowflake token string.
    /// Handles both numeric identifiers (e.g., "1_REVENUE") and non-numeric identifiers (e.g., "REVENUE")
    /// by using hash codes for non-numeric identifiers.
    /// </summary>
    /// <param name="columnToken">The column token string.</param>
    /// <returns>The extracted or generated column ID.</returns>
    protected override int GetColumnIdFromToken(string columnToken)
    {
        if (char.IsDigit(columnToken[0]))
        {
            return int.Parse(columnToken.Split('_')[0]);
        }

        // For non-numeric column identifiers, use a hash code as ID
        return Math.Abs(columnToken.GetHashCode());
    }

    /// <summary>
    /// Gets the default column name for unknown column IDs in Snowflake.
    /// Snowflake identifiers are typically uppercase by convention.
    /// </summary>
    /// <param name="columnToken">The column token string.</param>
    /// <returns>The column name in uppercase.</returns>
    protected override string GetDefaultColumnName(string columnToken)
    {
        return columnToken.ToUpperInvariant();
    }
}


