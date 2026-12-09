using SqlTools.SqlBreakdown.Enums.SQL;

namespace SqlTools.SqlBreakdown.Interfaces;

/// <summary>
/// Interface for SQL statement tokenizers that read and parse SQL statements into tokens.
/// </summary>
public interface IStatementReader
{
    /// <summary>
    /// Gets the current position in the SQL statement.
    /// </summary>
    int Position { get; }

    /// <summary>
    /// Gets the length of the SQL statement.
    /// </summary>
    int Length { get; }

    /// <summary>
    /// Gets the current character being processed.
    /// </summary>
    char CurrentCharacter { get; }

    /// <summary>
    /// Gets the type of the current token.
    /// </summary>
    TokenType TokenType { get; }

    /// <summary>
    /// Gets the value of the current token.
    /// </summary>
    string TokenValue { get; }

    /// <summary>
    /// Reads the next token from the SQL statement.
    /// </summary>
    /// <returns>True if a token was read; false if the end of the statement was reached.</returns>
    bool Read();
}

