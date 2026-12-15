using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.Statements.Sqlite;
using SqlServerUpdateBreakdown = SqlTools.Breakdowns.SqlServer.UpdateBreakdown;

namespace SqlTools.Breakdowns.Sqlite;

/// <summary>
/// Represents a SQLite UPDATE statement breakdown (#180): <c>UPDATE [OR action] table SET assignments [FROM tables]
/// [WHERE condition] [RETURNING ...]</c>. The table may have an alias.
/// </summary>
public class UpdateBreakdown : SqlServerUpdateBreakdown
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateBreakdown"/> class.
    /// </summary>
    public UpdateBreakdown() : base()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateBreakdown"/> class.
    /// </summary>
    /// <param name="tableName">The table name, and its alias if it has one.</param>
    /// <param name="setClause">The SET clause.</param>
    /// <param name="whereClause">The WHERE clause.</param>
    public UpdateBreakdown(string tableName, string setClause, string whereClause)
        : base(tableName, setClause, whereClause)
    {
    }

    /// <summary>
    /// Gets or sets what UPDATE OR does on a conflict: REPLACE, IGNORE, ABORT, FAIL or ROLLBACK; null for a plain UPDATE.
    /// </summary>
    public string? ConflictAction { get; set; }

    /// <summary>
    /// Gets or sets the text after <c>RETURNING</c>.
    /// </summary>
    public SqlClause ReturningClause { get; set; } = new();

    /// <summary>
    /// Gets the UPDATE statement.
    /// </summary>
    /// <returns>The UPDATE SQL statement.</returns>
    protected override string GetSqlBreakdown()
    {
        var sb = new StringBuilder();
        SqliteParsing.AppendSection(sb, ConflictAction is null ? "UPDATE" : $"UPDATE OR {ConflictAction}", TableName);
        SqliteParsing.AppendSection(sb, "SET", SetClause);
        SqliteParsing.AppendSection(sb, "FROM", FromClause);
        SqliteParsing.AppendSection(sb, "WHERE", WhereClause);
        SqliteParsing.AppendSection(sb, "RETURNING", ReturningClause);
        return sb.ToString();
    }

    /// <summary>
    /// Parses a SQLite UPDATE statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <returns>The parsed statement.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new UpdateBreakdown Parse(string sql) => SqliteParsing.Parse<UpdateBreakdown>(sql, TryParse);

    /// <summary>
    /// Attempts to parse a SQLite UPDATE statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The parsed statement if successful, or null if parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out UpdateBreakdown result) => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a SQLite UPDATE statement. A closing semicolon is left out.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The parsed statement if successful, or null if parsing failed.</param>
    /// <param name="errorMessage">Why parsing failed, or empty.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out UpdateBreakdown result, out string errorMessage)
        => SqliteParsing.TryParse<UpdateBreakdown>(
            sql, "UPDATE [OR action] table SET column = value [WHERE condition]", Read, out result, out errorMessage);

    private static UpdateBreakdown? Read(string statement)
        => DmlText.SplitUpdate(statement) is not { } parts
            ? null
            : new UpdateBreakdown(parts.Table, parts.Assignments, parts.Where)
            {
                ConflictAction = parts.Action,
                FromClause = SqliteParsing.Clause(parts.From),
                ReturningClause = SqliteParsing.Clause(parts.Returning)
            };
}
