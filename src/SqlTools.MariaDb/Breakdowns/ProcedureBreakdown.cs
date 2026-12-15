using SqlTools.Breakdowns.MySql;

namespace SqlTools.Breakdowns.MariaDb;

/// <summary>
/// Represents a MariaDB procedure call (#179): <c>CALL name[(arguments)]</c>, the same as MySQL's.
/// </summary>
public class ProcedureBreakdown : MySql.ProcedureBreakdown
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ProcedureBreakdown"/> class.
    /// </summary>
    public ProcedureBreakdown() : base()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ProcedureBreakdown"/> class.
    /// </summary>
    /// <param name="procedureName">The procedure name, such as <c>sales.close_month</c>.</param>
    public ProcedureBreakdown(string procedureName) : base(procedureName)
    {
    }

    /// <summary>
    /// Parses a MariaDB CALL statement into a ProcedureBreakdown object.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <returns>A ProcedureBreakdown object representing the parsed statement.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new ProcedureBreakdown Parse(string sql) => MySqlParsing.Parse<ProcedureBreakdown>(sql, "procedure call", TryParse);

    /// <summary>
    /// Attempts to parse a MariaDB CALL statement into a ProcedureBreakdown object.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed ProcedureBreakdown if successful, or null if parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out ProcedureBreakdown result) => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a MariaDB CALL statement into a ProcedureBreakdown object. A closing semicolon is left out.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed ProcedureBreakdown if successful, or null if parsing failed.</param>
    /// <param name="errorMessage">When this method returns false, contains a message describing why parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out ProcedureBreakdown result, out string errorMessage)
        => MariaDbParsing.TryRead<ProcedureBreakdown>(sql, "CALL", Read, out result, out errorMessage);

    private static bool Read(string sql, out ProcedureBreakdown? result, out string errorMessage)
        => TryReadCall<ProcedureBreakdown>(sql, MariaDbParsing.Parser, out result, out errorMessage);
}
