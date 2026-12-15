using System.Text;

namespace SqlTools.Statements.Sqlite;

/// <summary>What a <see cref="SqliteToken"/> is.</summary>
internal enum SqliteTokenKind
{
    Word,
    Semicolon,
    Open,
    Close
}

/// <summary>
/// A word (upper-cased), a semicolon or a bracket, with where it starts and ends in the text and how many
/// brackets it's inside. A bracket and the one that closes it have the same depth.
/// </summary>
internal readonly record struct SqliteToken(SqliteTokenKind Kind, string Text, int Start, int End, int Depth)
{
    /// <summary>Whether this is the word <paramref name="word"/>, which must be upper case.</summary>
    internal bool Is(string word) => Kind == SqliteTokenKind.Word && string.Equals(Text, word, StringComparison.Ordinal);
}

/// <summary>
/// Reads SQLite's text for the words, semicolons and brackets that split a script into statements and a
/// statement into its parts (#180). Strings, names in <c>"..."</c>, <c>[...]</c> or backticks, and comments
/// are skipped, so a semicolon or keyword in them counts for nothing.
/// </summary>
internal static class SqliteText
{
    /// <summary>The words, semicolons and brackets of <paramref name="sql"/>, in order.</summary>
    internal static List<SqliteToken> Tokenize(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);
        var tokens = new List<SqliteToken>();
        var depth = 0;
        var i = 0;
        while (i < sql.Length)
        {
            var skipped = SkipQuotedOrComment(sql, i);
            var end = skipped > i ? skipped : TokenEnd(sql, i);
            if (skipped == i && KindAt(sql, i) is { } kind)
            {
                if (kind == SqliteTokenKind.Close) depth = Math.Max(depth - 1, 0);
                tokens.Add(new SqliteToken(kind, sql[i..end].ToUpperInvariant(), i, end, depth));
                if (kind == SqliteTokenKind.Open) depth++;
            }

            i = end;
        }

        return tokens;
    }

    /// <summary>The first word of <paramref name="sql"/>, upper-cased, or null when it has none.</summary>
    internal static string? FirstWord(string sql)
        => Tokenize(sql).Where(token => token.Kind == SqliteTokenKind.Word).Select(token => token.Text).FirstOrDefault();

    /// <summary>
    /// The index in <paramref name="tokens"/> of the first <paramref name="word"/> outside brackets that starts
    /// in the text from <paramref name="from"/> up to <paramref name="end"/>, or -1.
    /// </summary>
    internal static int IndexOfWord(List<SqliteToken> tokens, string word, int from, int end)
        => tokens.FindIndex(token => token.Start >= from && token.Start < end && token.Depth == 0 && token.Is(word));

    /// <summary>The index of the bracket that closes the one at <paramref name="open"/>, or -1 when it isn't closed.</summary>
    internal static int ClosingIndex(List<SqliteToken> tokens, int open)
        => tokens.FindIndex(open + 1, token => token.Kind == SqliteTokenKind.Close && token.Depth == tokens[open].Depth);

    /// <summary>
    /// <paramref name="sql"/> with its names in brackets or backticks written in double quotes, the standard way.
    /// </summary>
    internal static string QuoteNames(string sql)
    {
        var text = new StringBuilder();
        var i = 0;
        while (i < sql.Length)
        {
            var end = Math.Max(SkipQuotedOrComment(sql, i), i + 1);
            text.Append(sql[i] is '[' or '`' ? QuoteName(sql[i..end]) : sql[i..end]);
            i = end;
        }

        return text.ToString();
    }

    /// <summary>
    /// How many of a trigger body's BEGIN and CASE are open after <paramref name="token"/>: each END closes one.
    /// </summary>
    internal static int Nest(int open, SqliteToken token)
    {
        if (token.Is("BEGIN") || token.Is("CASE")) return open + 1;
        return token.Is("END") ? Math.Max(open - 1, 0) : open;
    }

    /// <summary>Whether <paramref name="sql"/> has anything but white space and comments.</summary>
    internal static bool HasCode(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);
        var i = 0;
        while (i < sql.Length && (char.IsWhiteSpace(sql[i]) || IsCommentAt(sql, i)))
        {
            i = Math.Max(SkipQuotedOrComment(sql, i), i + 1);
        }

        return i < sql.Length;
    }

    /// <summary>
    /// When a string, quoted name or comment starts at <paramref name="i"/>, the index just after it; otherwise
    /// <paramref name="i"/>. A <c>--</c> comment stops before its line break.
    /// </summary>
    internal static int SkipQuotedOrComment(string sql, int i)
    {
        switch (sql[i])
        {
            case '\'' or '"' or '`':
                return QuotedEnd(sql, i, sql[i]);
            case '[':
                // A bracket can't be doubled in a name.
                var bracket = sql.IndexOf(']', i);
                return bracket < 0 ? sql.Length : bracket + 1;
        }

        if (!IsCommentAt(sql, i)) return i;
        var (close, length) = sql[i] == '-' ? ("\n", 0) : ("*/", 2);
        var found = sql.IndexOf(close, i + 2, StringComparison.Ordinal);
        return found < 0 ? sql.Length : found + length;
    }

    // [name] or `name` as "name". One that's never closed is left as it is.
    private static string QuoteName(string written)
    {
        var close = written[0] == '[' ? ']' : '`';
        return written.Length > 1 && written[^1] == close
            ? $"\"{written[1..^1].Replace("``", "`", StringComparison.Ordinal).Replace("\"", "\"\"", StringComparison.Ordinal)}\""
            : written;
    }

    private static bool IsCommentAt(string sql, int i)
        => string.CompareOrdinal(sql, i, "--", 0, 2) == 0 || string.CompareOrdinal(sql, i, "/*", 0, 2) == 0;

    // After the closing quote of the text that opens at open; a doubled closing quote is part of the text.
    private static int QuotedEnd(string sql, int open, char close)
    {
        var end = sql.IndexOf(close, open + 1);
        while (end >= 0 && end + 1 < sql.Length && sql[end + 1] == close)
        {
            end = sql.IndexOf(close, end + 2);
        }

        return end < 0 ? sql.Length : end + 1;
    }

    private static SqliteTokenKind? KindAt(string sql, int i) => sql[i] switch
    {
        ';' => SqliteTokenKind.Semicolon,
        '(' => SqliteTokenKind.Open,
        ')' => SqliteTokenKind.Close,
        var c when IsWordStart(c) && (i == 0 || !GoesOn(sql[i - 1])) => SqliteTokenKind.Word,
        _ => null,
    };

    // After the word that starts at i, or the one character there.
    private static int TokenEnd(string sql, int i)
    {
        var end = i + 1;
        while (IsWordStart(sql[i]) && end < sql.Length && IsWordPart(sql[end])) end++;
        return end;
    }

    // Whether a word can't start after c: it's the rest of a parameter (:end), a column of a table (t.end) or a number.
    private static bool GoesOn(char c) => IsWordPart(c) || c is ':' or '@' or '$' or '?' or '.';

    private static bool IsWordStart(char c) => char.IsLetter(c) || c == '_';

    private static bool IsWordPart(char c) => char.IsLetterOrDigit(c) || c is '_' or '$';
}
