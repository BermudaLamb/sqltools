using System.Text;
using SqlTools.Statements.Redshift;
using SqlServerUpdateBreakdown = SqlTools.Breakdowns.SqlServer.UpdateBreakdown;
using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.Breakdowns.Redshift;

/// <summary>
/// Represents a Redshift UPDATE breakdown (#182): <c>UPDATE table [[AS] alias] SET assignments [FROM tables]
/// [WHERE condition]</c>. Redshift has no RETURNING, so a statement with one isn't read.
/// </summary>
public class UpdateBreakdown : SqlServerUpdateBreakdown
{
    /// <inheritdoc/>
    protected override SqlTextRules TextRules => RedshiftText.Rules;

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
        RedshiftParsing.Fill(TableName, tableName);
        RedshiftParsing.Fill(SetClause, setClause);
        RedshiftParsing.Fill(WhereClause, whereClause);
    }

    /// <summary>
    /// Gets the UPDATE statement.
    /// </summary>
    /// <returns>The UPDATE SQL statement.</returns>
    protected override string GetSqlBreakdown()
    {
        var sb = new StringBuilder();
        RedshiftParsing.Append(sb, "UPDATE", TableName);
        RedshiftParsing.Append(sb, "SET", SetClause);
        RedshiftParsing.Append(sb, "FROM", FromClause);
        RedshiftParsing.Append(sb, "WHERE", WhereClause);
        return sb.ToString();
    }

    /// <summary>
    /// Creates a deep clone of this statement.
    /// </summary>
    /// <returns>A cloned instance.</returns>
    public override object Clone()
    {
        var clone = (UpdateBreakdown)base.Clone();
        clone.TableName = RedshiftParsing.Copy(TableName);
        clone.SetClause = RedshiftParsing.Copy(SetClause);
        clone.FromClause = RedshiftParsing.Copy(FromClause);
        clone.WhereClause = RedshiftParsing.Copy(WhereClause);
        return clone;
    }

    /// <summary>
    /// Parses a Redshift UPDATE statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <returns>The statement's breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new UpdateBreakdown Parse(string sql) => RedshiftParsing.Parse<UpdateBreakdown>(sql, TryParse);

    /// <summary>
    /// Attempts to parse a Redshift UPDATE statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out UpdateBreakdown result) => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a Redshift UPDATE statement. A closing semicolon is left out.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out UpdateBreakdown result, out string errorMessage)
        => RedshiftParsing.TryParse<UpdateBreakdown>(
            sql, "UPDATE table SET column = value [FROM tables] [WHERE condition]", Read, out result, out errorMessage);

    private static UpdateBreakdown? Read(string statement)
    {
        if (ClauseText.Of(statement, "UPDATE", "SET", "FROM", "WHERE") is not { } clauses) return null;

        var update = new UpdateBreakdown();
        clauses.Fill(update.TableName, "UPDATE");
        clauses.Fill(update.SetClause, "SET");
        clauses.Fill(update.FromClause, "FROM");
        clauses.Fill(update.WhereClause, "WHERE");
        return string.IsNullOrEmpty(update.TableName.Clause) || string.IsNullOrEmpty(update.SetClause.Clause) ? null : update;
    }
}
