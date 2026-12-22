using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.Redshift;
using SqlServerDeleteBreakdown = SqlTools.Breakdowns.SqlServer.DeleteBreakdown;

namespace SqlTools.Breakdowns.Redshift;

/// <summary>
/// Represents a Redshift DELETE breakdown (#182): <c>DELETE [FROM] table [[AS] alias] [USING tables] [WHERE condition]</c>.
/// Redshift has no RETURNING, so a statement with one isn't read.
/// </summary>
public class DeleteBreakdown : SqlServerDeleteBreakdown
{
    /// <inheritdoc/>
    protected override SqlTextRules TextRules => RedshiftText.Rules;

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
    /// <param name="whereClause">The condition; empty for every row.</param>
    public DeleteBreakdown(string fromClause, string whereClause) : base()
    {
        RedshiftParsing.Fill(FromClause, fromClause);
        RedshiftParsing.Fill(WhereClause, whereClause);
    }

    /// <summary>
    /// Gets or sets the other tables the condition joins to, after USING; empty for none.
    /// </summary>
    public SqlClause UsingClause { get; set; } = new();

    /// <summary>
    /// Gets the DELETE statement, with the FROM that Redshift lets you leave out.
    /// </summary>
    /// <returns>The DELETE SQL statement.</returns>
    protected override string GetSqlBreakdown()
    {
        var sb = new StringBuilder();
        RedshiftParsing.Append(sb, "DELETE FROM", FromClause);
        RedshiftParsing.Append(sb, "USING", UsingClause);
        RedshiftParsing.Append(sb, "WHERE", WhereClause);
        return sb.ToString();
    }

    /// <summary>
    /// Creates a deep clone of this statement.
    /// </summary>
    /// <returns>A cloned instance.</returns>
    public override object Clone()
    {
        var clone = (DeleteBreakdown)base.Clone();
        clone.FromClause = RedshiftParsing.Copy(FromClause);
        clone.UsingClause = RedshiftParsing.Copy(UsingClause);
        clone.WhereClause = RedshiftParsing.Copy(WhereClause);
        return clone;
    }

    /// <summary>
    /// Parses a Redshift DELETE statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <returns>The statement's breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new DeleteBreakdown Parse(string sql) => RedshiftParsing.Parse<DeleteBreakdown>(sql, TryParse);

    /// <summary>
    /// Attempts to parse a Redshift DELETE statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out DeleteBreakdown result) => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a Redshift DELETE statement. A closing semicolon is left out.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out DeleteBreakdown result, out string errorMessage)
        => RedshiftParsing.TryParse<DeleteBreakdown>(
            sql, "DELETE [FROM] table [USING tables] [WHERE condition]", Read, out result, out errorMessage);

    private static DeleteBreakdown? Read(string statement)
    {
        if (ClauseText.Of(statement, "DELETE", "FROM", "USING", "WHERE") is not { } clauses) return null;

        // The table is after DELETE or after FROM, never both.
        var delete = new DeleteBreakdown();
        clauses.Fill(delete.FromClause, "DELETE");
        var (table, comment) = (delete.FromClause.Clause, delete.FromClause.Comment);
        clauses.Fill(delete.FromClause, "FROM");
        clauses.Fill(delete.UsingClause, "USING");
        clauses.Fill(delete.WhereClause, "WHERE");
        if (string.IsNullOrEmpty(delete.FromClause.Clause)) return null;
        if (!string.IsNullOrEmpty(table)) return clauses.Raw("FROM").Length == 0 ? delete : null;

        delete.FromClause.Comment = RedshiftParsing.Comments(comment, delete.FromClause.Comment);
        return delete;
    }
}
