using System.Globalization;
using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Exceptions;
using SqlTools.SqlBreakdown.Interfaces;

namespace SqlTools.Statements.SqlServer;

/// <summary>
/// Tokenizer class that reads a string representation of a sql statement and parses out each part as a token
/// </summary>
#pragma warning disable S2325 // Methods and properties that don't access instance data should be static - False positive: These members access instance fields
public class StatementReader : IStatementReader
{
    public int Position { get; private set; } = 0;
    public int Length => _sqlStatement.Length;
    public char CurrentCharacter => _sqlStatement[Position];
    public TokenType TokenType => _currentToken.Type;
    public string TokenValue => _currentToken.Value;

    protected Token _currentToken = Token.None();
    protected bool _inFunctionBlock = false;
    protected readonly string _sqlStatement;

    public StatementReader(string sqlStatement)
    {
        if (string.IsNullOrWhiteSpace(sqlStatement))
        {
            throw new ArgumentNullException(nameof(sqlStatement));
        }

        _sqlStatement = sqlStatement + char.MinValue;
    }

    public bool Read()
    {
        NextToken();
        return TokenType != TokenType.None;
    }

    protected virtual void NextToken()
    {
        if (CurrentCharacter == char.MinValue)
        {
            _currentToken = Token.None();
            return;
        }

        // skip spaces to next viable character
        if (!TrySkip(c => char.IsWhiteSpace(c) || c == ','))
        {
            _currentToken = Token.None();
            return;
        }

        switch (CurrentCharacter)
        {
            case char.MinValue:
                _currentToken = Token.None();
                return;
            case '+':
                _currentToken = new Token(TokenType.Plus, CurrentCharacter.ToString());
                MovePosition();
                return;
            case '-':
                _currentToken = new Token(TokenType.Minus, CurrentCharacter.ToString());
                MovePosition();
                return;
            case '*':
                _currentToken = new Token(TokenType.Multiply, CurrentCharacter.ToString());
                MovePosition();
                return;
            case '/':
                _currentToken = new Token(TokenType.Divide, CurrentCharacter.ToString());
                MovePosition();
                return;
            case '(':
                _currentToken = new Token(TokenType.LeftParenthesis, CurrentCharacter.ToString());
                MovePosition();
                return;
            case ')' when _inFunctionBlock:
                MovePosition();
                _inFunctionBlock = false;
                _currentToken = new Token(TokenType.FunctionEnd, ")");
                return;
            case ')':
                _currentToken = new Token(TokenType.RightParenthesis, CurrentCharacter.ToString());
                MovePosition();
                return;
            case '[':
                MovePosition();
                var stringValue = GrabStringValue();
                _currentToken = new Token(TokenType.ColumnIdentifier, stringValue);
                if (CurrentCharacter != ']')
                {
                    throw new InvalidSyntaxException(
                        $"Invalid syntax at position {Position}. Unexpected symbol {CurrentCharacter}.");
                }

                MovePosition();
                return;
        }

        // Allow derived classes to handle additional characters (e.g., double-quotes in Snowflake)
        if (TryHandleAdditionalCharacter())
        {
            return;
        }

        // Allow derived classes to handle special identifier prefixes (e.g., underscores in Snowflake)
        if (TryHandleIdentifierPrefix())
        {
            return;
        }

        if (char.IsDigit(CurrentCharacter))
        {
            ReadDigitToken();
            return;
        }

        if (char.IsLetter(CurrentCharacter))
        {
            ReadLetterToken();
            return;
        }

        throw new InvalidSyntaxException($"Invalid syntax at position {Position}. Unexpected symbol {CurrentCharacter}.");
    }

    /// <summary>
    /// Reads a token that begins with a digit, producing a column identifier when the digits are
    /// followed by an underscore (e.g., "3_REVENUE"), or a numeric token otherwise.
    /// </summary>
    private void ReadDigitToken()
    {
        // Check if this is a column identifier starting with a digit (e.g., "3_REVENUE")
        // by looking ahead to see if there's an underscore after the digit(s)
        var tempPos = Position;
        while (tempPos < Length - 1 && char.IsDigit(_sqlStatement[tempPos]))
        {
            tempPos++;
        }

        // If we found an underscore after digit(s), treat as a column identifier
        if (tempPos < Length - 1 && _sqlStatement[tempPos] == '_')
        {
            var stringValue = GrabStringValue();
            _currentToken = new Token(TokenType.ColumnIdentifier, stringValue);
            return;
        }

        // Otherwise, it's just a number
        var number = GrabNumberValue();
        _currentToken = new Token(TokenType.Number, number.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Reads a token that begins with a letter, producing a function-start token when immediately
    /// followed by '(', or a string identifier token otherwise.
    /// </summary>
    private void ReadLetterToken()
    {
        var stringValue = GrabStringValue();

        // if next char is opening paren then its a function
        if (CurrentCharacter == '(')
        {
            MovePosition();
            _inFunctionBlock = true;
            _currentToken = new Token(TokenType.FunctionStart, stringValue);
            return;
        }

        _currentToken = new Token(TokenType.String, stringValue);
    }

    /// <summary>
    /// Allows derived classes to handle additional characters not covered by the base implementation.
    /// For example, Snowflake uses double-quotes (") for delimited identifiers.
    /// </summary>
    /// <returns>True if the character was handled; false otherwise.</returns>
    protected virtual bool TryHandleAdditionalCharacter() => false;

    /// <summary>
    /// Allows derived classes to handle special identifier prefix characters.
    /// For example, Snowflake allows underscores (_) to start identifiers.
    /// </summary>
    /// <returns>True if the character was handled; false otherwise.</returns>
    protected virtual bool TryHandleIdentifierPrefix() => false;

    protected decimal GrabNumberValue()
    {
        var numberString = new StringBuilder();
        while (char.IsDigit(CurrentCharacter))
        {
            numberString.Append(CurrentCharacter);
            MovePosition();
        }

        if (CurrentCharacter != '.')
        {
            return int.Parse(numberString.ToString());
        }

        numberString.Append(CurrentCharacter);
        MovePosition();

        if (!char.IsDigit(CurrentCharacter))
        {
            throw new InvalidSyntaxException(
                $"Invalid syntax at position {Position}. Unexpected symbol {CurrentCharacter}.");
        }

        while (char.IsDigit(CurrentCharacter))
        {
            numberString.Append(CurrentCharacter);
            MovePosition();
        }

        return decimal.Parse(numberString.ToString());
    }

    protected string GrabStringValue(string prefix = "")
    {
        var stringValue = new StringBuilder(prefix);
        while (char.IsLetterOrDigit(CurrentCharacter) || CurrentCharacter == '_')
        {
            stringValue.Append(CurrentCharacter);
            MovePosition();
        }

        return stringValue.ToString();
    }

    // move position until the current character does not satisfy given condition
    protected bool TrySkip(Func<char, bool> shouldSkipCharFunc)
    {
        if (!shouldSkipCharFunc(CurrentCharacter))
        {
            return true;
        }

        // skip spaces to next viable character
        while (shouldSkipCharFunc(CurrentCharacter))
        {
            MovePosition();

            if (CurrentCharacter == char.MinValue)
            {
                return false;
            }
        }

        return true;
    }

    protected void MovePosition()
    {
        if (Position < Length - 1)
        {
            Position++;
        }
    }
}
#pragma warning restore S2325
