namespace SqlTools.Statements.Redshift;

/// <summary>
/// Follows a script's tokens to tell which of its PL/pgSQL blocks are open (#182): <c>[DECLARE ...] BEGIN ... END</c>,
/// <c>IF ... END IF</c>, <c>LOOP ... END LOOP</c> (after WHILE and FOR too) and <c>CASE ... END</c>. A semicolon ends a
/// statement when none is.
/// </summary>
/// <remarks>
/// <c>BEGIN;</c>, <c>BEGIN TRANSACTION</c>, <c>BEGIN WORK</c> and <c>BEGIN ISOLATION LEVEL ...</c> start a transaction
/// and open none, and a lone <c>END;</c> commits one. <c>DECLARE c CURSOR FOR ...</c> is a statement of its own.
/// </remarks>
internal sealed class BlockNesting
{
    private const string Declare = "DECLARE";

    private readonly Stack<string> _open = new();
    private RedshiftToken _previous;

    /// <summary>How many blocks are open.</summary>
    internal int Depth => _open.Count;

    /// <summary>Whether the next token starts a statement.</summary>
    internal bool IsAtStart { get; private set; } = true;

    /// <summary>Whether a BEGIN with <paramref name="next"/> after it starts a transaction rather than a block.</summary>
    internal static bool IsTransactionStart(RedshiftToken next)
        => next.Kind is RedshiftTokenKind.None or RedshiftTokenKind.Semicolon
            || next.IsAny("TRANSACTION", "WORK", "ISOLATION", "READ");

    /// <summary>Takes the token at <paramref name="k"/> into account; the tokens aren't white space or comments.</summary>
    /// <param name="tokens">The tokens.</param>
    /// <param name="k">The index of the token to read; those before it have been read.</param>
    internal void Read(List<RedshiftToken> tokens, int k)
    {
        var token = tokens[k];
        if (token.Kind == RedshiftTokenKind.Word && !_previous.Is("END")) Open(tokens, k);
        if (token.Is("END")) _open.TryPop(out _);

        IsAtStart = token.Kind is RedshiftTokenKind.Semicolon or RedshiftTokenKind.Label
            || token.IsAny("BEGIN", "THEN", "ELSE", "LOOP", "EXCEPTION")
            || (token.Is(Declare) && _open.TryPeek(out var top) && top == Declare);
        _previous = token;
    }

    private void Open(List<RedshiftToken> tokens, int k)
    {
        var token = tokens[k];
        var next = At(tokens, k + 1);
        switch (token.Text)
        {
            // The declarations of a block come before its BEGIN, which takes their place.
            case "BEGIN" when IsAtStart && !(Depth == 0 && IsTransactionStart(next)):
                if (_open.TryPeek(out var top) && top == Declare) _open.Pop();
                _open.Push(token.Text);
                break;

            // DECLARE name [BINARY] [INSENSITIVE] [NO SCROLL] CURSOR is a statement of its own.
            case Declare when IsAtStart && !At(tokens, k + 2).IsAny("CURSOR", "BINARY", "INSENSITIVE", "NO", "SCROLL"):
                _open.Push(Declare);
                break;
            case "IF" when IsAtStart:
            case "LOOP":
            case "CASE":
                _open.Push(token.Text);
                break;
        }
    }

    private static RedshiftToken At(List<RedshiftToken> tokens, int k) => k < tokens.Count ? tokens[k] : default;
}
