using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Exceptions;
using SqlServerStatementReader = SqlTools.Statements.SqlServer.StatementReader;

namespace SqlTools.Statements.Sqlite;

/// <summary>
/// SQLite-specific tokenizer class that reads a string representation of a SQLite statement and parses out each
/// part as a token (#180): names in double quotes, brackets or backticks, strings, parameters as written, and
/// SQLite's operators.
/// </summary>
public class StatementReader : SqlServerStatementReader
{
    // The two-character operators that start with each character.
    private static readonly Dictionary<char, string[]> Operators = new()
    {
        ['|'] = ["||"],
        ['='] = ["=="],
        ['!'] = ["!="],
        ['<'] = ["<=", "<>", "<<"],
        ['>'] = [">=", ">>"],
        ['&'] = [],
        ['%'] = [],
        ['.'] = [],
    };

    public StatementReader(string sqlStatement) : base(sqlStatement)
    {
    }

    /// <summary>
    /// Moves to the next token. A name in brackets is read here, since the base reader's holds letters and digits only.
    /// </summary>
    protected override void NextToken()
    {
        if (TrySkip(c => c == ',' || char.IsWhiteSpace(c)) && CurrentCharacter == '[')
        {
            ReadQuoted(']', TokenType.ColumnIdentifier);
            return;
        }

        base.NextToken();
    }

    /// <summary>
    /// Handles SQLite's quotes, parameters and the operators the base reader doesn't read.
    /// </summary>
    /// <returns>True if the character was handled; false otherwise.</returns>
    protected override bool TryHandleAdditionalCharacter()
    {
        var first = CurrentCharacter;
        if (first is '\'' or '"' or '`')
        {
            ReadQuoted(first, first == '\'' ? TokenType.String : TokenType.ColumnIdentifier);
            return true;
        }

        if (first is '?' or ':' or '@' or '$')
        {
            ReadParameter(first);
            return true;
        }

        if (!Operators.TryGetValue(first, out var longer)) return false;

        MovePosition();
        var match = Array.Find(longer, candidate => candidate[1] == CurrentCharacter);
        if (match is not null) MovePosition();
        _currentToken = new Token(TokenType.Operator, match ?? first.ToString());
        return true;
    }

    // Text up to its closing quote; a doubled closing quote is one, as text.
    private void ReadQuoted(char close, TokenType type)
    {
        var text = new StringBuilder();
        MovePosition();
        while (CurrentCharacter != close || _sqlStatement[Position + 1] == close)
        {
            if (CurrentCharacter == char.MinValue)
            {
                throw new InvalidSyntaxException($"Invalid syntax at position {Position}. Expected closing {close}.");
            }

            if (CurrentCharacter == close) MovePosition();
            text.Append(CurrentCharacter);
            MovePosition();
        }

        MovePosition();
        _currentToken = new Token(type, text.ToString());
    }

    // ? on its own, ?1, or a name after :, @ or $.
    private void ReadParameter(char prefix)
    {
        MovePosition();
        var name = GrabStringValue();
        if (prefix != '?' && name.Length == 0)
        {
            throw new InvalidSyntaxException($"Invalid syntax at position {Position}. Expected a name after {prefix}.");
        }

        _currentToken = new Token(TokenType.Parameter, $"{prefix}{name}");
    }
}
