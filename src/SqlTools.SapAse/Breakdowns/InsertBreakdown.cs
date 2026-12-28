using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Lexing;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.SapAse;
using SqlServerInsertBreakdown = SqlTools.Breakdowns.SqlServer.InsertBreakdown;

namespace SqlTools.Breakdowns.SapAse;

/// <summary>
/// Represents a SAP ASE INSERT breakdown (#183): <c>INSERT [INTO] table [(columns)]</c> with one row of VALUES, or
/// with the query or the EXEC that gives the rows. ASE's VALUES has one row and it has no OUTPUT clause, so a
/// statement with more rows or an OUTPUT isn't read.
/// </summary>
public class InsertBreakdown : SqlServerInsertBreakdown
{
    /// <inheritdoc/>
    protected override SqlTextRules TextRules => AseText.Rules;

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
        AseParsing.Fill(TableName, tableName);
        AseParsing.Fill(InsertIntoClause, insertIntoClause);
        AseParsing.Fill(ValuesClause, valuesClause);
    }

    /// <summary>
    /// Gets or sets the query or the EXEC whose rows are inserted, as written. It takes the place of VALUES when it's set.
    /// </summary>
    public SqlClause SourceQuery { get; set; } = new();

    /// <summary>
    /// Gets the INSERT statement.
    /// </summary>
    /// <returns>The INSERT SQL statement.</returns>
    protected override string GetSqlBreakdown()
    {
        var sb = new StringBuilder();
        var columns = AseParsing.IsUsed(InsertIntoClause) ? $" ({InsertIntoClause.Clause})" : string.Empty;
        AseParsing.Append(sb, "INSERT INTO", new SqlClause
        {
            Clause = TableName.Clause + columns,
            Comment = AseParsing.Comments(TableName.Comment, InsertIntoClause.Comment)
        });

        if (AseParsing.IsUsed(SourceQuery))
        {
            AseParsing.Append(sb, string.Empty, SourceQuery);
            return sb.ToString();
        }

        AseParsing.Append(sb, "VALUES", new SqlClause { Clause = $"({ValuesClause.Clause})", Comment = ValuesClause.Comment });
        return sb.ToString();
    }

    /// <summary>
    /// Creates a deep clone of this statement.
    /// </summary>
    /// <returns>A cloned instance.</returns>
    public override object Clone()
    {
        var clone = (InsertBreakdown)base.Clone();
        clone.SourceQuery = AseParsing.Copy(SourceQuery);
        clone.TableName = AseParsing.Copy(TableName);
        clone.InsertIntoClause = AseParsing.Copy(InsertIntoClause);
        clone.ValuesClause = AseParsing.Copy(ValuesClause);
        return clone;
    }

    /// <summary>
    /// Parses a SAP ASE INSERT statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <returns>The statement's breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new InsertBreakdown Parse(string sql) => AseParsing.Parse<InsertBreakdown>(sql, TryParse);

    /// <summary>
    /// Attempts to parse a SAP ASE INSERT statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out InsertBreakdown result) => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a SAP ASE INSERT statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out InsertBreakdown result, out string errorMessage)
        => AseParsing.TryParse<InsertBreakdown>(
            sql, "INSERT [INTO] table [(columns)] VALUES (values), a query or an EXEC", Read, out result, out errorMessage);

    private static InsertBreakdown? Read(string statement)
    {
        var tokens = AseText.Tokenize(statement);
        if (tokens.Count < 3 || !tokens[0].Is("INSERT")) return null;

        var table = tokens[1].Is("INTO") ? 2 : 1;
        var tableEnd = tokens.FindIndex(table, token => token.Depth == 0 && (token.Kind == RegexTokenKind.Open || IsSource(token)));
        if (tableEnd <= table) return null;

        var source = tableEnd;
        var columns = string.Empty;
        if (tokens[tableEnd].Kind == RegexTokenKind.Open && !IsQueryInBrackets(tokens, tableEnd))
        {
            var close = AseText.ClosingIndex(tokens, tableEnd);
            if (close < 0 || close + 1 == tokens.Count) return null;
            columns = statement[tokens[tableEnd].End..tokens[close].Start];
            source = close + 1;
        }

        var tableText = statement[tokens[table].Start..tokens[tableEnd - 1].End];
        var insert = new InsertBreakdown();
        AseParsing.Fill(insert.TableName, tableText, statement[..tokens[tableEnd - 1].End]);
        AseParsing.Fill(insert.InsertIntoClause, columns, statement[tokens[tableEnd - 1].End..tokens[source].Start]);
        if (!tokens[source].Is("VALUES"))
        {
            if (!IsSource(tokens[source]) && !IsQueryInBrackets(tokens, source)) return null;
            insert.SourceQuery.Clause = statement[tokens[source].Start..].Trim();
            return insert;
        }

        // One row, which ends the statement.
        var open = source + 1;
        if (open >= tokens.Count || tokens[open].Kind != RegexTokenKind.Open || AseText.ClosingIndex(tokens, open) != tokens.Count - 1) return null;

        AseParsing.Fill(insert.ValuesClause, statement[tokens[open].End..tokens[^1].Start], statement[tokens[source].Start..]);
        return insert;
    }

    private static bool IsSource(RegexToken token) => token.IsAny("VALUES", "SELECT", "EXEC", "EXECUTE");

    // (SELECT ...), or (SELECT ...) UNION ALL (SELECT ...).
    private static bool IsQueryInBrackets(List<RegexToken> tokens, int at)
    {
        var inside = tokens.FindIndex(at, token => token.Kind != RegexTokenKind.Open);
        return inside > at && tokens[inside].Is("SELECT");
    }
}
