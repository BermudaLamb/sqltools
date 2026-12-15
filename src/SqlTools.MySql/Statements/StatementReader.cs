using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Exceptions;
using SqlServerStatementReader = SqlTools.Statements.SqlServer.StatementReader;

namespace SqlTools.Statements.MySql;

/// <summary>
/// MySQL-specific tokenizer that reads a MySQL expression and parses out each part as a token (#178): backtick
/// names (<c>`order id`</c>, a doubled backtick being one), strings in single or double quotes with doubled quotes
/// and backslash escapes, <c>?</c> and <c>@name</c> parameters, <c>@@name</c> system variables, and MySQL's
/// operators, such as the null-safe <c>&lt;=&gt;</c>.
/// </summary>
public class StatementReader : SqlServerStatementReader
{
    // Longest first, so <=> isn't read as <= and >.
    private static readonly string[] Operators =
    [
        "<=>", "<=", ">=", "<>", "!=", "||", "&&", ":=", "=", "<", ">", "!", "|", "&", "^", "~", "%", ".",
    ];

    /// <summary>
    /// Initializes a new instance of the <see cref="StatementReader"/> class.
    /// </summary>
    /// <param name="sqlStatement">The expression to read.</param>
    public StatementReader(string sqlStatement) : base(sqlStatement)
    {
    }

    /// <summary>
    /// Reads MySQL's backtick names, strings, parameters, variables and operators.
    /// </summary>
    /// <returns>True if the character was handled; false otherwise.</returns>
    protected override bool TryHandleAdditionalCharacter()
    {
        switch (CurrentCharacter)
        {
            case '`':
                ReadQuoted(TokenType.ColumnIdentifier);
                return true;
            case '\'' or '"':
                ReadQuoted(TokenType.String);
                return true;
            case '?':
                MovePosition();
                _currentToken = new Token(TokenType.Parameter, StatementParser.Placeholder);
                return true;
            case '@':
                ReadVariable();
                return true;
            default:
                return TryReadOperator();
        }
    }

    // A name or string up to its closing quote, which has to be there.
    private void ReadQuoted(TokenType type)
    {
        var quote = CurrentCharacter;
        MovePosition();
        var text = new StringBuilder();
        while (CurrentCharacter != char.MinValue && !IsClosingQuote(quote))
        {
            text.Append(ReadQuotedCharacter(quote));
        }

        if (CurrentCharacter != quote)
        {
            throw new InvalidSyntaxException($"Invalid syntax at position {Position}. Expected closing {quote}.");
        }

        MovePosition();
        _currentToken = new Token(type, text.ToString());
    }

    // A doubled quote is one quote in the text.
    private bool IsClosingQuote(char quote) => CurrentCharacter == quote && NextCharacter != quote;

    // One character of quoted text: a doubled quote gives one, and in a string a backslash escapes the next.
    private string ReadQuotedCharacter(char quote)
    {
        var c = CurrentCharacter;
        MovePosition();
        if (c == quote)
        {
            MovePosition();
            return quote.ToString();
        }

        if (c != '\\' || quote == '`' || CurrentCharacter == char.MinValue)
        {
            return c.ToString();
        }

        var escaped = CurrentCharacter;
        MovePosition();
        return Unescape(escaped);
    }

    // @name is a parameter; @@name a system variable, read as a name.
    private void ReadVariable()
    {
        MovePosition();
        if (CurrentCharacter == '@')
        {
            MovePosition();
            _currentToken = new Token(TokenType.String, GrabStringValue("@@"));
            return;
        }

        if (!char.IsLetterOrDigit(CurrentCharacter) && CurrentCharacter != '_')
        {
            throw new InvalidSyntaxException($"Invalid syntax at position {Position}. Expected a name after @.");
        }

        _currentToken = new Token(TokenType.Parameter, GrabStringValue("@"));
    }

    private bool TryReadOperator()
    {
        var match = Array.Find(Operators, op => string.CompareOrdinal(_sqlStatement, Position, op, 0, op.Length) == 0);
        if (match is null)
        {
            return false;
        }

        for (var k = 0; k < match.Length; k++)
        {
            MovePosition();
        }

        _currentToken = new Token(TokenType.Operator, match);
        return true;
    }

    private char NextCharacter => Position + 1 < Length ? _sqlStatement[Position + 1] : char.MinValue;

    // MySQL's escapes; \% and \_ keep their backslash for LIKE, and any other character stands for itself.
    private static string Unescape(char c) => c switch
    {
        '0' => "\0",
        'b' => "\b",
        'n' => "\n",
        'r' => "\r",
        't' => "\t",
        'Z' => "\u001A",
        '%' or '_' => $"\\{c}",
        _ => c.ToString(),
    };
}
