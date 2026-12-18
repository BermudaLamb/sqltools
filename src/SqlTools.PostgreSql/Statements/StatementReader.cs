using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Exceptions;
using SqlTools.SqlBreakdown.Utilities;
using SqlServerStatementReader = SqlTools.Statements.SqlServer.StatementReader;

namespace SqlTools.Statements.PostgreSql;

/// <summary>
/// PostgreSQL-specific tokenizer class that reads a string representation of a PostgreSQL SQL statement
/// and parses out each part as a token. Handles PostgreSQL's double-quoted identifiers, schema-qualified names,
/// single-quoted string literals, positional parameters, and PostgreSQL naming conventions.
/// </summary>
public class StatementReader : SqlServerStatementReader
{
    public StatementReader(string sqlStatement) : base(sqlStatement)
    {
    }

    /// <summary>
    /// Handles PostgreSQL-specific characters: double-quotes (") for delimited identifiers,
    /// single quotes (') for string literals, dollar sign ($) for positional parameters,
    /// colon (:) and at-sign (@) for named parameters, and the operators the base reader doesn't read.
    /// </summary>
    /// <returns>True if the character was handled; false otherwise.</returns>
    protected override bool TryHandleAdditionalCharacter()
    {
        switch (CurrentCharacter)
        {
            case '"':
                // PostgreSQL uses double quotes for delimited identifiers (case-sensitive)
                ReadQuoted('"', TokenType.ColumnIdentifier, () => GrabStringValue(), "double quote");
                return true;
            case '\'':
                // PostgreSQL uses single quotes for string literals
                ReadQuoted('\'', TokenType.String, GrabStringLiteral, "single quote");
                return true;
            case '$' when SqlTextSpans.EndOfPrefixedString(_sqlStatement, Position) is var end && end > Position:
                ReadDollarQuoted(end);
                return true;
            case '$':
                ReadPositionalParameter();
                return true;
            case ':' or '@':
                // :userId, or @userId (also SQL Server compatible)
                ReadNamedParameter(CurrentCharacter);
                return true;
            case '=':
                // =, => (PostgreSQL hstore + other operations)
                ReadOperator('=', "=>");
                return true;
            case '|':
                ReadOperator('|', "||");
                return true;
            case '<':
                ReadOperator('<', "<=", "<>", "<<");
                return true;
            case '>':
                ReadOperator('>', ">=", ">>");
                return true;
            case '.':
                ReadDot();
                return true;
            default:
                return false;
        }
    }

    // A quoted identifier or string: the text up to the closing quote, which has to be there.
    private void ReadQuoted(char quote, TokenType type, Func<string> grab, string quoteName)
    {
        MovePosition();
        _currentToken = new Token(type, grab());
        if (CurrentCharacter != quote)
        {
            throw new InvalidSyntaxException(
                $"Invalid syntax at position {Position}. Expected closing {quoteName}.");
        }

        MovePosition();
    }

    // $$it's$$ or $tag$it's$tag$ (#234): the text between its marks, as it is.
    private void ReadDollarQuoted(int end)
    {
        var markLength = _sqlStatement.IndexOf('$', Position + 1) + 1 - Position;
        _currentToken = new Token(TokenType.String, _sqlStatement[(Position + markLength)..(end - markLength)]);
        while (Position < end)
        {
            MovePosition();
        }
    }

    // PostgreSQL positional parameters: $1, $2, etc.
    private void ReadPositionalParameter()
    {
        MovePosition();
        if (!char.IsDigit(CurrentCharacter))
        {
            throw new InvalidSyntaxException(
                $"Invalid syntax at position {Position}. Expected digit after $.");
        }

        _currentToken = new Token(TokenType.Parameter, $"${GrabNumberValue()}");
    }

    // A named parameter after : or @, such as :userId.
    private void ReadNamedParameter(char prefix)
    {
        MovePosition();
        if (!char.IsLetter(CurrentCharacter) && CurrentCharacter != '_')
        {
            throw new InvalidSyntaxException(
                $"Invalid syntax at position {Position}. Expected identifier after {prefix}.");
        }

        _currentToken = new Token(TokenType.Parameter, $"{prefix}{GrabStringValue()}");
    }

    // An operator: one of the two-character ones that start with first, else first on its own.
    private void ReadOperator(char first, params string[] twoCharOperators)
    {
        MovePosition();
        foreach (var twoCharOperator in twoCharOperators)
        {
            if (TryMatchTwoCharOperator(twoCharOperator[1], twoCharOperator))
            {
                return;
            }
        }

        _currentToken = new Token(TokenType.Operator, first.ToString());
    }

    // The .. range operator (used in arrays and ranges), or a single . for column qualification (table.column).
    private void ReadDot()
    {
        if (Position + 1 < Length && _sqlStatement[Position + 1] == '.')
        {
            MovePosition();
            MovePosition();
            _currentToken = new Token(TokenType.Operator, "..");
            return;
        }

        MovePosition();
        _currentToken = new Token(TokenType.Operator, ".");
    }

    /// <summary>
    /// Handles PostgreSQL-specific identifier prefixes: underscores (_) can start identifiers.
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

    /// <summary>
    /// Grabs a string literal value between single quotes, handling PostgreSQL's escaped quotes ('').
    /// </summary>
    /// <returns>The string literal value without the surrounding quotes.</returns>
    private string GrabStringLiteral()
    {
        var stringValue = new StringBuilder();
        while (CurrentCharacter != '\'' && CurrentCharacter != char.MinValue)
        {
            stringValue.Append(CurrentCharacter);
            MovePosition();

            // Handle escaped single quotes ('')
            if (CurrentCharacter == '\'')
            {
                var nextPos = Position + 1;
                if (nextPos < Length && _sqlStatement[nextPos] == '\'')
                {
                    // Double single-quote is an escape
                    stringValue.Append('\'');
                    MovePosition(); // Skip first quote
                    MovePosition(); // Skip second quote
                }
            }
        }

        return stringValue.ToString();
    }

    /// <summary>
    /// If the position is currently sitting on <paramref name="nextChar"/>, advances past it,
    /// emits <paramref name="twoCharOperator"/> as the current Operator token, and returns
    /// <c>true</c>. Otherwise leaves position untouched and returns <c>false</c>. Used by the
    /// multi-character operator dispatch (e.g. <c>&lt;</c>/<c>&lt;=</c>/<c>&lt;&gt;</c>/<c>&lt;&lt;</c>).
    /// </summary>
    private bool TryMatchTwoCharOperator(char nextChar, string twoCharOperator)
    {
        if (CurrentCharacter != nextChar)
        {
            return false;
        }
        MovePosition();
        _currentToken = new Token(TokenType.Operator, twoCharOperator);
        return true;
    }
}



