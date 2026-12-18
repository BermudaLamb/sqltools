using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Exceptions;
using SqlTools.SqlBreakdown.Utilities;
using SqlServerStatementReader = SqlTools.Statements.SqlServer.StatementReader;

namespace SqlTools.Statements.Oracle;

/// <summary>
/// Oracle-specific tokenizer class that reads a string representation of an Oracle SQL statement
/// and parses out each part as a token (#170). Handles Oracle's double-quoted identifiers, single-quoted
/// string literals with doubled quotes (<c>'it''s'</c>), <c>:name</c> and <c>:1</c> bind parameters,
/// and the <c>||</c> concatenation and comparison operators.
/// </summary>
public class StatementReader : SqlServerStatementReader
{
    public StatementReader(string sqlStatement) : base(sqlStatement)
    {
    }

    /// <summary>
    /// Handles Oracle-specific characters: double-quotes (") for delimited identifiers,
    /// single quotes (') for string literals, colon (:) for bind parameters, and the operators the base reader doesn't read.
    /// </summary>
    /// <returns>True if the character was handled; false otherwise.</returns>
    protected override bool TryHandleAdditionalCharacter()
    {
        switch (CurrentCharacter)
        {
            case '"':
                // Oracle uses double quotes for delimited, case-sensitive identifiers
                ReadQuoted('"', TokenType.ColumnIdentifier, GrabQuotedName, "double quote");
                return true;
            case '\'':
                ReadQuoted('\'', TokenType.String, GrabStringLiteral, "single quote");
                return true;
            case 'q' or 'Q' or 'n' or 'N' when SqlTextSpans.EndOfPrefixedString(_sqlStatement, Position) is var end && end > Position:
                ReadQuoteDelimited(end);
                return true;
            case ':':
                ReadBindParameter();
                return true;
            case '|':
                ReadOperator('|', "||");
                return true;
            case '=':
                ReadOperator('=');
                return true;
            case '!':
                ReadOperator('!', "!=");
                return true;
            case '<':
                ReadOperator('<', "<=", "<>");
                return true;
            case '>':
                ReadOperator('>', ">=");
                return true;
            case '.':
                ReadOperator('.');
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

    // q'[it's]' or nq'[it's]' (#234): the text between its marks, as it is.
    private void ReadQuoteDelimited(int end)
    {
        var textStart = _sqlStatement.IndexOf('\'', Position) + 2;
        _currentToken = new Token(TokenType.String, _sqlStatement[textStart..(end - 2)]);
        while (Position < end)
        {
            MovePosition();
        }
    }

    // A bind parameter: :name or :1.
    private void ReadBindParameter()
    {
        MovePosition();
        if (!char.IsLetterOrDigit(CurrentCharacter) && CurrentCharacter != '_')
        {
            throw new InvalidSyntaxException(
                $"Invalid syntax at position {Position}. Expected a name or number after :.");
        }

        _currentToken = new Token(TokenType.Parameter, $":{GrabStringValue()}");
    }

    // An operator: one of the two-character ones that start with first, else first on its own.
    private void ReadOperator(char first, params string[] twoCharOperators)
    {
        MovePosition();
        foreach (var twoCharOperator in twoCharOperators)
        {
            if (CurrentCharacter == twoCharOperator[1])
            {
                MovePosition();
                _currentToken = new Token(TokenType.Operator, twoCharOperator);
                return;
            }
        }

        _currentToken = new Token(TokenType.Operator, first.ToString());
    }

    /// <summary>
    /// Grabs a string literal's text between single quotes, a doubled quote ('') being one quote.
    /// </summary>
    /// <returns>The string literal value without the surrounding quotes.</returns>
    private string GrabStringLiteral()
    {
        var value = new StringBuilder();
        while (CurrentCharacter != char.MinValue)
        {
            if (CurrentCharacter == '\'')
            {
                if (!IsDoubledQuote()) break;
                value.Append('\'');
                MovePosition();
            }
            else
            {
                value.Append(CurrentCharacter);
            }

            MovePosition();
        }

        return value.ToString();
    }

    // A quoted name's text, which may hold spaces and any other character but a double quote.
    private string GrabQuotedName()
    {
        var name = new StringBuilder();
        while (CurrentCharacter != '"' && CurrentCharacter != char.MinValue)
        {
            name.Append(CurrentCharacter);
            MovePosition();
        }

        return name.ToString();
    }

    private bool IsDoubledQuote() => Position + 1 < Length && _sqlStatement[Position + 1] == '\'';
}
