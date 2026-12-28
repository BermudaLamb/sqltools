namespace SqlTools.SqlBreakdown.Lexing;

/// <summary>
/// What a <see cref="RegexToken"/> is (#328). A <see cref="RegexLexer"/>'s pattern names its groups after these, and a
/// dialect uses the ones it has. <see cref="None"/> is no token, and <see cref="Member"/> is never a group's name.
/// </summary>
internal enum RegexTokenKind
{
    None,
    Space,
    Comment,
    Quoted,
    QuotedName,
    Variable,
    Host,
    Number,
    Word,
    Semicolon,
    Comma,
    Dot,
    Open,
    Close,
    Other,

    /// <summary>A word after a dot, as in <c>t.end</c>: never a keyword.</summary>
    Member,
}

/// <summary>
/// A piece of SQL that a <see cref="RegexLexer"/> read: what it is, where it starts and ends, and how many brackets
/// it's inside. A bracket and the one that closes it have the same depth. <c>Text</c> is the token in upper case when
/// its dialect's lexer keeps the text of its kind, such as a word or an operator like <c>*=</c>, and empty otherwise.
/// </summary>
internal readonly record struct RegexToken(RegexTokenKind Kind, string Text, int Start, int End, int Depth)
{
    /// <summary>Whether this is the word <paramref name="word"/>, which must be upper case.</summary>
    internal bool Is(string word) => Kind == RegexTokenKind.Word && string.Equals(Text, word, StringComparison.Ordinal);

    /// <summary>Whether this is one of <paramref name="words"/>, which must be upper case.</summary>
    internal bool IsAny(params string[] words) => Kind == RegexTokenKind.Word && words.Contains(Text, StringComparer.Ordinal);

    /// <summary>Whether this is a count a row limit can take: a number, a variable or a host variable.</summary>
    internal bool IsCount => Kind is RegexTokenKind.Number or RegexTokenKind.Variable or RegexTokenKind.Host;
}
