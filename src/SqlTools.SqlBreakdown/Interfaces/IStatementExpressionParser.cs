using SqlTools.SqlBreakdown.Expressions;

namespace SqlTools.SqlBreakdown.Interfaces;

/// <summary>
/// Defines the contract for parsing SQL statements into Expression objects.
/// </summary>
public interface IStatementExpressionParser
{
    /// <summary>
    /// Parses a SQL statement into an Expression object.
    /// </summary>
    /// <param name="sqlStatement">The SQL statement to parse.</param>
    /// <returns>The parsed Expression object.</returns>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    Expression Parse(string sqlStatement);

    /// <summary>
    /// Attempts to parse a SQL statement into an Expression object.
    /// </summary>
    /// <param name="sqlStatement">The SQL statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed Expression if successful, or null if parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    bool TryParse(string sqlStatement, out Expression result);

    /// <summary>
    /// Attempts to parse a SQL statement into an Expression object.
    /// </summary>
    /// <param name="sqlStatement">The SQL statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed Expression if successful, or null if parsing failed.</param>
    /// <param name="errorMessage">When this method returns false, contains a message describing why parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    bool TryParse(string sqlStatement, out Expression result, out string errorMessage);
}

