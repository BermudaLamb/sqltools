using SqlTools.Breakdowns.MySql;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.Statements.MariaDb;
using SqlTools.Statements.MySql;

namespace SqlTools.Breakdowns.MariaDb;

/// <summary>
/// Represents a MariaDB DELETE breakdown (#179): <c>DELETE [LOW_PRIORITY] [QUICK] [IGNORE] [targets] FROM tables
/// [FOR PORTION OF period FROM a TO b] [WHERE condition] [ORDER BY ...] [LIMIT n] [RETURNING expressions]</c>.
/// <c>DELETE HISTORY FROM table BEFORE SYSTEM_TIME ...</c>, for a system-versioned table, is read too: HISTORY is in the
/// DELETE clause, and BEFORE SYSTEM_TIME stays with the table.
/// </summary>
public class DeleteBreakdown : MySql.DeleteBreakdown
{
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
    public DeleteBreakdown(string fromClause, string whereClause) : base()
    {
        MariaDbParsing.Fill(FromClause, fromClause);
        MariaDbParsing.Fill(WhereClause, whereClause);
    }

    /// <summary>
    /// Gets or sets the expressions of RETURNING, kept as text; empty for none. Only a single-table DELETE has it.
    /// </summary>
    public SqlClause ReturningClause { get; set; } = new();

    /// <summary>
    /// Gets or sets the part of an application-time period to delete, such as <c>valid FROM '2024-01-01' TO '2025-01-01'</c>;
    /// empty for none.
    /// </summary>
    public SqlClause ForPortionOfClause { get; set; } = new();

    /// <summary>
    /// Gets the DELETE for MariaDB, with FOR PORTION OF after the table and RETURNING last.
    /// </summary>
    /// <returns>The DELETE statement.</returns>
    protected override string GetSqlBreakdown()
    {
        if (MariaDbParsing.IsUsed(ForPortionOfClause))
        {
            // The portion is written as part of the table.
            var whole = (DeleteBreakdown)MemberwiseClone();
            whole.FromClause = MariaDbParsing.WithPortion(FromClause, ForPortionOfClause);
            whole.ForPortionOfClause = new SqlClause();
            return whole.GetSqlBreakdown();
        }

        return MariaDbParsing.WithReturning(base.GetSqlBreakdown(), ReturningClause);
    }

    /// <summary>
    /// Parses a MariaDB DELETE statement into a DeleteBreakdown object.
    /// </summary>
    /// <param name="sql">The DELETE statement to parse.</param>
    /// <returns>A DeleteBreakdown object representing the parsed statement.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new DeleteBreakdown Parse(string sql) => MySqlParsing.Parse<DeleteBreakdown>(sql, "DELETE statement", TryParse);

    /// <summary>
    /// Attempts to parse a MariaDB DELETE statement into a DeleteBreakdown object.
    /// </summary>
    /// <param name="sql">The DELETE statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed DeleteBreakdown if successful, or null if parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out DeleteBreakdown result) => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a MariaDB DELETE statement into a DeleteBreakdown object. A closing semicolon is left out.
    /// </summary>
    /// <param name="sql">The DELETE statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed DeleteBreakdown if successful, or null if parsing failed.</param>
    /// <param name="errorMessage">When this method returns false, contains a message describing why parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out DeleteBreakdown result, out string errorMessage)
        => MariaDbParsing.TryRead<DeleteBreakdown>(sql, "DELETE", Read, out result, out errorMessage);

    private static bool Read(string sql, out DeleteBreakdown? result, out string errorMessage)
    {
        result = null;
        errorMessage = "Could not parse DELETE statement. Expected format: DELETE [targets] FROM table [FOR PORTION OF period FROM a TO b] [WHERE condition] [ORDER BY ...] [LIMIT n] [RETURNING ...]";
        if (!MariaDbText.TrySplitReturning(sql, out var statement, out var returning)
            || !DmlText.TrySplitDelete(statement, out var parts, out _)
            || parts is null)
        {
            return false;
        }

        var (table, portion) = MariaDbText.SplitPortion(parts.Tables);
        result = new DeleteBreakdown(table, parts.Tail.Where);
        MariaDbParsing.Fill(result.DeleteClause, parts.Targets);
        MariaDbParsing.Fill(result.ForPortionOfClause, portion);
        MariaDbParsing.Fill(result.OrderByClause, parts.Tail.OrderBy);
        MariaDbParsing.Fill(result.LimitClause, parts.Tail.Limit);
        MariaDbParsing.Fill(result.ReturningClause, returning);
        return true;
    }
}
