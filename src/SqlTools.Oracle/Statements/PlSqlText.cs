namespace SqlTools.Statements.Oracle;

/// <summary>What a <see cref="PlSqlToken"/> is.</summary>
internal enum PlSqlTokenKind
{
    None,
    Word,
    Semicolon,
    Slash
}

/// <summary>
/// A word (upper-cased), a semicolon, or a line holding only <c>/</c>, with where it starts and ends in the text.
/// </summary>
internal readonly record struct PlSqlToken(PlSqlTokenKind Kind, string Text, int Start, int End)
{
    /// <summary>Whether this is the word <paramref name="word"/>, which must be upper case.</summary>
    internal bool Is(string word) => Kind == PlSqlTokenKind.Word && string.Equals(Text, word, StringComparison.Ordinal);
}

/// <summary>
/// Reads Oracle SQL and PL/SQL text for the words, semicolons and <c>/</c> lines that split a script into
/// statements and a block into its parts (#170). Strings (<c>'it''s'</c> and <c>q'[...]'</c>), quoted names
/// and comments are skipped, so a semicolon or keyword in them counts for nothing.
/// </summary>
internal static class PlSqlText
{
    /// <summary>The words, semicolons and <c>/</c> lines of <paramref name="sql"/>, in order.</summary>
    internal static List<PlSqlToken> Tokenize(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);
        var tokens = new List<PlSqlToken>();
        var i = 0;
        while (i < sql.Length)
        {
            var skipped = SkipQuotedOrComment(sql, i);
            i = skipped > i ? skipped : ReadToken(sql, i, tokens);
        }

