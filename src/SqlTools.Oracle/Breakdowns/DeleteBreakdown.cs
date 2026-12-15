using System.Text;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.Oracle;
using SqlServerDeleteBreakdown = SqlTools.Breakdowns.SqlServer.DeleteBreakdown;

namespace SqlTools.Breakdowns.Oracle;

/// <summary>
/// Represents an Oracle DELETE statement breakdown with FROM and WHERE clauses (#170).
/// It is SQL Server's breakdown, read with Oracle's rules: FROM is optional (<c>DELETE employees WHERE ...</c>)
/// and the table may have an alias. It is written <c>DELETE FROM table WHERE condition</c>.
/// </summary>
public class DeleteBreakdown : SqlServerDeleteBreakdown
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
    /// <param name="fromClause">The table, and its alias if it has one.</param>
    /// <param name="whereClause">The WHERE clause.</param>
    public DeleteBreakdown(string fromClause, string whereClause)
        : base(fromClause, whereClause)
    {
    }

    /// <summary>
    /// Gets the SQL breakdown as a string for Oracle, which has no DELETE clause before FROM.
    /// </summary>
    /// <returns>The DELETE SQL statement.</returns>
    protected override string GetSqlBreakdown()
    {
        var sb = new StringBuilder();

        sb.AppendLine("DELETE FROM ");
        sb.AppendLine(SqlUtils.IndentBlock(FromClause.Clause, "     "));

        if (IsUsingWhereClause)
        {
            sb.AppendLine("WHERE ");
            sb.AppendLine(SqlUtils.IndentBlock(WhereClause.Clause, "     "));
        }

        return sb.ToString();
    }

    #region Parse Methods

    /// <summary>
    /// Parses an Oracle DELETE statement into a DeleteBreakdown object.
    /// </summary>
    /// <param name="sql">The DELETE statement to parse.</param>
    /// <returns>A DeleteBreakdown object representing the parsed statement.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new DeleteBreakdown Parse(string sql)
        => OracleParsing.Parse<DeleteBreakdown>(sql, "DELETE statement", TryParse);

    /// <summary>
    /// Attempts to parse an Oracle DELETE statement into a DeleteBreakdown object.
    /// </summary>
    /// <param name="sql">The DELETE statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed DeleteBreakdown if successful, or null if parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out DeleteBreakdown result)
        => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse an Oracle DELETE statement into a DeleteBreakdown object. A closing semicolon is left out.
    /// </summary>
    /// <param name="sql">The DELETE statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed DeleteBreakdown if successful, or null if parsing failed.</param>
    /// <param name="errorMessage">When this method returns false, contains a message describing why parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out DeleteBreakdown result, out string errorMessage)
        => OracleParsing.TryParse<DeleteBreakdown>(sql, @"^\s*DELETE\b", "DELETE", ReadDelete, out result, out errorMessage);

    private static bool ReadDelete(string sql, out DeleteBreakdown? result, out string errorMessage)
    {
        result = null;
        if (!DmlText.TrySplitDelete(sql, out var tableName, out var whereClause, out errorMessage))
        {
            return false;
        }

        result = new DeleteBreakdown(tableName, whereClause);
        return true;
    }

    #endregion
}
