using System.Globalization;
using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Exceptions;
using SqlTools.SqlBreakdown.Utilities;
using SqlServerStatementReader = SqlTools.Statements.SqlServer.StatementReader;

namespace SqlTools.Statements.BigQuery;

/// <summary>
/// Reads a GoogleSQL expression token by token (#181). A name in backticks, such as
/// <c>`my-project.dataset.table`</c>, is one column identifier; strings of every sort give their value.
/// </summary>
public class StatementReader : SqlServerStatementReader
{
    private static readonly Regex Operator = new(
        @"\G(?:<=|>=|<>|!=|<<|>>|=>|\|\||[=<>|&^~.])", RegexOptions.None, RegexDefaults.MatchTimeout);

    private static readonly Regex Escape = new(
        @"\\(?:[xX](?<hex>[0-9a-fA-F]{2})|u(?<hex>[0-9a-fA-F]{4})|U(?<hex>[0-9a-fA-F]{8})|(?<octal>[0-3][0-7]{2})|(?<one>.))",
        RegexOptions.Singleline | RegexOptions.CultureInvariant,
        RegexDefaults.MatchTimeout);

    /// <summary>
    /// Initializes a new instance of the <see cref="StatementReader"/> class.
    /// </summary>
    /// <param name="sqlStatement">The expression to read.</param>
    public StatementReader(string sqlStatement) : base(sqlStatement)
    {
    }

    /// <summary>
    /// Reads what GoogleSQL writes in its own way: strings, names in backticks, parameters, system variables and operators.
    /// </summary>
    /// <returns>True if the character was handled; false otherwise.</returns>
    protected override bool TryHandleAdditionalCharacter()
    {
        var start = Position;
        var token = BigQueryText.TokenAt(_sqlStatement, start);
        var written = _sqlStatement[start..token.End];
        switch (token.Kind)
        {
            case BigQueryTokenKind.Quoted:
                _currentToken = new Token(written[0] == '`' ? TokenType.ColumnIdentifier : TokenType.String, Value(written));
                break;
            case BigQueryTokenKind.Parameter:
                _currentToken = new Token(TokenType.Parameter, written);
                break;
            case BigQueryTokenKind.SystemVariable:
                _currentToken = new Token(TokenType.String, written);
                break;
            default:
                written = Operator.Match(_sqlStatement, start).Value;
                if (written.Length == 0) return false;
                _currentToken = new Token(TokenType.Operator, written);
                break;
        }

        while (Position < start + written.Length) MovePosition();
        return true;
    }

    /// <summary>
    /// Reads a name that starts with an underscore, such as <c>_TABLE_SUFFIX</c>.
    /// </summary>
    /// <returns>True if the character was handled; false otherwise.</returns>
    protected override bool TryHandleIdentifierPrefix()
    {
        if (CurrentCharacter != '_') return false;

        _currentToken = new Token(TokenType.String, GrabStringValue());
        return true;
    }

    // What a string or a name in backticks stands for: the text in its quotes, its escapes read unless it's raw.
    private string Value(string written)
    {
        var open = written.IndexOfAny(['\'', '"', '`']);
        var quoted = written[open..];
        var quote = new string(quoted[0], 3);
        if (quoted[0] == '`' || !quoted.StartsWith(quote, StringComparison.Ordinal)) quote = quote[..1];
        if (quoted.Length < 2 * quote.Length || !quoted.EndsWith(quote, StringComparison.Ordinal))
        {
            throw new InvalidSyntaxException($"Invalid syntax at position {Position}. Expected closing {quote}.");
        }

        var text = quoted[quote.Length..^quote.Length];
        return written[..open].Contains('r', StringComparison.OrdinalIgnoreCase) ? text : Escape.Replace(text, Unescape);
    }

    private static string Unescape(Match escape)
    {
        if (escape.Groups["hex"].Success)
        {
            var code = int.Parse(escape.Groups["hex"].ValueSpan, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
            return code is (>= 0 and < 0xD800) or (> 0xDFFF and <= 0x10FFFF) ? char.ConvertFromUtf32(code) : escape.Value;
        }

        if (escape.Groups["octal"].Success) return ((char)Convert.ToInt32(escape.Groups["octal"].Value, 8)).ToString();

        return escape.Groups["one"].Value switch
        {
            "a" => "\a",
            "b" => "\b",
            "f" => "\f",
            "n" => "\n",
            "r" => "\r",
            "t" => "\t",
            "v" => "\v",
            var itself => itself,
        };
    }
}
