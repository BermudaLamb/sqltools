using SqlTools.Statements.Oracle;
using SqlServerInsertBreakdown = SqlTools.Breakdowns.SqlServer.InsertBreakdown;

namespace SqlTools.Breakdowns.Oracle;

/// <summary>
/// Represents an Oracle INSERT statement breakdown with column and value clauses (#170).
/// It is SQL Server's breakdown, which writes standard <c>INSERT INTO table (columns) VALUES (values)</c>,
/// read with Oracle's rules: quoted names, <c>:name</c> bind parameters, and brackets or commas in values.
/// </summary>
public class InsertBreakdown : SqlServerInsertBreakdown
{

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
    /// <param name="insertIntoClause">The column list for the INSERT.</param>
    /// <param name="valuesClause">The values clause.</param>
    public InsertBreakdown(string tableName, string insertIntoClause, string valuesClause)
        : base(tableName, insertIntoClause, valuesClause)
    {
    }

    #region Parse Methods

    /// <summary>
    /// Parses an Oracle INSERT statement into an InsertBreakdown object.
    /// </summary>
    /// <param name="sql">The INSERT statement to parse.</param>
    /// <returns>An InsertBreakdown object representing the parsed statement.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new InsertBreakdown Parse(string sql)
        => OracleParsing.Parse<InsertBreakdown>(sql, "INSERT statement", TryParse);

    /// <summary>
    /// Attempts to parse an Oracle INSERT statement into an InsertBreakdown object.
    /// </summary>
    /// <param name="sql">The INSERT statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed InsertBreakdown if successful, or null if parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out InsertBreakdown result)
        => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse an Oracle INSERT statement into an InsertBreakdown object. A closing semicolon is left out.
    /// </summary>
    /// <param name="sql">The INSERT statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed InsertBreakdown if successful, or null if parsing failed.</param>
    /// <param name="errorMessage">When this method returns false, contains a message describing why parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out InsertBreakdown result, out string errorMessage)
        => OracleParsing.TryParse<InsertBreakdown>(sql, @"^\s*INSERT\s+INTO\b", "INSERT INTO", ReadInsert, out result, out errorMessage);

    private static bool ReadInsert(string sql, out InsertBreakdown? result, out string errorMessage)
    {
        result = null;
        if (!DmlText.TrySplitInsert(sql, out var tableName, out var columnsClause, out var valuesClause, out errorMessage))
        {
            return false;
        }

        result = new InsertBreakdown(tableName, columnsClause, valuesClause);
        return true;
    }

    #endregion
}
