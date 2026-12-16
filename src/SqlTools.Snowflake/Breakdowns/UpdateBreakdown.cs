using System.Collections;
using System.Text;
using SqlServerUpdateBreakdown = SqlTools.Breakdowns.SqlServer.UpdateBreakdown;
using StatementParser = SqlTools.Statements.Snowflake.StatementParser;
using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.Breakdowns.Snowflake;

/// <summary>
/// Represents an UPDATE SQL statement breakdown with SET, FROM, and WHERE clauses for Snowflake.
/// </summary>
public class UpdateBreakdown : SqlServerUpdateBreakdown
{
    /// <inheritdoc/>
    protected override SqlTextRules TextRules => SqlTextRules.BackslashEscapes;

    private static readonly StatementParser SnowflakeParserInstance = new StatementParser();

    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateBreakdown"/> class.
    /// </summary>
    public UpdateBreakdown() : base()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateBreakdown"/> class.
    /// </summary>
    /// <param name="tableName">The table name.</param>
    /// <param name="setClause">The SET clause.</param>
    /// <param name="whereClause">The WHERE clause.</param>
    /// <param name="isMicrosoftSql">If true, uses Microsoft T-SQL parsing rules. If false, uses Snowflake parsing rules. Defaults to false.</param>
    public UpdateBreakdown(string tableName, string setClause, string whereClause, bool isMicrosoftSql = false)
        : base()
    {
        var parser = isMicrosoftSql ? Parser : SnowflakeParserInstance;

        var cleanTable = parser.ExtractSqlComments(tableName, out var tableComments);
        TableName.Clause = cleanTable.Trim();
        TableName.Comment = SqlUtils.JoinComments(tableComments);

        var cleanSet = parser.ExtractSqlComments(setClause, out var setComments);
        SetClause.Clause = cleanSet.Trim();
        SetClause.Comment = SqlUtils.JoinComments(setComments);

        var cleanWhere = parser.ExtractSqlComments(whereClause, out var whereComments);
        WhereClause.Clause = cleanWhere.Trim();
        WhereClause.Comment = SqlUtils.JoinComments(whereComments);
    }

    // GetSqlBreakdown() inherited from SqlServer.UpdateBreakdown — Snowflake's UPDATE syntax
    // (including the optional FROM clause) is identical at the formatter level, so no override needed.

    #region Parse Methods

    /// <summary>
    /// Parses a Snowflake UPDATE SQL statement into an UpdateBreakdown object.
    /// </summary>
    /// <param name="sql">The UPDATE SQL statement to parse.</param>
    /// <param name="isMicrosoftSql">If true, uses Microsoft T-SQL parsing rules. If false, uses Snowflake parsing rules. Defaults to false.</param>
    /// <returns>An UpdateBreakdown object representing the parsed statement.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static UpdateBreakdown Parse(string sql, bool isMicrosoftSql = false)
    {
        if (string.IsNullOrWhiteSpace(sql))
        {
            throw new ArgumentNullException(nameof(sql), "SQL statement cannot be null or empty.");
        }

        if (!TryParse(sql, out var result, out var error, isMicrosoftSql))
        {
            throw new FormatException($"Failed to parse {(isMicrosoftSql ? "T-SQL" : "Snowflake SQL")} UPDATE statement: {error}");
        }

        return result;
    }

    /// <summary>
    /// Attempts to parse a Snowflake UPDATE SQL statement into an UpdateBreakdown object.
    /// </summary>
    /// <param name="sql">The UPDATE SQL statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed UpdateBreakdown if successful, or null if parsing failed.</param>
    /// <param name="isMicrosoftSql">If true, uses Microsoft T-SQL parsing rules instead of Snowflake rules. Defaults to false.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out UpdateBreakdown result, bool isMicrosoftSql = false)
        => TryParse(sql, out result, out _, isMicrosoftSql);

    /// <summary>
    /// Attempts to parse a Snowflake UPDATE SQL statement into an UpdateBreakdown object.
    /// Handles Snowflake-specific syntax.
    /// </summary>
    /// <param name="sql">The UPDATE SQL statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed UpdateBreakdown if successful, or null if parsing failed.</param>
    /// <param name="errorMessage">When this method returns false, contains a message describing why parsing failed.</param>
    /// <param name="isMicrosoftSql">If true, uses Microsoft T-SQL parsing rules instead of Snowflake rules. Defaults to false.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out UpdateBreakdown result, out string errorMessage, bool isMicrosoftSql = false)
    {
        result = null!;
        errorMessage = null!;

        try
        {
            // If Microsoft SQL mode, delegate to base class
            if (isMicrosoftSql)
            {
                if (!SqlServerUpdateBreakdown.TryParse(sql, out var baseResult, out errorMessage))
                {
                    return false;
                }

                // Convert to Snowflake UpdateBreakdown
                result = new UpdateBreakdown
                {
                    TableName = baseResult.TableName,
                    SetClause = baseResult.SetClause,
                    FromClause = baseResult.FromClause,
                    WhereClause = baseResult.WhereClause,
                    SetupClauses = baseResult.SetupClauses,
                    FinishClauses = baseResult.FinishClauses
                };

                return true;
            }

            var parser = SnowflakeParserInstance;
            if (!SqlTools.Statements.SqlServer.ParsePreparation.TryRunPrelude(
                    sql, parser, @"^\s*UPDATE\b", "UPDATE",
                    out sql, out var setupClauses, out var finishClauses, out errorMessage))
            {
                return false;
            }

            // #142: split at the statement's own keywords, so a FROM or WHERE in a subquery stays in its clause.
            if (!SqlTools.Statements.SqlServer.ParsePreparation.TrySplitUpdateSql(
                    sql, out var tableName, out var setClause, out var fromClause, out var whereClause, out errorMessage))
            {
                return false;
            }

            result = new UpdateBreakdown(tableName, setClause, whereClause, isMicrosoftSql: false)
            {
                SetupClauses = setupClauses,
                FinishClauses = finishClauses
            };

            if (!string.IsNullOrWhiteSpace(fromClause))
            {
                var cleanFrom = parser.ExtractSqlComments(fromClause, out var fromComments);
                result.FromClause.Clause = cleanFrom.Trim();
                result.FromClause.Comment = SqlUtils.JoinComments(fromComments);
            }

            return true;
        }
        catch (Exception ex)
        {
            errorMessage = $"Unexpected error during parsing: {ex.Message}";
            return false;
        }
    }

    #endregion
}
