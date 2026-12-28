using System.Text;
using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Lexing;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.SapAse;
using SqlServerUpdateBreakdown = SqlTools.Breakdowns.SqlServer.UpdateBreakdown;

namespace SqlTools.Breakdowns.SapAse;

/// <summary>
/// Represents a SAP ASE UPDATE breakdown (#183): <c>UPDATE [TOP n] table SET assignments [FROM tables]
/// [WHERE condition]</c>, the FROM listing the tables the condition joins to. ASE has no OUTPUT clause, so a statement
/// with one isn't read.
/// </summary>
public class UpdateBreakdown : SqlServerUpdateBreakdown
{
    private static readonly Regex Top = new(
        @"^TOP\s+(?<count>\d+)\s+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexDefaults.MatchTimeout);

    /// <inheritdoc/>
    protected override SqlTextRules TextRules => AseText.Rules;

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
        AseParsing.Fill(TableName, tableName);
        AseParsing.Fill(SetClause, setClause);
        AseParsing.Fill(WhereClause, whereClause);
    }

    /// <summary>
    /// Gets or sets the most rows the statement changes, as in <c>UPDATE TOP 10 t ...</c>; null for no limit.
    /// </summary>
    public string? TopRows { get; set; }

    /// <summary>
    /// Gets the UPDATE statement.
    /// </summary>
    /// <returns>The UPDATE SQL statement.</returns>
    protected override string GetSqlBreakdown()
    {
        var sb = new StringBuilder();
        AseParsing.Append(sb, string.IsNullOrEmpty(TopRows) ? "UPDATE" : $"UPDATE TOP {TopRows}", TableName);
        AseParsing.Append(sb, "SET", SetClause);
        AseParsing.Append(sb, "FROM", FromClause);
        AseParsing.Append(sb, "WHERE", WhereClause);
        return sb.ToString();
    }

    /// <summary>
    /// Creates a deep clone of this statement.
    /// </summary>
    /// <returns>A cloned instance.</returns>
    public override object Clone()
    {
        var clone = (UpdateBreakdown)base.Clone();
        clone.TableName = AseParsing.Copy(TableName);
        clone.SetClause = AseParsing.Copy(SetClause);
        clone.FromClause = AseParsing.Copy(FromClause);
        clone.WhereClause = AseParsing.Copy(WhereClause);
        return clone;
    }

    /// <summary>
    /// Parses a SAP ASE UPDATE statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <returns>The statement's breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new UpdateBreakdown Parse(string sql) => AseParsing.Parse<UpdateBreakdown>(sql, TryParse);

    /// <summary>
    /// Attempts to parse a SAP ASE UPDATE statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out UpdateBreakdown result) => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a SAP ASE UPDATE statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out UpdateBreakdown result, out string errorMessage)
        => AseParsing.TryParse<UpdateBreakdown>(
            sql, "UPDATE [TOP n] table SET assignments [FROM tables] [WHERE condition]", Read, out result, out errorMessage);

    private static UpdateBreakdown? Read(string statement)
    {
        if (ClauseText.Of(AseText.Lexer, statement, "UPDATE", "SET", "FROM", "WHERE") is not { } clauses) return null;

        var update = new UpdateBreakdown();
        clauses.Fill(update.TableName, "UPDATE");
        clauses.Fill(update.SetClause, "SET");
        clauses.Fill(update.FromClause, "FROM");
        clauses.Fill(update.WhereClause, "WHERE");
        var top = Top.Match(update.TableName.Clause ?? string.Empty);
        if (top.Success)
        {
            update.TopRows = top.Groups["count"].Value;
            update.TableName.Clause = update.TableName.Clause![top.Length..];
        }

        return AseParsing.IsUsed(update.TableName) && AseParsing.IsUsed(update.SetClause) ? update : null;
    }
}
