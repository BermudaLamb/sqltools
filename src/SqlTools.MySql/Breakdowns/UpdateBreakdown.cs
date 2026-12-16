using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.MySql;
using SqlServerUpdateBreakdown = SqlTools.Breakdowns.SqlServer.UpdateBreakdown;

namespace SqlTools.Breakdowns.MySql;

/// <summary>
/// Represents a MySQL UPDATE breakdown (#178): <c>UPDATE [LOW_PRIORITY] [IGNORE] tables SET assignments
/// [WHERE condition] [ORDER BY ...] [LIMIT n]</c>. The tables may be a join, as in a multiple-table UPDATE, and
/// are kept whole in <see cref="SqlTools.Breakdowns.SqlServer.UpdateBreakdown.TableName"/>; MySQL has no
/// UPDATE ... FROM, so its FROM clause stays empty. A single-table UPDATE's ORDER BY and LIMIT are kept as text.
/// </summary>
public class UpdateBreakdown : SqlServerUpdateBreakdown
{
    /// <inheritdoc/>
    protected override SqlTextRules TextRules => SqlTextRules.BackslashEscapes | SqlTextRules.HashComments;

    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateBreakdown"/> class.
    /// </summary>
    public UpdateBreakdown() : base()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateBreakdown"/> class.
    /// </summary>
    /// <param name="tableName">The table, or the tables of a multiple-table UPDATE.</param>
    /// <param name="setClause">The SET clause.</param>
    /// <param name="whereClause">The WHERE clause.</param>
    public UpdateBreakdown(string tableName, string setClause, string whereClause)
        : base()
    {
        MySqlParsing.Fill(TableName, tableName);
        MySqlParsing.Fill(SetClause, setClause);
        MySqlParsing.Fill(WhereClause, whereClause);
    }

    /// <summary>
    /// Gets or sets the modifiers written after UPDATE: <c>LOW_PRIORITY</c>, <c>IGNORE</c> or both; empty for none.
    /// </summary>
    public string Modifiers { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the ORDER BY of a single-table UPDATE, which says which rows a LIMIT takes.
    /// </summary>
    public SqlClause OrderByClause { get; set; } = new();

    /// <summary>
    /// Gets or sets the row count of a single-table UPDATE's LIMIT.
    /// </summary>
    public SqlClause LimitClause { get; set; } = new();

    /// <summary>
    /// Gets the UPDATE for MySQL: the modifiers after UPDATE, and ORDER BY and LIMIT after WHERE.
    /// </summary>
    /// <returns>The UPDATE statement.</returns>
    protected override string GetSqlBreakdown()
    {
        var sql = base.GetSqlBreakdown();
        if (!string.IsNullOrWhiteSpace(Modifiers))
        {
            // The base starts with the line "UPDATE ".
            sql = $"UPDATE {Modifiers} {sql["UPDATE ".Length..]}";
        }

        return MySqlParsing.WithOrderAndLimit(sql, OrderByClause, LimitClause);
    }

    #region Parse Methods

    /// <summary>
    /// Parses a MySQL UPDATE statement into an UpdateBreakdown object.
    /// </summary>
    /// <param name="sql">The UPDATE statement to parse.</param>
    /// <returns>An UpdateBreakdown object representing the parsed statement.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new UpdateBreakdown Parse(string sql)
        => MySqlParsing.Parse<UpdateBreakdown>(sql, "UPDATE statement", TryParse);

    /// <summary>
    /// Attempts to parse a MySQL UPDATE statement into an UpdateBreakdown object.
    /// </summary>
    /// <param name="sql">The UPDATE statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed UpdateBreakdown if successful, or null if parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out UpdateBreakdown result)
        => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a MySQL UPDATE statement into an UpdateBreakdown object. A closing semicolon is left out.
    /// </summary>
    /// <param name="sql">The UPDATE statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed UpdateBreakdown if successful, or null if parsing failed.</param>
    /// <param name="errorMessage">When this method returns false, contains a message describing why parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out UpdateBreakdown result, out string errorMessage)
        => MySqlParsing.TryParse<UpdateBreakdown>(sql, "UPDATE", Read, out result, out errorMessage);

    private static bool Read(string sql, out UpdateBreakdown? result, out string errorMessage)
    {
        result = null;
        if (!DmlText.TrySplitUpdate(sql, out var parts, out errorMessage) || parts is null)
        {
            return false;
        }

        result = new UpdateBreakdown(parts.Tables, parts.Assignments, parts.Tail.Where) { Modifiers = parts.Modifiers };
        MySqlParsing.Fill(result.OrderByClause, parts.Tail.OrderBy);
        MySqlParsing.Fill(result.LimitClause, parts.Tail.Limit);
        return true;
    }

    #endregion
}
