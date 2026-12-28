using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Lexing;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.SqlAnywhere;
using SqlServerInsertBreakdown = SqlTools.Breakdowns.SqlServer.InsertBreakdown;

namespace SqlTools.Breakdowns.SqlAnywhere;

/// <summary>
/// Represents a SQL Anywhere INSERT breakdown (#184):
/// <c>INSERT [INTO] table [(columns)] [ON EXISTING {ERROR | UPDATE | SKIP}]</c> with one row of VALUES, or with the
/// query (<c>[WITH AUTO NAME] SELECT ...</c>) or, in Transact-SQL, the EXEC that gives the rows. SQL Anywhere has no
/// OUTPUT clause, so a statement with one isn't read, and this package reads one row of VALUES.
/// </summary>
public class InsertBreakdown : SqlServerInsertBreakdown
{
    /// <inheritdoc/>
    protected override SqlTextRules TextRules => SaText.Rules;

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
    /// <param name="insertIntoClause">The column list; empty for none.</param>
    /// <param name="valuesClause">The row's values, without their brackets.</param>
    public InsertBreakdown(string tableName, string insertIntoClause, string valuesClause) : base()
    {
        SaParsing.Fill(TableName, tableName);
        SaParsing.Fill(InsertIntoClause, insertIntoClause);
        SaParsing.Fill(ValuesClause, valuesClause);
    }

    /// <summary>
    /// Gets or sets the query or the EXEC whose rows are inserted, as written, with its <c>WITH AUTO NAME</c> when it
    /// has one. It takes the place of VALUES when it's set.
    /// </summary>
    public SqlClause SourceQuery { get; set; } = new();

    /// <summary>
    /// Gets or sets what the statement does with a row whose primary key is already there, after
    /// <c>ON EXISTING</c>, as written: <c>ERROR</c>, <c>UPDATE</c>, <c>UPDATE DEFAULTS ON</c> or <c>SKIP</c>; null for
    /// none.
    /// </summary>
    public string? OnExisting { get; set; }

    /// <summary>
    /// Gets the INSERT statement.
    /// </summary>
    /// <returns>The INSERT SQL statement.</returns>
    protected override string GetSqlBreakdown()
    {
        var sb = new StringBuilder();
        var columns = SaParsing.IsUsed(InsertIntoClause) ? $" ({InsertIntoClause.Clause})" : string.Empty;
        SaParsing.Append(sb, "INSERT INTO", new SqlClause
        {
            Clause = TableName.Clause + columns,
            Comment = SaParsing.Comments(TableName.Comment, InsertIntoClause.Comment)
        });

        if (!string.IsNullOrWhiteSpace(OnExisting)) sb.Append("ON EXISTING ").AppendLine(OnExisting);
        if (SaParsing.IsUsed(SourceQuery))
        {
            SaParsing.Append(sb, string.Empty, SourceQuery);
            return sb.ToString();
        }

        SaParsing.Append(sb, "VALUES", new SqlClause { Clause = $"({ValuesClause.Clause})", Comment = ValuesClause.Comment });
        return sb.ToString();
    }

    /// <summary>
    /// Creates a deep clone of this statement.
    /// </summary>
    /// <returns>A cloned instance.</returns>
    public override object Clone()
    {
        var clone = (InsertBreakdown)base.Clone();
        clone.SourceQuery = SaParsing.Copy(SourceQuery);
        clone.TableName = SaParsing.Copy(TableName);
        clone.InsertIntoClause = SaParsing.Copy(InsertIntoClause);
        clone.ValuesClause = SaParsing.Copy(ValuesClause);
        return clone;
    }

    /// <summary>
    /// Parses a SQL Anywhere INSERT statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="syntax">The dialect it's written in: Watcom SQL, the default, or Transact-SQL.</param>
    /// <returns>The statement's breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static InsertBreakdown Parse(string sql, SqlAnywhereSyntax syntax = SqlAnywhereSyntax.Watcom)
        => SaParsing.Parse<InsertBreakdown>(sql, syntax, TryParse);