        return tokens;
    }

    /// <summary>The first word of <paramref name="sql"/>, upper-cased, or null when it has none.</summary>
    internal static string? FirstWord(string sql)
        => Tokenize(sql).FirstOrDefault(token => token.Kind == PlSqlTokenKind.Word).Text;

    /// <summary>Whether <paramref name="sql"/> has anything but white space and comments.</summary>
    internal static bool HasCode(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);
        var i = 0;
        while (i < sql.Length)
        {
            if (IsCommentStart(sql, i))
            {
                i = SkipQuotedOrComment(sql, i);
                continue;
            }

            if (!char.IsWhiteSpace(sql[i]))
            {
                return true;
            }

            i++;
        }

        return false;
    }

    /// <summary>
    /// The index of the <c>)</c> that closes the <c>(</c> at <paramref name="open"/>, or -1 when it isn't closed.
    /// </summary>
    internal static int ClosingParenthesis(string sql, int open)
    {
        var depth = 0;
        var i = open;
        while (i < sql.Length)
        {
            var skipped = SkipQuotedOrComment(sql, i);
            if (skipped > i)
            {
                i = skipped;
                continue;
            }

            if (sql[i] == '(')
            {
                depth++;
            }
            else if (sql[i] == ')')
            {
                depth--;
                if (depth == 0) return i;
            }

            i++;
        }

        return -1;
    }

    /// <summary>
    /// When a string, quoted name or comment starts at <paramref name="i"/>, the index just after it; otherwise
    /// <paramref name="i"/>. A <c>--</c> comment stops before its line break, so the next line is read as a line.
    /// </summary>
    internal static int SkipQuotedOrComment(string sql, int i)
    {
        var c = sql[i];
        var next = i + 1 < sql.Length ? sql[i + 1] : '\0';
        return c switch
        {
            '\'' => SkipString(sql, i + 1),
            '"' => After(sql.IndexOf('"', i + 1), 1, sql.Length),
            '-' when next == '-' => LineEnd(sql, i),
            '/' when next == '*' => After(sql.IndexOf("*/", i + 2, StringComparison.Ordinal), 2, sql.Length),
            'q' or 'Q' when next == '\'' && (i == 0 || !IsWordPart(sql[i - 1])) => SkipQuoteDelimited(sql, i + 2),
            _ => i,
        };
    }

    // A ;, a / line or a word at i, added to tokens; where reading goes on.
    private static int ReadToken(string sql, int i, List<PlSqlToken> tokens)
    {
        var c = sql[i];
        if (c == ';')
        {
            tokens.Add(new PlSqlToken(PlSqlTokenKind.Semicolon, ";", i, i + 1));
            return i + 1;
        }

        if (c == '/' && IsAloneOnLine(sql, i))
        {
            var end = LineEnd(sql, i);
            tokens.Add(new PlSqlToken(PlSqlTokenKind.Slash, "/", i, end));
            return end;
        }

        if (!IsWordStart(c) || (i > 0 && IsWordPart(sql[i - 1])))
        {
            return i + 1;
        }

        var wordEnd = i;
        while (wordEnd < sql.Length && IsWordPart(sql[wordEnd]))
        {
            wordEnd++;
        }

        tokens.Add(new PlSqlToken(PlSqlTokenKind.Word, sql[i..wordEnd].ToUpperInvariant(), i, wordEnd));
        return wordEnd;
    }

    // After a '...' string whose text starts at start; '' inside it is a quote, not its end.
    private static int SkipString(string sql, int start)
    {
        var j = start;
        while (j < sql.Length)
        {
            if (sql[j] != '\'')
            {
                j++;
            }
            else if (j + 1 < sql.Length && sql[j + 1] == '\'')
            {
                j += 2;
            }
            else
            {
                return j + 1;
            }
        }

        return sql.Length;
    }

    // After a q'[...]' string whose delimiter is at start: it ends at the closing delimiter and a quote.
    private static int SkipQuoteDelimited(string sql, int start)
    {
        if (start >= sql.Length) return sql.Length;
        var close = sql[start] switch
        {
            '[' => ']',
            '{' => '}',
            '(' => ')',
            '<' => '>',
            var same => same,
        };
        return After(sql.IndexOf($"{close}'", start + 1, StringComparison.Ordinal), 2, sql.Length);
    }

    // Whether the / at i is alone on its line, as SQL*Plus wants it to end a statement.
    private static bool IsAloneOnLine(string sql, int i)
    {
        var lineStart = i == 0 ? 0 : sql.LastIndexOf('\n', i - 1) + 1;
        return string.IsNullOrWhiteSpace(sql[lineStart..i]) && string.IsNullOrWhiteSpace(sql[(i + 1)..LineEnd(sql, i)]);
    }

    private static bool IsCommentStart(string sql, int i)
        => i + 1 < sql.Length && ((sql[i] == '-' && sql[i + 1] == '-') || (sql[i] == '/' && sql[i + 1] == '*'));

    private static int LineEnd(string sql, int i)
    {
        var lineBreak = sql.IndexOf('\n', i);
        return lineBreak < 0 ? sql.Length : lineBreak;
    }

    private static int After(int found, int length, int end) => found < 0 ? end : found + length;

    private static bool IsWordStart(char c) => char.IsLetter(c) || c == '_';

    private static bool IsWordPart(char c) => char.IsLetterOrDigit(c) || c is '_' or '$' or '#';
}

/// <summary>
/// How deep the reading is in PL/SQL blocks and statements that end with END: <c>DECLARE ... BEGIN ... END</c>,
/// <c>IF ... END IF</c>, <c>LOOP ... END LOOP</c> and <c>CASE ... END</c> (#170). A semicolon at depth 0 ends a
/// statement; one deeper is inside a block.
/// </summary>
internal sealed class BlockNesting
{
    private readonly Stack<string> _open = new();
    private bool _afterEnd;

    /// <summary>How many blocks are open.</summary>
    internal int Depth => _open.Count;

    /// <summary>Takes the token into account.</summary>
    internal void Read(PlSqlToken token)
    {
        var afterEnd = _afterEnd;
        _afterEnd = false;
        if (token.Kind != PlSqlTokenKind.Word) return;

        // The IF of END IF, and the like, closes nothing more.
        if (afterEnd && (token.Text is "IF" or "LOOP" or "CASE")) return;

        switch (token.Text)
        {
            case "BEGIN":
                // DECLARE's BEGIN carries on its block.
                if (_open.TryPeek(out var top) && top == "DECLARE") _open.Pop();
                _open.Push(token.Text);
                break;
            case "DECLARE" or "IF" or "LOOP" or "CASE":
                _open.Push(token.Text);
                break;
            case "END":
                _open.TryPop(out _);
                _afterEnd = true;
                break;
        }
    }

    /// <summary>Closes every block, for a new statement.</summary>
    internal void Reset()
    {
        _open.Clear();
        _afterEnd = false;
    }
}
