namespace SqlTools.Statements.BigQuery;

/// <summary>
/// Follows a script's tokens to tell which of its blocks are open (#181): <c>BEGIN</c>, <c>IF</c>, <c>LOOP</c>,
/// <c>WHILE</c>, <c>REPEAT</c>, <c>FOR</c> and the two sorts of <c>CASE</c>. A semicolon ends a statement when none is.
/// </summary>
/// <remarks>
/// Most of these words aren't reserved, so each opens a block only where a statement starts: <c>SELECT begin, loop</c>
/// names columns, and <c>IF(a, b, c)</c> is a function. <c>BEGIN;</c> and <c>BEGIN TRANSACTION</c> open none.
/// </remarks>
internal sealed class BlockNesting
{
    private const string CaseExpression = "CASE expression";

    private readonly Stack<string> _open = new();
    private BigQueryToken _previous;
    private string? _firstWord;
    private bool _wasAtStart;
    private bool _hasOpened;
    private bool _isProcedure;

    /// <summary>How many blocks are open.</summary>
    internal int Depth => _open.Count;

    /// <summary>Whether the next token starts a statement.</summary>
    internal bool IsAtStart { get; private set; } = true;

    /// <summary>Whether a BEGIN with <paramref name="next"/> after it starts a transaction rather than a block.</summary>
    internal static bool IsTransactionStart(BigQueryToken next)
        => next.Kind is BigQueryTokenKind.None or BigQueryTokenKind.Semicolon || next.Is("TRANSACTION");

    /// <summary>Takes the next token, which isn't white space or a comment, into account.</summary>
    internal void Read(BigQueryToken token)
    {
        if (_hasOpened && _previous.Is("BEGIN") && IsTransactionStart(token)) _open.Pop();
        if (token.Kind == BigQueryTokenKind.Word) _firstWord ??= token.Text;
        _isProcedure |= _firstWord == "CREATE" && token.Depth == 0 && token.Is("PROCEDURE");

        var opened = BlockOpenedBy(token);
        _hasOpened = opened is not null;
        if (opened is not null) _open.Push(opened);
        if (token.Is("END")) _open.TryPop(out _);

        var startsNext = StartsNext(token);
        _wasAtStart = IsAtStart;
        IsAtStart = startsNext;
        _previous = token;
        if (token.Kind == BigQueryTokenKind.Semicolon && Depth == 0)
        {
            _firstWord = null;
            _isProcedure = false;
        }
    }

    private string? BlockOpenedBy(BigQueryToken token)
    {
        // The word after END says what it closes, as in END IF.
        if (token.Kind != BigQueryTokenKind.Word || _previous.Is("END")) return null;

        return token.Text switch
        {
            "CASE" => IsAtStart ? token.Text : CaseExpression,

            // A procedure's body comes after its arguments and options.
            "BEGIN" when IsAtStart || (_isProcedure && Depth == 0 && token.Depth == 0) => token.Text,
            "IF" or "LOOP" or "WHILE" or "REPEAT" or "FOR" when IsAtStart => token.Text,
            _ => null,
        };
    }

    // Whether a statement starts after the token, whose own block is open already.
    private bool StartsNext(BigQueryToken token) => token.Kind switch
    {
        BigQueryTokenKind.Semicolon => true,

        // A label's, as in loop_1: LOOP.
        BigQueryTokenKind.Colon => _wasAtStart && _previous.Kind == BigQueryTokenKind.Word,
        BigQueryTokenKind.Word => token.Text switch
        {
            "BEGIN" or "LOOP" or "REPEAT" => _hasOpened,
            "THEN" or "ELSE" or "DO" => _open.TryPeek(out var block) && block != CaseExpression,
            _ => false,
        },
        _ => false,
    };
}
