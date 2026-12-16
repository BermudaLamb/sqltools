using System.Collections;
using SqlTools.SqlBreakdown.Utilities;
using SqlServerInsertBreakdown = SqlTools.Breakdowns.SqlServer.InsertBreakdown;
using StatementParser = SqlTools.Statements.Snowflake.StatementParser;

namespace SqlTools.Breakdowns.Snowflake;

/// <summary>
/// Represents an INSERT SQL statement breakdown with column and value clauses for Snowflake.
/// </summary>
public class InsertBreakdown : SqlServerInsertBreakdown
{
    /// <inheritdoc/>
    protected override SqlTextRules TextRules => SqlTextRules.BackslashEscapes;

    private static readonly StatementParser SnowflakeParserInstance = new StatementParser();

    /// <summary>
    /// Initializes a new instance of the <see cref="InsertBreakdown"/> class.
    /// </summary>
    public InsertBreakdown() : base()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="InsertBreakdown"/> class.
    /// </summary>
    /// <param name="tableName">The table name.</param>
    /// <param name="insertIntoClause">The column list for the INSERT.</param>
    /// <param name="valuesClause">The values clause.</param>
    /// <param name="isMicrosoftSql">If true, uses Microsoft T-SQL parsing rules. If false, uses Snowflake parsing rules. Defaults to false.</param>
    public InsertBreakdown(string tableName, string insertIntoClause, string valuesClause, bool isMicrosoftSql = false)
        : base()
    {
        var parser = isMicrosoftSql ? Parser : SnowflakeParserInstance;

        var cleanTable = parser.ExtractSqlComments(tableName, out var tableComments);
        TableName.Clause = cleanTable.Trim();
        TableName.Comment = SqlUtils.JoinComments(tableComments);

        var cleanInsert = parser.ExtractSqlComments(insertIntoClause, out var insertComments);
        InsertIntoClause.Clause = cleanInsert.Trim();
        InsertIntoClause.Comment = SqlUtils.JoinComments(insertComments);

        var cleanValues = parser.ExtractSqlComments(valuesClause, out var valuesComments);
        ValuesClause.Clause = cleanValues.Trim();
        ValuesClause.Comment = SqlUtils.JoinComments(valuesComments);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="InsertBreakdown"/> class from a list of column names.
    /// </summary>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnNames">The list of column names.</param>
    public InsertBreakdown(string tableName, List<string> columnNames)
        : base()
    {
        TableName.Clause = tableName;
        // #142: Snowflake names its columns plainly; brackets are SQL Server's.
        InsertIntoClause.Clause = string.Join(",", columnNames.Select(SqlUtils.GetParameterName));

        // Generate parameter names for values (Snowflake uses :parameter syntax)
        var valuesList = new List<string>();
        foreach (string item in columnNames)
        {
            valuesList.Add($":{SqlUtils.GetParameterName(item)}");
        }
        ValuesClause.Clause = string.Join(",", valuesList);
    }

    #region Parse Methods

    /// <summary>
    /// Parses a Snowflake INSERT SQL statement into an InsertBreakdown object.
    /// </summary>
    /// <param name="sql">The INSERT SQL statement to parse.</param>
    /// <param name="isMicrosoftSql">If true, uses Microsoft T-SQL parsing rules. If false, uses Snowflake parsing rules. Defaults to false.</param>
    /// <returns>An InsertBreakdown object representing the parsed statement.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static InsertBreakdown Parse(string sql, bool isMicrosoftSql = false)
    {
        if (string.IsNullOrWhiteSpace(sql))
        {
            throw new ArgumentNullException(nameof(sql), "SQL statement cannot be null or empty.");
        }

        if (!TryParse(sql, out var result, out var error, isMicrosoftSql))
        {
            throw new FormatException($"Failed to parse {(isMicrosoftSql ? "T-SQL" : "Snowflake SQL")} INSERT statement: {error}");
        }

        return result;
    }

    /// <summary>
    /// Attempts to parse a Snowflake INSERT SQL statement into an InsertBreakdown object.
    /// </summary>
    /// <param name="sql">The INSERT SQL statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed InsertBreakdown if successful, or null if parsing failed.</param>
    /// <param name="isMicrosoftSql">If true, uses Microsoft T-SQL parsing rules instead of Snowflake rules. Defaults to false.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out InsertBreakdown result, bool isMicrosoftSql = false)
        => TryParse(sql, out result, out _, isMicrosoftSql);

    /// <summary>
    /// Attempts to parse a Snowflake INSERT SQL statement into an InsertBreakdown object.
    /// Handles Snowflake-specific syntax.
    /// </summary>
    /// <param name="sql">The INSERT SQL statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed InsertBreakdown if successful, or null if parsing failed.</param>
    /// <param name="errorMessage">When this method returns false, contains a message describing why parsing failed.</param>
    /// <param name="isMicrosoftSql">If true, uses Microsoft T-SQL parsing rules instead of Snowflake rules. Defaults to false.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out InsertBreakdown result, out string errorMessage, bool isMicrosoftSql = false)
    {
        result = null!;
        errorMessage = null!;

        try
        {
            // If Microsoft SQL mode, delegate to base class
            if (isMicrosoftSql)
            {
                if (!SqlServerInsertBreakdown.TryParse(sql, out var baseResult, out errorMessage))
                {
                    return false;
                }

                // Convert to Snowflake InsertBreakdown
                result = new InsertBreakdown
                {
                    TableName = baseResult.TableName,
                    InsertIntoClause = baseResult.InsertIntoClause,
                    ValuesClause = baseResult.ValuesClause,
                    SetupClauses = baseResult.SetupClauses,
                    FinishClauses = baseResult.FinishClauses
                };

                return true;
            }

            if (!SqlTools.Statements.SqlServer.ParsePreparation.TryRunPrelude(
                    sql, SnowflakeParserInstance, @"^\s*INSERT\s+INTO\b", "INSERT INTO",
                    out sql, out var setupClauses, out var finishClauses, out errorMessage))
            {
                return false;
            }

            if (!SqlTools.Statements.SqlServer.ParsePreparation.TryMatchInsertSql(
                    sql, out var tableName, out var columnsClause, out var valuesClause, out errorMessage))
            {
                return false;
            }

            result = new InsertBreakdown(tableName, columnsClause, valuesClause, isMicrosoftSql: false)
            {
                SetupClauses = setupClauses,
                FinishClauses = finishClauses
            };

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

