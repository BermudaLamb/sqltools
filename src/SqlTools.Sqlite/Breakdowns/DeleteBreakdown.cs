using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.Statements.Sqlite;
using SqlServerDeleteBreakdown = SqlTools.Breakdowns.SqlServer.DeleteBreakdown;

namespace SqlTools.Breakdowns.Sqlite;

/// <summary>
/// Represents a SQLite DELETE statement breakdown (#180): <c>DELETE FROM table [WHERE condition] [RETURNING ...]</c>.
/// </summary>
public class DeleteBreakdown : SqlServerDeleteBreakdown
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteBreakdown"/> class.
    /// </summary>
    public DeleteBreakdown() : base()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteBreakdown"/> class.
    /// </summary>
    /// <param name="fromClause">The table, and its alias if it has one.</param>
    /// <param name="whereClause">The WHERE clause.</param>
    public DeleteBreakdown(string fromClause, string whereClause) : base(fromClause, whereClause)
    {
    }

    /// <summary>
    /// Gets or sets the text after <c>RETURNING</c>.
    /// </summary>
    public SqlClause ReturningClause { get; set; } = new();

    /// <summary>
    /// Gets the DELETE statement. SQLite has no DELETE clause before FROM.
    /// </summary>
    /// <returns>The DELETE SQL statement.</returns>
    protected override string GetSqlBreakdown()
    {
        var sb = new StringBuilder();
        SqliteParsing.AppendSection(sb, "DELETE FROM", FromClause);
        SqliteParsing.AppendSection(sb, "WHERE", WhereClause);
        SqliteParsing.AppendSection(sb, "RETURNING", ReturningClause);
        return sb.ToString();
    }

    /// <summary>
    /// Parses a SQLite DELETE statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <returns>The parsed statement.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new DeleteBreakdown Parse(string sql) => SqliteParsing.Parse<DeleteBreakdown>(sql, TryParse);

    /// <summary>
    /// Attempts to parse a SQLite DELETE statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The parsed statement if successful, or null if parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out DeleteBreakdown result) => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a SQLite DELETE statement. A closing semicolon is left out.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The parsed statement if successful, or null if parsing failed.</param>
    /// <param name="errorMessage">Why parsing failed, or empty.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out DeleteBreakdown result, out string errorMessage)
        => SqliteParsing.TryParse<DeleteBreakdown>(
            sql, "DELETE FROM table [WHERE condition]", Read, out result, out errorMessage);

    private static DeleteBreakdown? Read(string statement)
        => DmlText.SplitDelete(statement) is { } parts
            ? new DeleteBreakdown(parts.Table, parts.Where) { ReturningClause = SqliteParsing.Clause(parts.Returning) }
            : null;
}
