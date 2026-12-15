namespace SqlTools.Statements.MySql;

/// <summary>
/// How deep the reading is in MySQL compound statements (#178): <c>BEGIN ... END</c>, and <c>IF</c>, <c>CASE</c>,
/// <c>LOOP</c>, <c>WHILE</c> and <c>REPEAT</c>, which end with <c>END IF</c> and the like. A semicolon at depth 0
/// ends a statement; one deeper is inside a compound statement.
/// </summary>
/// <remarks>
/// What an END closes is known from the word after it, so it's closed when that is read: <c>END IF</c> closes the
/// innermost IF, and a plain END the innermost BEGIN or CASE, with anything opened inside it. So an <c>IF(a, b, c)</c>
/// function taken for an IF statement, as in <c>CASE WHEN x THEN IF(a, b, c) END</c>, is closed with its CASE.
/// MariaDB's <c>FOR ... DO ... END FOR</c> is one too (#179). MySQL has no FOR loop, so no MySQL statement starts with FOR.
/// </remarks>
internal sealed class BlockNesting
{
    // Words that end with END x.
    private static readonly HashSet<string> EndedWords = new(StringComparer.Ordinal) { "IF", "CASE", "LOOP", "WHILE", "REPEAT" };

    // Words after which a statement starts, so IF or REPEAT there is a statement, not the IF() or REPEAT() function.
    private static readonly HashSet<string> StatementLeads = new(StringComparer.Ordinal) { "BEGIN", "THEN", "ELSE", "DO", "LOOP", "REPEAT" };

    private readonly Stack<string> _open = new();
    private MySqlToken _previous;

    /// <summary>How many compound statements are open.</summary>
    internal int Depth => _open.Count;

    /// <summary>Takes the token into account.</summary>
    internal void Read(MySqlToken token)
    {
        var previous = _previous;
        _previous = token;
        if (previous.Is("END"))
        {
            Close(token);
            if (IsEndedWord(token)) return;
        }

        if (token.Is("END")) return;

        if (IsTransactionStart(token, previous))
        {
            _open.TryPop(out _);
        }
        else if (Opens(token, previous))
        {
            _open.Push(token.Text);
        }
    }

    /// <summary>Closes what an END at the very end of the text closes.</summary>
    internal void Finish()
    {
        if (_previous.Is("END")) Close(default);
        _previous = default;
    }

    /// <summary>Closes every compound statement, for a new statement.</summary>
    internal void Reset()
    {
        _open.Clear();
        _previous = default;
    }

    // Closes what the END before next closes: up to the word next names, or up to a BEGIN or CASE.
    private void Close(MySqlToken next)
    {
        // END FOR closes a FOR loop, but CASE ... END FOR UPDATE closes a CASE.
        var named = IsEndedWord(next) || (next.Is("FOR") && _open.TryPeek(out var top) && top is "FOR");
        while (_open.TryPop(out var word))
        {
            if (named ? string.Equals(word, next.Text, StringComparison.Ordinal) : word is "BEGIN" or "CASE") return;
        }
    }

    private static bool IsEndedWord(MySqlToken token) => token.Kind == MySqlTokenKind.Word && EndedWords.Contains(token.Text);

    private static bool Opens(MySqlToken token, MySqlToken previous) => token.Kind == MySqlTokenKind.Word && token.Text switch
    {
        "BEGIN" or "CASE" or "LOOP" or "WHILE" => true,
        "IF" or "REPEAT" or "FOR" => StartsStatement(previous),
        _ => false,
    };

    private static bool StartsStatement(MySqlToken previous)
        => previous.Kind is MySqlTokenKind.None or MySqlTokenKind.Semicolon or MySqlTokenKind.Label
           || (previous.Kind == MySqlTokenKind.Word && StatementLeads.Contains(previous.Text));

    // BEGIN; and BEGIN WORK start a transaction: the BEGIN read just before opened no block.
    private static bool IsTransactionStart(MySqlToken token, MySqlToken previous)
        => previous.Is("BEGIN") && (token.Kind == MySqlTokenKind.Semicolon || token.Is("WORK"));
}
