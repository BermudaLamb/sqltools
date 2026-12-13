using System.Collections;
using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.Statements.SqlServer;
using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.Breakdowns.SqlServer;

/// <summary>
/// Represents an INSERT SQL statement breakdown with column and value clauses for SQL Server.
/// </summary>
public class InsertBreakdown : SqlBreakdownBase
{
    protected readonly StatementParser Parser;

    /// <summary>
    /// Initializes a new instance of the <see cref="InsertBreakdown"/> class.
    /// </summary>
    public InsertBreakdown()
    {
        Parser = new StatementParser();
        TableName = new SqlClause();
        InsertIntoClause = new SqlClause();
        ValuesClause = new SqlClause();
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="InsertBreakdown"/> class.
    /// </summary>
    /// <param name="tableName">The table name.</param>
    /// <param name="insertIntoClause">The column list for the INSERT.</param>
    /// <param name="valuesClause">The values clause.</param>
    public InsertBreakdown(string tableName, string insertIntoClause, string valuesClause) : this()
    {
        var cleanTable = Parser.ExtractSqlComments(tableName, out var tableComments);
        TableName.Clause = cleanTable.Trim();
        TableName.Comment = tableComments.Count > 0 ? string.Join(" ", tableComments) : null;

        var cleanInsert = Parser.ExtractSqlComments(insertIntoClause, out var insertComments);
        InsertIntoClause.Clause = cleanInsert.Trim();
        InsertIntoClause.Comment = insertComments.Count > 0 ? string.Join(" ", insertComments) : null;

        var cleanValues = Parser.ExtractSqlComments(valuesClause, out var valuesComments);
        ValuesClause.Clause = cleanValues.Trim();
        ValuesClause.Comment = valuesComments.Count > 0 ? string.Join(" ", valuesComments) : null;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="InsertBreakdown"/> class from a list of column names.
    /// </summary>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnNames">The list of column names.</param>
    public InsertBreakdown(string tableName, List<string> columnNames) : this()
    {
        TableName.Clause = tableName;
        InsertIntoClause.Clause = SqlUtils.GetSqlSafeColumnList(columnNames);

        // Generate parameter names for values (SQL Server uses @parameter syntax)
        var valuesList = new List<string>();
        foreach (string item in columnNames)
        {
            // #142: a bracketed column gives @Name, not @[Name].
            valuesList.Add($"@{SqlUtils.GetParameterName(item)}");
        }
        ValuesClause.Clause = string.Join(",", valuesList);
    }

    /// <summary>
    /// Gets or sets the INSERT INTO clause (column list).
    /// </summary>
    public SqlClause InsertIntoClause { get; set; }

    /// <summary>
    /// Gets or sets the VALUES clause.
    /// </summary>
    public SqlClause ValuesClause { get; set; }

    /// <summary>
    /// Gets or sets the table name.
    /// </summary>
    public SqlClause TableName { get; set; }

    /// <summary>
    /// Gets the SQL breakdown as a string.
    /// </summary>
    /// <returns>The INSERT SQL statement.</returns>
    protected override string GetSqlBreakdown()
    {
        var sb = new StringBuilder();

        sb.AppendLine("INSERT INTO ");
        sb.Append($"     {TableName.Clause} (");
        sb.Append(InsertIntoClause.Clause);
        sb.AppendLine(")");
        sb.Append("     VALUES (");
        sb.Append(ValuesClause.Clause);
        sb.AppendLine(")");

        return sb.ToString();
    }

    #region Parse Methods

    /// <summary>
    /// Parses an INSERT SQL statement into an InsertBreakdown object.
    /// </summary>
    /// <param name="sql">The INSERT SQL statement to parse.</param>
    /// <returns>An InsertBreakdown object representing the parsed statement.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static InsertBreakdown Parse(string sql)
    {
        if (string.IsNullOrWhiteSpace(sql))
        {
            throw new ArgumentNullException(nameof(sql), "SQL statement cannot be null or empty.");
        }

        if (!TryParse(sql, out var result, out var error))
        {
            throw new FormatException($"Failed to parse INSERT statement: {error}");
        }

        return result;
    }

    /// <summary>
    /// Attempts to parse an INSERT SQL statement into an InsertBreakdown object.
    /// </summary>
    /// <param name="sql">The INSERT SQL statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed InsertBreakdown if successful, or null if parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out InsertBreakdown result)
        => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse an INSERT SQL statement into an InsertBreakdown object.
    /// </summary>
    /// <param name="sql">The INSERT SQL statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed InsertBreakdown if successful, or null if parsing failed.</param>
    /// <param name="errorMessage">When this method returns false, contains a message describing why parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out InsertBreakdown result, out string errorMessage)
    {
        result = null!;
        errorMessage = null!;

        try
        {
            if (!SqlTools.Statements.SqlServer.ParsePreparation.TryRunPrelude(
                    sql, new StatementParser(), @"^\s*INSERT\s+INTO\b", "INSERT INTO",
                    out sql, out var setupClauses, out var finishClauses, out errorMessage))
            {
                return false;
            }

            if (!SqlTools.Statements.SqlServer.ParsePreparation.TryMatchInsertSql(
                    sql, out var tableName, out var columnsClause, out var valuesClause, out errorMessage))
            {
                return false;
            }

            result = new InsertBreakdown(tableName, columnsClause, valuesClause)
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

