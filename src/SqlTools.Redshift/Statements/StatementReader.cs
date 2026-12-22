using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Exceptions;
using PostgreSqlStatementReader = SqlTools.Statements.PostgreSql.StatementReader;

namespace SqlTools.Statements.Redshift;

/// <summary>
/// Reads a Redshift expression token by token (#182). It's PostgreSQL's reader, with what Redshift adds: a name with
/// PartiQL subscripts, as in <c>c.orders[0].id</c>, is one name; a <c>::type</c> cast is passed over, as an
/// expression has no place for it; and a backslash in a string escapes the character after it, as in <c>'it\'s'</c>.
/// </summary>
public class StatementReader : PostgreSqlStatementReader
{
    /// <summary>
    /// Initializes a new instance of the <see cref="StatementReader"/> class.
    /// </summary>
    /// <param name="sqlStatement">The expression to read.</param>
    public StatementReader(string sqlStatement) : base(sqlStatement)
    {
    }

    /// <summary>
    /// Reads the next token, passing over a <c>::type</c> cast first.
    /// </summary>
    protected override void NextToken()
    {
        base.NextToken();
        while (_currentToken.Type == TokenType.Operator && _currentToken.Value == "::")
        {
            SkipTypeName();
            base.NextToken();
        }
    }

    /// <summary>
    /// Reads <c>::</c> as one operator, which <see cref="NextToken"/> passes over with the type after it.
    /// </summary>
    /// <returns>True if the character was handled; false otherwise.</returns>
    protected override bool TryHandleAdditionalCharacter()
    {
        if (CurrentCharacter == '\'')
        {
            ReadString();
            return true;
        }

        if (CurrentCharacter != ':' || Position + 1 >= Length || _sqlStatement[Position + 1] != ':')
        {
            return base.TryHandleAdditionalCharacter();
        }

        MovePosition();
        MovePosition();
        _currentToken = new Token(TokenType.Operator, "::");
        return true;
    }

    /// <summary>
    /// Reads a name that starts with a letter or an underscore, with the PartiQL subscripts after it, as in
    /// <c>orders[0]</c>. A name with a bracket after it is a function's.
    /// </summary>
    /// <returns>True if the character was handled; false otherwise.</returns>
    protected override bool TryHandleIdentifierPrefix()
    {
        if (!char.IsLetter(CurrentCharacter) && CurrentCharacter != '_') return false;

        var name = GrabStringValue();
        if (CurrentCharacter == '(')
        {
            MovePosition();
            _inFunctionBlock = true;
            _currentToken = new Token(TokenType.FunctionStart, name);
            return true;
        }

        var start = Position;
        while (CurrentCharacter == '[')
        {
            SkipSubscript();
        }

        var subscripts = _sqlStatement[start..Position];
        var type = name.StartsWith('_') || subscripts.Length > 0 ? TokenType.ColumnIdentifier : TokenType.String;
        _currentToken = new Token(type, name + subscripts);
        return true;
    }

    // A string in single quotes, whose '' and backslash escapes stand for the characters they escape.
    private void ReadString()
    {
        var end = RedshiftText.TokenEnd(_sqlStatement, Position);
        var value = RedshiftText.StringValue(_sqlStatement[Position..end])
            ?? throw new InvalidSyntaxException($"Invalid syntax at position {end}. Expected closing single quote.");
        while (Position < end)
        {
            MovePosition();
        }

        _currentToken = new Token(TokenType.String, value);
    }

    // [0] or [i].
    private void SkipSubscript()
    {
        while (CurrentCharacter != ']')
        {
            if (CurrentCharacter == char.MinValue)
            {
                throw new InvalidSyntaxException($"Invalid syntax at position {Position}. Expected closing ].");
            }

            MovePosition();
        }

        MovePosition();
    }

    // The type's name, and its size in brackets, as in varchar(20).
    private void SkipTypeName()
    {
        while (char.IsWhiteSpace(CurrentCharacter)) MovePosition();
        GrabStringValue();
        if (CurrentCharacter != '(') return;

        while (CurrentCharacter != ')' && CurrentCharacter != char.MinValue) MovePosition();
        MovePosition();
    }
}
