using System.Collections;
using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.SqlBreakdown.Interfaces;

/// <summary>
/// Interface for SQL statement parsers.
/// Abstracts dialect-specific parsing behavior so that QueryBreakdown can work with different SQL dialects.
/// </summary>
public interface IStatementParser
{
    /// <summary>
    /// Normalizes SQL while preserving comments.
    /// </summary>
    /// <param name="sql">The SQL statement to normalize.</param>
    /// <returns>The normalized SQL statement.</returns>
    string NormalizeSqlPreservingComments(string sql);

    /// <summary>
    /// Extracts SQL comments from a clause.
    /// </summary>
    /// <param name="clause">The SQL clause to extract comments from.</param>
    /// <param name="comments">When this method returns, contains the extracted comments.</param>
    /// <returns>The clause without comments.</returns>
    string ExtractSqlComments(string clause, out List<string> comments);

    /// <summary>
    /// Extracts setup clauses (e.g., CREATE TABLE, variable declarations) from SQL.
    /// </summary>
    /// <param name="sql">The SQL statement to process.</param>
    /// <param name="setupClauses">When this method returns, contains the extracted setup clauses.</param>
    /// <returns>The SQL without setup clauses.</returns>
    string ExtractSetupClauses(string sql, List<string> setupClauses);

    /// <summary>
    /// Extracts finish clauses (e.g., cleanup statements) from SQL.
    /// </summary>
    /// <param name="sql">The SQL statement to process.</param>
    /// <param name="finishClauses">When this method returns, contains the extracted finish clauses.</param>
    /// <returns>The SQL without finish clauses.</returns>
    string ExtractFinishClauses(string sql, ArrayList finishClauses);

    /// <summary>
    /// Attempts to parse a WITH clause from SQL.
    /// </summary>
    /// <param name="sql">The SQL statement to parse.</param>
    /// <param name="withClause">When this method returns, contains the WITH clause if found.</param>
    /// <param name="mainQuery">When this method returns, contains the remaining SQL after WITH clause.</param>
    /// <returns>true if a WITH clause was found and parsed; otherwise, false.</returns>
    bool TryParseWithClause(string sql, out string? withClause, out string mainQuery);

    /// <summary>
    /// Attempts to parse a SELECT statement.
    /// </summary>
    /// <param name="sql">The SQL statement to parse.</param>
    /// <param name="clauses">When this method returns, contains the parsed clauses if successful.</param>
    /// <param name="errorMessage">When this method returns false, contains the error message.</param>
    /// <returns>true if the SELECT statement was successfully parsed; otherwise, false.</returns>
    bool TryParseSelectStatement(string sql, out SqlClauses? clauses, out string errorMessage);

    /// <summary>
    /// Extracts parameters from SQL.
    /// </summary>
    /// <param name="parameters">Dictionary to populate with extracted parameters.</param>
    /// <param name="sql">The SQL to extract parameters from.</param>
    void ExtractParameters(Dictionary<string, object> parameters, string sql);

    /// <summary>
    /// Removes SQL comments from a statement.
    /// </summary>
    /// <param name="sql">The SQL statement to process.</param>
    /// <returns>The SQL without comments.</returns>
    string RemoveSqlComments(string sql);
}

