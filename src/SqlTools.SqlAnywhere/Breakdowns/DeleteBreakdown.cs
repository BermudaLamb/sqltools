using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.SqlAnywhere;
using SqlServerDeleteBreakdown = SqlTools.Breakdowns.SqlServer.DeleteBreakdown;

namespace SqlTools.Breakdowns.SqlAnywhere;

/// <summary>
/// Represents a SQL Anywhere DELETE breakdown (#184):
/// <c>DELETE [TOP n | FIRST] [FROM] table [FROM tables] [WHERE condition] [ORDER BY ...]</c>. The table rows are
/// deleted from is the <c>FromClause</c>, and the tables after a second FROM, which the condition joins to, are the
/// <see cref="FromTablesClause"/>. SQL Anywhere has no OUTPUT clause, so a statement with one isn't read.
/// </summary>
public class DeleteBreakdown : SqlServerDeleteBreakdown
{
    /// <inheritdoc/>
    protected override SqlTextRules TextRules => SaText.Rules;

    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteBreakdown"/> class.
    /// </summary>
    public DeleteBreakdown() : base()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteBreakdown"/> class.
    /// </summary>
    /// <param name="fromClause">The table rows are deleted from.</param>
    /// <param name="whereClause">The condition; empty for every row.</param>
    public DeleteBreakdown(string fromClause, string whereClause) : base()
    {
        SaParsing.Fill(FromClause, fromClause);
        SaParsing.Fill(WhereClause, whereClause);
    }

    /// <summary>
    /// Gets or sets the tables the condition joins to, after the second FROM, as in
    /// <c>DELETE orders FROM orders KEY JOIN customers WHERE ...</c>; empty for none.
    /// </summary>
    public SqlClause FromTablesClause { get; set; } = new();

    /// <summary>
    /// Gets or sets the most rows the statement deletes, as in <c>DELETE TOP 10 FROM t</c>; null for no limit.
    /// <c>FIRST</c> is read as 1, and written as <c>TOP 1</c>.
    /// </summary>
    public string? TopRows { get; set; }

    /// <summary>
    /// Gets or sets the order the rows are deleted in, without its ORDER BY, which says which rows a TOP takes; empty
    /// for none.
    /// </summary>
    public SqlClause OrderByClause { get; set; } = new();

    /// <summary>
    /// Gets the DELETE statement, with the first FROM, which SQL Anywhere lets you leave out.
    /// </summary>
    /// <returns>The DELETE SQL statement.</returns>
    protected override string GetSqlBreakdown()
    {
        var sb = new StringBuilder();
        SaParsing.Append(sb, string.IsNullOrEmpty(TopRows) ? "DELETE FROM" : $"DELETE TOP {TopRows} FROM", FromClause);
        SaParsing.Append(sb, "FROM", FromTablesClause);
        SaParsing.Append(sb, "WHERE", WhereClause);
        SaParsing.Append(sb, "ORDER BY", OrderByClause);
        return sb.ToString();
    }

    /// <summary>
    /// Creates a deep clone of this statement.
    /// </summary>
    /// <returns>A cloned instance.</returns>
    public override object Clone()
    {
        var clone = (DeleteBreakdown)base.Clone();
        clone.FromClause = SaParsing.Copy(FromClause);
        clone.FromTablesClause = SaParsing.Copy(FromTablesClause);
        clone.WhereClause = SaParsing.Copy(WhereClause);
        clone.OrderByClause = SaParsing.Copy(OrderByClause);
        return clone;
    }

    /// <summary>
    /// Parses a SQL Anywhere DELETE statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="syntax">The dialect it's written in: Watcom SQL, the default, or Transact-SQL.</param>
    /// <returns>The statement's breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static DeleteBreakdown Parse(string sql, SqlAnywhereSyntax syntax = SqlAnywhereSyntax.Watcom)
        => SaParsing.Parse<DeleteBreakdown>(sql, syntax, TryParse);

    /// <summary>
    /// Attempts to parse a SQL Anywhere DELETE statement written in Watcom SQL.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out DeleteBreakdown result) => TryParse(sql, SqlAnywhereSyntax.Watcom, out result, out _);

    /// <summary>
    /// Attempts to parse a SQL Anywhere DELETE statement written in Watcom SQL.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out DeleteBreakdown result, out string errorMessage)
        => TryParse(sql, SqlAnywhereSyntax.Watcom, out result, out errorMessage);

    /// <summary>
    /// Attempts to parse a SQL Anywhere DELETE statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="syntax">The dialect it's written in.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, SqlAnywhereSyntax syntax, out DeleteBreakdown result, out string errorMessage)
        => SaParsing.TryParse<DeleteBreakdown>(
            sql, syntax, "DELETE [TOP n | FIRST] [FROM] table [FROM tables] [WHERE condition] [ORDER BY ...]", Read, out result, out errorMessage);

    private static DeleteBreakdown? Read(string statement)
    {
        var tokens = SaText.Tokenize(statement);
        if (!tokens[0].Is("DELETE")) return null;

        var delete = new DeleteBreakdown();
        var at = 1;
        delete.TopRows = SaParsing.RowLimitAt(statement, tokens, ref at);
        if (SaText.At(tokens, at).Is("FROM")) at++;

        var order = tokens.FindIndex(at, token => token.Depth == 0 && token.Is("ORDER"));
        var where = tokens.FindIndex(at, token => token.Depth == 0 && token.Is("WHERE"));
        if (where > order && order >= 0) return null;

        var whereEnd = order < 0 ? tokens.Count : order;
        var end = where < 0 ? whereEnd : where;
        var from = tokens.FindIndex(at, token => token.Depth == 0 && token.Is("FROM"));
        var tableEnd = from >= 0 && from < end ? from : end;
        if (tableEnd <= at) return null;

        // The comments before the table go with it.
        SaParsing.Fill(delete.FromClause, statement[tokens[at].Start..tokens[tableEnd - 1].End], statement[..tokens[tableEnd - 1].End]);
        if (tableEnd < end)
        {
            if (tableEnd + 1 == end) return null;
            SaParsing.Fill(delete.FromTablesClause, statement[tokens[tableEnd + 1].Start..tokens[end - 1].End], statement[tokens[tableEnd].Start..tokens[end - 1].End]);
        }

        if (where >= 0)
        {
            if (where + 1 == whereEnd) return null;
            var textEnd = order < 0 ? statement.Length : tokens[order].Start;
            SaParsing.Fill(delete.WhereClause, statement[tokens[where + 1].Start..textEnd].Trim(), statement[tokens[where].Start..textEnd]);
        }

        if (order >= 0)
        {
            if (!SaText.At(tokens, order + 1).Is("BY") || order + 2 >= tokens.Count) return null;
            SaParsing.Fill(delete.OrderByClause, statement[tokens[order + 2].Start..], statement[tokens[order].Start..]);
        }

        return delete;
    }
}
