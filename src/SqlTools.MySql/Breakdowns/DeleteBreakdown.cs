using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.MySql;
using SqlServerDeleteBreakdown = SqlTools.Breakdowns.SqlServer.DeleteBreakdown;

namespace SqlTools.Breakdowns.MySql;

/// <summary>
/// Represents a MySQL DELETE breakdown (#178): <c>DELETE [LOW_PRIORITY] [QUICK] [IGNORE] [targets] FROM tables
/// [WHERE condition] [ORDER BY ...] [LIMIT n]</c>. What comes between DELETE and FROM, the modifiers and the targets
/// of a multiple-table DELETE, is kept as text in <see cref="SqlTools.Breakdowns.SqlServer.DeleteBreakdown.DeleteClause"/>,
/// and a single-table DELETE's ORDER BY and LIMIT as text in their own clauses.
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
    /// <param name="fromClause">The table, or the tables of a multiple-table DELETE.</param>
    /// <param name="whereClause">The WHERE clause.</param>
    public DeleteBreakdown(string fromClause, string whereClause)
        : base()
    {
        MySqlParsing.Fill(FromClause, fromClause);
        MySqlParsing.Fill(WhereClause, whereClause);
    }

    /// <summary>
    /// Gets or sets the ORDER BY of a single-table DELETE, which says which rows a LIMIT takes.
    /// </summary>
    public SqlClause OrderByClause { get; set; } = new();

    /// <summary>
    /// Gets or sets the row count of a single-table DELETE's LIMIT.
    /// </summary>
    public SqlClause LimitClause { get; set; } = new();

    /// <summary>
    /// Gets the DELETE for MySQL: <c>DELETE [modifiers and targets] FROM tables [WHERE ...]</c>, then ORDER BY and LIMIT.
    /// </summary>
    /// <returns>The DELETE statement.</returns>
    protected override string GetSqlBreakdown()
        => MySqlParsing.WithOrderAndLimit(base.GetSqlBreakdown(), OrderByClause, LimitClause);

    #region Parse Methods

    /// <summary>
    /// Parses a MySQL DELETE statement into a DeleteBreakdown object.
    /// </summary>
    /// <param name="sql">The DELETE statement to parse.</param>
    /// <returns>A DeleteBreakdown object representing the parsed statement.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new DeleteBreakdown Parse(string sql)
        => MySqlParsing.Parse<DeleteBreakdown>(sql, "DELETE statement", TryParse);

    /// <summary>
    /// Attempts to parse a MySQL DELETE statement into a DeleteBreakdown object.
    /// </summary>
    /// <param name="sql">The DELETE statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed DeleteBreakdown if successful, or null if parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out DeleteBreakdown result)
        => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a MySQL DELETE statement into a DeleteBreakdown object. A closing semicolon is left out.
    /// </summary>
    /// <param name="sql">The DELETE statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed DeleteBreakdown if successful, or null if parsing failed.</param>
    /// <param name="errorMessage">When this method returns false, contains a message describing why parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out DeleteBreakdown result, out string errorMessage)
        => MySqlParsing.TryParse<DeleteBreakdown>(sql, "DELETE", Read, out result, out errorMessage);

    private static bool Read(string sql, out DeleteBreakdown? result, out string errorMessage)
    {
        result = null;
        if (!DmlText.TrySplitDelete(sql, out var parts, out errorMessage) || parts is null)
        {
            return false;
        }

        result = new DeleteBreakdown(parts.Tables, parts.Tail.Where);
        MySqlParsing.Fill(result.DeleteClause, parts.Targets);
        MySqlParsing.Fill(result.OrderByClause, parts.Tail.OrderBy);
        MySqlParsing.Fill(result.LimitClause, parts.Tail.Limit);
        return true;
    }

    #endregion
}
