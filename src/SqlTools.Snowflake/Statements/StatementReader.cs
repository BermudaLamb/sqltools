using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Exceptions;
using SqlServerStatementReader = SqlTools.Statements.SqlServer.StatementReader;

namespace SqlTools.Statements.Snowflake;

/// <summary>
/// Snowflake-specific tokenizer class that reads a string representation of a Snowflake SQL statement
/// and parses out each part as a token. Handles Snowflake's double-quoted identifiers and naming conventions.
/// </summary>
public class StatementReader : SqlServerStatementReader
{
    public StatementReader(string sqlStatement) : base(sqlStatement)
    {
    }

    /// <summary>
    /// Handles Snowflake-specific characters: double-quotes (") for delimited identifiers.
    /// </summary>
    /// <returns>True if the character was handled; false otherwise.</returns>
    protected override bool TryHandleAdditionalCharacter()
    {
        if (CurrentCharacter == '"')
        {
            // Snowflake uses double quotes for delimited identifiers
            MovePosition();
            var quotedIdentifier = GrabStringValue();
            _currentToken = new Token(TokenType.ColumnIdentifier, quotedIdentifier);
            if (CurrentCharacter != '"')
            {
                throw new InvalidSyntaxException(
                    $"Invalid syntax at position {Position}. Expected closing double quote.");
            }
            MovePosition();
            return true;
        }

        return false;
    }

    /// <summary>
    /// Handles Snowflake-specific identifier prefixes: underscores (_) can start identifiers.
    /// </summary>
    /// <returns>True if the character was handled; false otherwise.</returns>
    protected override bool TryHandleIdentifierPrefix()
    {
        if (CurrentCharacter == '_')
        {
            var underscoreIdentifier = GrabStringValue();
            _currentToken = new Token(TokenType.ColumnIdentifier, underscoreIdentifier);
            return true;
        }

        return false;
    }
}