    /// <summary>
    /// Attempts to parse a SQL Anywhere INSERT statement written in Watcom SQL.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out InsertBreakdown result) => TryParse(sql, SqlAnywhereSyntax.Watcom, out result, out _);

    /// <summary>
    /// Attempts to parse a SQL Anywhere INSERT statement written in Watcom SQL.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out InsertBreakdown result, out string errorMessage)
        => TryParse(sql, SqlAnywhereSyntax.Watcom, out result, out errorMessage);

    /// <summary>
    /// Attempts to parse a SQL Anywhere INSERT statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="syntax">The dialect it's written in.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, SqlAnywhereSyntax syntax, out InsertBreakdown result, out string errorMessage)
        => SaParsing.TryParse<InsertBreakdown>(
            sql, syntax, "INSERT [INTO] table [(columns)] [ON EXISTING ...] VALUES (values), or a query", Read, out result, out errorMessage);

    private static InsertBreakdown? Read(string statement)
    {
        var tokens = SaText.Tokenize(statement);
        if (tokens.Count < 3 || !tokens[0].Is("INSERT")) return null;

        var table = tokens[1].Is("INTO") ? 2 : 1;
        var tableEnd = tokens.FindIndex(table, token => token.Depth == 0 && (token.Kind == RegexTokenKind.Open || IsSource(tokens, token) || token.Is("ON")));
        if (tableEnd <= table) return null;

        var source = tableEnd;
        var columns = string.Empty;
        if (tokens[tableEnd].Kind == RegexTokenKind.Open && !IsQueryInBrackets(tokens, tableEnd))
        {
            var close = SaText.ClosingIndex(tokens, tableEnd);
            if (close < 0 || close + 1 == tokens.Count) return null;
            columns = statement[tokens[tableEnd].End..tokens[close].Start];
            source = close + 1;
        }

        var tableText = statement[tokens[table].Start..tokens[tableEnd - 1].End];
        var insert = new InsertBreakdown();
        SaParsing.Fill(insert.TableName, tableText, statement[..tokens[tableEnd - 1].End]);
        SaParsing.Fill(insert.InsertIntoClause, columns, statement[tokens[tableEnd - 1].End..tokens[source].Start]);
        if (tokens[source].Is("ON"))
        {
            if (!SaText.At(tokens, source + 1).Is("EXISTING")) return null;

            var onEnd = tokens.FindIndex(source + 2, token => token.Depth == 0 && (IsSource(tokens, token) || token.Kind == RegexTokenKind.Open));
            if (onEnd <= source + 2) return null;
            insert.OnExisting = SaText.WithoutComments(statement[tokens[source + 2].Start..tokens[onEnd - 1].End], out _);
            source = onEnd;
        }

        if (!tokens[source].Is("VALUES"))
        {
            if (!IsSource(tokens, tokens[source]) && !IsQueryInBrackets(tokens, source)) return null;
            insert.SourceQuery.Clause = statement[tokens[source].Start..].Trim();
            return insert;
        }

        // One row, which ends the statement.
        var open = source + 1;
        if (open >= tokens.Count || tokens[open].Kind != RegexTokenKind.Open || SaText.ClosingIndex(tokens, open) != tokens.Count - 1) return null;

        SaParsing.Fill(insert.ValuesClause, statement[tokens[open].End..tokens[^1].Start], statement[tokens[source].Start..]);
        return insert;
    }

    // VALUES, SELECT, EXEC, or the WITH of WITH AUTO NAME.
    private static bool IsSource(List<RegexToken> tokens, RegexToken token)
        => token.IsAny("VALUES", "SELECT", "EXEC", "EXECUTE")
            || (token.Is("WITH") && SaText.At(tokens, tokens.IndexOf(token) + 1).Is("AUTO"));

    // (SELECT ...), or (SELECT ...) UNION ALL (SELECT ...).
    private static bool IsQueryInBrackets(List<RegexToken> tokens, int at)
    {
        var inside = tokens.FindIndex(at, token => token.Kind != RegexTokenKind.Open);
        return inside > at && tokens[inside].Is("SELECT");
    }
}
