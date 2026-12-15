using SqlTools.Statements.Oracle;
using SqlServerUpdateBreakdown = SqlTools.Breakdowns.SqlServer.UpdateBreakdown;

namespace SqlTools.Breakdowns.Oracle;

/// <summary>
/// Represents an Oracle UPDATE statement breakdown with SET and WHERE clauses (#170).
/// It is SQL Server's breakdown, read with Oracle's rules: the table may have an alias
/// (<c>UPDATE employees e SET e.salary = :salary</c>), and Oracle has no UPDATE ... FROM, so its FROM clause stays empty.
/// </summary>
public class UpdateBreakdown : SqlServerUpdateBreakdown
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
    /// <param name="tableName">The table name, and its alias if it has one.</param>
    /// <param name="setClause">The SET clause.</param>
    /// <param name="whereClause">The WHERE clause.</param>
    public UpdateBreakdown(string tableName, string setClause, string whereClause)
        : base(tableName, setClause, whereClause)
    {
    }

    #region Parse Methods

    /// <summary>
    /// Parses an Oracle UPDATE statement into an UpdateBreakdown object.
    /// </summary>
    /// <param name="sql">The UPDATE statement to parse.</param>
    /// <returns>An UpdateBreakdown object representing the parsed statement.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new UpdateBreakdown Parse(string sql)
        => OracleParsing.Parse<UpdateBreakdown>(sql, "UPDATE statement", TryParse);

    /// <summary>
    /// Attempts to parse an Oracle UPDATE statement into an UpdateBreakdown object.
    /// </summary>
    /// <param name="sql">The UPDATE statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed UpdateBreakdown if successful, or null if parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out UpdateBreakdown result)
        => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse an Oracle UPDATE statement into an UpdateBreakdown object. A closing semicolon is left out.
    /// </summary>
    /// <param name="sql">The UPDATE statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed UpdateBreakdown if successful, or null if parsing failed.</param>
    /// <param name="errorMessage">When this method returns false, contains a message describing why parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out UpdateBreakdown result, out string errorMessage)
        => OracleParsing.TryParse<UpdateBreakdown>(sql, @"^\s*UPDATE\b", "UPDATE", ReadUpdate, out result, out errorMessage);

    private static bool ReadUpdate(string sql, out UpdateBreakdown? result, out string errorMessage)
    {
        result = null;
        if (!DmlText.TrySplitUpdate(sql, out var tableName, out var setClause, out var whereClause, out errorMessage))
        {
            return false;
        }

        result = new UpdateBreakdown(tableName, setClause, whereClause);
        return true;
    }

    #endregion
}
