using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.Sqlite;
using SqlServerInsertBreakdown = SqlTools.Breakdowns.SqlServer.InsertBreakdown;

namespace SqlTools.Breakdowns.Sqlite;

/// <summary>
/// Represents a SQLite INSERT statement breakdown (#180): <c>INSERT [OR action] INTO table [(columns)]</c> with
/// one or more rows of VALUES or a SELECT, and SQLite's <c>ON CONFLICT</c> (upsert) and <c>RETURNING</c>, each kept
/// as its text.
/// </summary>
public class InsertBreakdown : SqlServerInsertBreakdown
{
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
    /// <param name="insertIntoClause">The column list, or empty for every column.</param>
    /// <param name="valuesClause">The first row's values.</param>
    public InsertBreakdown(string tableName, string insertIntoClause, string valuesClause)
        : base(tableName, insertIntoClause, valuesClause)
    {
    }

    /// <summary>
    /// Gets or sets what INSERT OR does on a conflict: REPLACE, IGNORE, ABORT, FAIL or ROLLBACK; null for a plain
    /// INSERT. <c>REPLACE INTO</c> is read as REPLACE.
    /// </summary>
    public string? ConflictAction { get; set; }

    /// <summary>
    /// Gets or sets the values of the rows after the first, which is in <c>ValuesClause</c>.
    /// </summary>
    public List<string> MoreRows { get; set; } = [];

    /// <summary>
    /// Gets or sets the SELECT whose rows are inserted. It's written instead of VALUES when it's set.
    /// </summary>
    public SqlClause SourceQuery { get; set; } = new();

    /// <summary>
    /// Gets or sets the text after <c>ON CONFLICT</c>, such as <c>(id) DO UPDATE SET name = excluded.name</c>.
    /// </summary>
    public SqlClause UpsertClause { get; set; } = new();

    /// <summary>
    /// Gets or sets the text after <c>RETURNING</c>.
    /// </summary>
    public SqlClause ReturningClause { get; set; } = new();

    /// <summary>
    /// Gets the INSERT statement.
    /// </summary>
    /// <returns>The INSERT SQL statement.</returns>
    protected override string GetSqlBreakdown()
    {
        var columns = string.IsNullOrWhiteSpace(InsertIntoClause.Clause) ? string.Empty : $" ({InsertIntoClause.Clause})";
        var comments = new[] { TableName.Comment, InsertIntoClause.Comment }.Where(comment => !string.IsNullOrWhiteSpace(comment));
        var sb = new StringBuilder();
        SqliteParsing.AppendSection(
            sb,
            ConflictAction is null ? "INSERT INTO" : $"INSERT OR {ConflictAction} INTO",
            new SqlClause { Clause = $"{TableName.Clause}{columns}", Comment = SqlUtils.JoinComments(comments) });

        if (string.IsNullOrWhiteSpace(SourceQuery.Clause))
        {
            var rows = MoreRows.Prepend(ValuesClause.Clause ?? string.Empty).Select(row => $"({row})");
            SqliteParsing.AppendSection(
                sb, "VALUES", new SqlClause { Clause = string.Join(",\n", rows), Comment = ValuesClause.Comment });
        }
        else
        {
            sb.AppendLine(SourceQuery.Clause);
        }

        SqliteParsing.AppendSection(sb, "ON CONFLICT", UpsertClause);
        SqliteParsing.AppendSection(sb, "RETURNING", ReturningClause);
        return sb.ToString();
    }

    /// <summary>
    /// Parses a SQLite INSERT or REPLACE statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <returns>The parsed statement.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new InsertBreakdown Parse(string sql) => SqliteParsing.Parse<InsertBreakdown>(sql, TryParse);

    /// <summary>
    /// Attempts to parse a SQLite INSERT or REPLACE statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The parsed statement if successful, or null if parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out InsertBreakdown result) => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a SQLite INSERT or REPLACE statement. A closing semicolon is left out.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The parsed statement if successful, or null if parsing failed.</param>
    /// <param name="errorMessage">Why parsing failed, or empty.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out InsertBreakdown result, out string errorMessage)
        => SqliteParsing.TryParse<InsertBreakdown>(
            sql, "INSERT [OR action] INTO table [(columns)] VALUES (values) or SELECT ...", Read, out result, out errorMessage);

    private static InsertBreakdown? Read(string statement)
        => DmlText.SplitInsert(statement) is not { } parts
            ? null
            : new InsertBreakdown(parts.Table, parts.Columns, parts.Rows.FirstOrDefault(string.Empty))
            {
                ConflictAction = parts.Action,
                // A comment in these rows is left out, as a -- one could hide the row's closing bracket.
                MoreRows = parts.Rows.Skip(1).Select(row => SqliteParsing.Clause(row).Clause ?? string.Empty).ToList(),
                SourceQuery = new SqlClause { Clause = parts.Query },
                UpsertClause = SqliteParsing.Clause(parts.Upsert),
                ReturningClause = SqliteParsing.Clause(parts.Returning)
            };
}
