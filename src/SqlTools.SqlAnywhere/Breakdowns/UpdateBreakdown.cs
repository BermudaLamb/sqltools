using System.Text;
using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Lexing;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.SqlAnywhere;
using SqlServerUpdateBreakdown = SqlTools.Breakdowns.SqlServer.UpdateBreakdown;

namespace SqlTools.Breakdowns.SqlAnywhere;

/// <summary>
/// Represents a SQL Anywhere UPDATE breakdown (#184): <c>UPDATE [TOP n | FIRST] table SET assignments
/// [FROM tables] [WHERE condition] [ORDER BY ...]</c>, the FROM listing the tables the condition joins to. SQL
/// Anywhere has no OUTPUT clause, so a statement with one isn't read.
/// </summary>
public class UpdateBreakdown : SqlServerUpdateBreakdown
{
    private static readonly Regex RowLimit = new(
        @"^(?:TOP\s+(?<count>\d+|\?|[:@]?[\p{L}_][\w$#@]*)|(?<first>FIRST))\s+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexDefaults.MatchTimeout);

    private static readonly Regex By = new(@"^BY\s+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexDefaults.MatchTimeout);

    /// <inheritdoc/>
    protected override SqlTextRules TextRules => SaText.Rules;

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
    /// <param name="setClause">The assignments.</param>
    /// <param name="whereClause">The condition; empty for every row.</param>
    public UpdateBreakdown(string tableName, string setClause, string whereClause) : base()
    {
        SaParsing.Fill(TableName, tableName);
        SaParsing.Fill(SetClause, setClause);
        SaParsing.Fill(WhereClause, whereClause);
    }

    /// <summary>
    /// Gets or sets the most rows the statement changes, as in <c>UPDATE TOP 10 t ...</c>; null for no limit.
    /// <c>FIRST</c> is read as 1, and written as <c>TOP 1</c>.
    /// </summary>
    public string? TopRows { get; set; }

    /// <summary>
    /// Gets or sets the order the rows are changed in, without its ORDER BY, which says which rows a TOP takes; empty
    /// for none.
    /// </summary>
    public SqlClause OrderByClause { get; set; } = new();

    /// <summary>
    /// Gets the UPDATE statement.
    /// </summary>
    /// <returns>The UPDATE SQL statement.</returns>
    protected override string GetSqlBreakdown()
    {
        var sb = new StringBuilder();
        SaParsing.Append(sb, string.IsNullOrEmpty(TopRows) ? "UPDATE" : $"UPDATE TOP {TopRows}", TableName);
        SaParsing.Append(sb, "SET", SetClause);
        SaParsing.Append(sb, "FROM", FromClause);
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
        var clone = (UpdateBreakdown)base.Clone();
        clone.TableName = SaParsing.Copy(TableName);
        clone.SetClause = SaParsing.Copy(SetClause);
        clone.FromClause = SaParsing.Copy(FromClause);
        clone.WhereClause = SaParsing.Copy(WhereClause);
        clone.OrderByClause = SaParsing.Copy(OrderByClause);
        return clone;
    }

    /// <summary>
    /// Parses a SQL Anywhere UPDATE statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="syntax">The dialect it's written in: Watcom SQL, the default, or Transact-SQL.</param>
    /// <returns>The statement's breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static UpdateBreakdown Parse(string sql, SqlAnywhereSyntax syntax = SqlAnywhereSyntax.Watcom)
        => SaParsing.Parse<UpdateBreakdown>(sql, syntax, TryParse);

    /// <summary>
    /// Attempts to parse a SQL Anywhere UPDATE statement written in Watcom SQL.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out UpdateBreakdown result) => TryParse(sql, SqlAnywhereSyntax.Watcom, out result, out _);

    /// <summary>
    /// Attempts to parse a SQL Anywhere UPDATE statement written in Watcom SQL.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out UpdateBreakdown result, out string errorMessage)
        => TryParse(sql, SqlAnywhereSyntax.Watcom, out result, out errorMessage);

    /// <summary>
    /// Attempts to parse a SQL Anywhere UPDATE statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="syntax">The dialect it's written in.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, SqlAnywhereSyntax syntax, out UpdateBreakdown result, out string errorMessage)
        => SaParsing.TryParse<UpdateBreakdown>(
            sql, syntax, "UPDATE [TOP n | FIRST] table SET assignments [FROM tables] [WHERE condition] [ORDER BY ...]", Read, out result, out errorMessage);

    private static UpdateBreakdown? Read(string statement)
    {
        if (ClauseText.Of(SaText.Lexer, statement, "UPDATE", "SET", "FROM", "WHERE", "ORDER") is not { } clauses) return null;

        var update = new UpdateBreakdown();
        clauses.Fill(update.TableName, "UPDATE");
        clauses.Fill(update.SetClause, "SET");
        clauses.Fill(update.FromClause, "FROM");
        clauses.Fill(update.WhereClause, "WHERE");
        clauses.Fill(update.OrderByClause, "ORDER");
        if (SaParsing.IsUsed(update.OrderByClause))
        {
            var by = By.Match(update.OrderByClause.Clause!);
            if (!by.Success) return null;
            update.OrderByClause.Clause = update.OrderByClause.Clause![by.Length..];
        }

        var limit = RowLimit.Match(update.TableName.Clause ?? string.Empty);
        if (limit.Success)
        {
            update.TopRows = limit.Groups["first"].Success ? "1" : limit.Groups["count"].Value;
            update.TableName.Clause = update.TableName.Clause![limit.Length..];
        }

        return SaParsing.IsUsed(update.TableName) && SaParsing.IsUsed(update.SetClause) ? update : null;
    }
}
