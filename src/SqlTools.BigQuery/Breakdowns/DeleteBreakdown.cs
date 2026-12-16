using System.Text;
using SqlTools.Statements.BigQuery;
using SqlServerDeleteBreakdown = SqlTools.Breakdowns.SqlServer.DeleteBreakdown;
using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.Breakdowns.BigQuery;

/// <summary>
/// Represents a BigQuery DELETE breakdown (#181): <c>DELETE [FROM] table [alias] WHERE condition</c>.
/// </summary>
public class DeleteBreakdown : SqlServerDeleteBreakdown
{
    /// <inheritdoc/>
    protected override SqlTextRules TextRules => SqlTextRules.BackslashEscapes | SqlTextRules.HashComments;

    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteBreakdown"/> class.
    /// </summary>
    public DeleteBreakdown() : base()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteBreakdown"/> class.
    /// </summary>
    /// <param name="fromClause">The table name, and its alias if it has one.</param>
    /// <param name="whereClause">The condition, which BigQuery requires.</param>
    public DeleteBreakdown(string fromClause, string whereClause) : base()
    {
        BigQueryParsing.Fill(FromClause, fromClause);
        BigQueryParsing.Fill(WhereClause, whereClause);
    }

    /// <summary>
    /// Gets the DELETE statement, with the FROM that BigQuery lets you leave out.
    /// </summary>
    /// <returns>The DELETE SQL statement.</returns>
    protected override string GetSqlBreakdown()
    {
        var sb = new StringBuilder();
        BigQueryParsing.Append(sb, "DELETE FROM", FromClause);
        BigQueryParsing.Append(sb, "WHERE", WhereClause);
        return sb.ToString();
    }

    /// <summary>
    /// Parses a BigQuery DELETE statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <returns>The statement's breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new DeleteBreakdown Parse(string sql) => BigQueryParsing.Parse<DeleteBreakdown>(sql, TryParse);

    /// <summary>
    /// Attempts to parse a BigQuery DELETE statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out DeleteBreakdown result) => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a BigQuery DELETE statement. A closing semicolon is left out.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out DeleteBreakdown result, out string errorMessage)
        => BigQueryParsing.TryParse<DeleteBreakdown>(
            sql, "DELETE [FROM] table WHERE condition", Read, out result, out errorMessage);

    private static DeleteBreakdown? Read(string statement)
    {
        if (ClauseText.Of(statement, "DELETE", "FROM", "WHERE") is not { } clauses) return null;

        // The table is after DELETE or after FROM, never both.
        var delete = new DeleteBreakdown();
        clauses.Fill(delete.FromClause, "DELETE");
        var (table, comment) = (delete.FromClause.Clause, delete.FromClause.Comment);
        clauses.Fill(delete.FromClause, "FROM");
        clauses.Fill(delete.WhereClause, "WHERE");
        if (string.IsNullOrEmpty(delete.FromClause.Clause)) return null;
        if (!string.IsNullOrEmpty(table)) return clauses.Raw("FROM").Length == 0 ? delete : null;

        delete.FromClause.Comment = BigQueryParsing.Comments(comment, delete.FromClause.Comment);
        return delete;
    }
}
