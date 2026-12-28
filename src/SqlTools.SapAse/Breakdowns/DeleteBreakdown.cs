using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Lexing;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.SapAse;
using SqlServerDeleteBreakdown = SqlTools.Breakdowns.SqlServer.DeleteBreakdown;

namespace SqlTools.Breakdowns.SapAse;

/// <summary>
/// Represents a SAP ASE DELETE breakdown (#183): <c>DELETE [TOP n] [FROM] table [FROM tables] [WHERE condition]</c>.
/// The table rows are deleted from is the <c>FromClause</c>, and the tables after a second FROM, which the condition
/// joins to, are the <see cref="FromTablesClause"/>. ASE has no OUTPUT clause, so a statement with one isn't read.
/// </summary>
public class DeleteBreakdown : SqlServerDeleteBreakdown
{
    /// <inheritdoc/>
    protected override SqlTextRules TextRules => AseText.Rules;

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
        AseParsing.Fill(FromClause, fromClause);
        AseParsing.Fill(WhereClause, whereClause);
    }

    /// <summary>
    /// Gets or sets the tables the condition joins to, after the second FROM, as in
    /// <c>DELETE orders FROM orders, customers WHERE ...</c>; empty for none.
    /// </summary>
    public SqlClause FromTablesClause { get; set; } = new();

    /// <summary>
    /// Gets or sets the most rows the statement deletes, as in <c>DELETE TOP 10 FROM t</c>; null for no limit.
    /// </summary>
    public string? TopRows { get; set; }

    /// <summary>
    /// Gets the DELETE statement, with the first FROM, which ASE lets you leave out.
    /// </summary>
    /// <returns>The DELETE SQL statement.</returns>
    protected override string GetSqlBreakdown()
    {
        var sb = new StringBuilder();
        AseParsing.Append(sb, string.IsNullOrEmpty(TopRows) ? "DELETE FROM" : $"DELETE TOP {TopRows} FROM", FromClause);
        AseParsing.Append(sb, "FROM", FromTablesClause);
        AseParsing.Append(sb, "WHERE", WhereClause);
        return sb.ToString();
    }

    /// <summary>
    /// Creates a deep clone of this statement.
    /// </summary>
    /// <returns>A cloned instance.</returns>
    public override object Clone()
    {
        var clone = (DeleteBreakdown)base.Clone();
        clone.FromClause = AseParsing.Copy(FromClause);
        clone.FromTablesClause = AseParsing.Copy(FromTablesClause);
        clone.WhereClause = AseParsing.Copy(WhereClause);
        return clone;
    }

    /// <summary>
    /// Parses a SAP ASE DELETE statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <returns>The statement's breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new DeleteBreakdown Parse(string sql) => AseParsing.Parse<DeleteBreakdown>(sql, TryParse);

    /// <summary>
    /// Attempts to parse a SAP ASE DELETE statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out DeleteBreakdown result) => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a SAP ASE DELETE statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out DeleteBreakdown result, out string errorMessage)
        => AseParsing.TryParse<DeleteBreakdown>(
            sql, "DELETE [TOP n] [FROM] table [FROM tables] [WHERE condition]", Read, out result, out errorMessage);

    private static DeleteBreakdown? Read(string statement)
    {
        var tokens = AseText.Tokenize(statement);
        if (!tokens[0].Is("DELETE")) return null;

        var delete = new DeleteBreakdown();
        var at = 1;
        if (At(tokens, at).Is("TOP") && At(tokens, at + 1).Kind == RegexTokenKind.Number)
        {
            delete.TopRows = statement[tokens[at + 1].Start..tokens[at + 1].End];
            at += 2;
        }

        if (At(tokens, at).Is("FROM")) at++;
        var where = tokens.FindIndex(at, token => token.Depth == 0 && token.Is("WHERE"));
        var end = where < 0 ? tokens.Count : where;
        var from = tokens.FindIndex(at, token => token.Depth == 0 && token.Is("FROM"));
        var tableEnd = from >= 0 && from < end ? from : end;
        if (tableEnd <= at) return null;

        // The comments before the table go with it.
        AseParsing.Fill(delete.FromClause, statement[tokens[at].Start..tokens[tableEnd - 1].End], statement[..tokens[tableEnd - 1].End]);
        if (tableEnd < end)
        {
            if (tableEnd + 1 == end) return null;
            AseParsing.Fill(delete.FromTablesClause, statement[tokens[tableEnd + 1].Start..tokens[end - 1].End], statement[tokens[tableEnd].Start..tokens[end - 1].End]);
        }

        if (where >= 0)
        {
            if (where + 1 == tokens.Count) return null;
            AseParsing.Fill(delete.WhereClause, statement[tokens[where + 1].Start..].Trim(), statement[tokens[where].Start..]);
        }

        return delete;
    }

    private static RegexToken At(List<RegexToken> tokens, int k) => k < tokens.Count ? tokens[k] : default;
}
