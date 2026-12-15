using SqlTools.Breakdowns.MySql;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.Statements.MariaDb;
using SqlTools.Statements.MySql;

namespace SqlTools.Breakdowns.MariaDb;

/// <summary>
/// Represents a MariaDB UPDATE breakdown (#179): <c>UPDATE [LOW_PRIORITY] [IGNORE] tables [FOR PORTION OF period FROM a TO b]
/// SET assignments [WHERE condition] [ORDER BY ...] [LIMIT n] [RETURNING expressions]</c>. RETURNING on an UPDATE
/// needs MariaDB 13.0 or later, and one table.
/// </summary>
public class UpdateBreakdown : MySql.UpdateBreakdown
{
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
    public UpdateBreakdown(string tableName, string setClause, string whereClause) : base()
    {
        MariaDbParsing.Fill(TableName, tableName);
        MariaDbParsing.Fill(SetClause, setClause);
        MariaDbParsing.Fill(WhereClause, whereClause);
    }

    /// <summary>
    /// Gets or sets the part of an application-time period to update, such as <c>valid FROM '2024-01-01' TO '2025-01-01'</c>,
    /// with the table's alias when one follows it; empty for none.
    /// </summary>
    public SqlClause ForPortionOfClause { get; set; } = new();

    /// <summary>
    /// Gets or sets the expressions of RETURNING, kept as text; empty for none. MariaDB 13.0 and later have it.
    /// </summary>
    public SqlClause ReturningClause { get; set; } = new();

    /// <summary>
    /// Gets the UPDATE for MariaDB, with FOR PORTION OF after the table and RETURNING last.
    /// </summary>
    /// <returns>The UPDATE statement.</returns>
    protected override string GetSqlBreakdown()
    {
        if (!MariaDbParsing.IsUsed(ForPortionOfClause))
        {
            return MariaDbParsing.WithReturning(base.GetSqlBreakdown(), ReturningClause);
        }

        // The portion is written as part of the table.
        var whole = (UpdateBreakdown)MemberwiseClone();
        whole.TableName = MariaDbParsing.WithPortion(TableName, ForPortionOfClause);
        whole.ForPortionOfClause = new SqlClause();
        return whole.GetSqlBreakdown();
    }

    /// <summary>
    /// Parses a MariaDB UPDATE statement into an UpdateBreakdown object.
    /// </summary>
    /// <param name="sql">The UPDATE statement to parse.</param>
    /// <returns>An UpdateBreakdown object representing the parsed statement.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new UpdateBreakdown Parse(string sql) => MySqlParsing.Parse<UpdateBreakdown>(sql, "UPDATE statement", TryParse);

    /// <summary>
    /// Attempts to parse a MariaDB UPDATE statement into an UpdateBreakdown object.
    /// </summary>
    /// <param name="sql">The UPDATE statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed UpdateBreakdown if successful, or null if parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out UpdateBreakdown result) => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a MariaDB UPDATE statement into an UpdateBreakdown object. A closing semicolon is left out.
    /// </summary>
    /// <param name="sql">The UPDATE statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed UpdateBreakdown if successful, or null if parsing failed.</param>
    /// <param name="errorMessage">When this method returns false, contains a message describing why parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out UpdateBreakdown result, out string errorMessage)
        => MariaDbParsing.TryRead<UpdateBreakdown>(sql, "UPDATE", Read, out result, out errorMessage);

    private static bool Read(string sql, out UpdateBreakdown? result, out string errorMessage)
    {
        result = null;
        errorMessage = "Could not parse UPDATE statement. Expected format: UPDATE [IGNORE] table [FOR PORTION OF period FROM a TO b] SET column = value [WHERE condition] [ORDER BY ...] [LIMIT n] [RETURNING ...]";
        if (!MariaDbText.TrySplitReturning(sql, out var statement, out var returning)
            || !DmlText.TrySplitUpdate(statement, out var parts, out _)
            || parts is null)
        {
            return false;
        }

        var (table, portion) = MariaDbText.SplitPortion(parts.Tables);
        result = new UpdateBreakdown(table, parts.Assignments, parts.Tail.Where) { Modifiers = parts.Modifiers };
        MariaDbParsing.Fill(result.ForPortionOfClause, portion);
        MariaDbParsing.Fill(result.OrderByClause, parts.Tail.OrderBy);
        MariaDbParsing.Fill(result.LimitClause, parts.Tail.Limit);
        MariaDbParsing.Fill(result.ReturningClause, returning);
        return true;
    }
}
