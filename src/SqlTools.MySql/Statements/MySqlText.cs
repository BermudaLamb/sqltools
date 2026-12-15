namespace SqlTools.Statements.MySql;

/// <summary>What a <see cref="MySqlToken"/> is.</summary>
internal enum MySqlTokenKind
{
    None,
    Word,
    Label,
    Semicolon,
    Comma,
    Open,
    Close
}

/// <summary>
/// A word (upper-cased), a label (<c>name:</c>, as written), a semicolon, a comma or a bracket, with where it
/// starts and ends in the text.
/// </summary>
internal readonly record struct MySqlToken(MySqlTokenKind Kind, string Text, int Start, int End)
{
    /// <summary>Whether this is the word <paramref name="word"/>, which must be upper case.</summary>
    internal bool Is(string word) => Kind == MySqlTokenKind.Word && string.Equals(Text, word, StringComparison.Ordinal);
}

/// <summary>
/// Reads MySQL text for the words, labels, semicolons, commas and brackets that split a script, a block and a
/// statement into their parts (#178). Strings (<c>'...'</c> and <c>"..."</c>, with backslash escapes and doubled
/// quotes), backtick names, variables, comments (<c>#</c>, <c>-- </c> and <c>/* */</c>) and version comments
/// (<c>/*! ... */</c>) are passed over, so a keyword or semicolon in them counts for nothing.
/// </summary>
internal static class MySqlText
{
    private static readonly char[] LineBreaks = ['\r', '\n'];

    /// <summary>The tokens of <paramref name="sql"/>, in order.</summary>
    internal static List<MySqlToken> Tokenize(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);
        var tokens = new List<MySqlToken>();
        var i = 0;
        while (i < sql.Length)
        {
            var skipped = Skip(sql, i);
            i = skipped > i ? skipped : ReadToken(sql, i, tokens);
        }

        return tokens;
    }

    /// <summary>The first word of <paramref name="sql"/>, upper-cased, or null when it has none.</summary>
    internal static string? FirstWord(string sql) => Tokenize(sql).Find(token => token.Kind == MySqlTokenKind.Word).Text;

    /// <summary>
    /// Whether <paramref name="sql"/> has anything but white space and comments. A version comment is code, and so is
    /// <c>/*M! ... */</c> when <paramref name="mariaDb"/> is true.
    /// </summary>
    internal static bool HasCode(string sql, bool mariaDb = false)
    {
        ArgumentNullException.ThrowIfNull(sql);
        var i = 0;
        while (i < sql.Length)
        {
            var end = CommentEnd(sql, i, mariaDb);
            if (end > i)
            {
                i = end;
            }
            else if (char.IsWhiteSpace(sql[i]))
            {
                i++;
            }
            else
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>+1 for an opening bracket, -1 for a closing one, 0 for anything else.</summary>
    internal static int DepthChange(MySqlToken token) => token.Kind switch
    {
        MySqlTokenKind.Open => 1,
        MySqlTokenKind.Close => -1,
        _ => 0,
    };

    /// <summary>The index of the token that closes the bracket at <paramref name="open"/>, or -1 when none does.</summary>
    internal static int Closing(List<MySqlToken> tokens, int open)
    {
        var depth = 0;
        for (var k = open; k < tokens.Count; k++)
        {
            depth += DepthChange(tokens[k]);
            if (depth == 0)
            {
                return k;
            }
        }

        return -1;
    }

    /// <summary>
    /// The index of the first <paramref name="word"/> outside brackets, from the token at <paramref name="from"/> on,
    /// or -1. Reading starts outside brackets.
    /// </summary>
    internal static int IndexOfWord(List<MySqlToken> tokens, string word, int from)
    {
        var depth = 0;
        for (var k = from; k < tokens.Count; k++)
        {
            if (depth == 0 && tokens[k].Is(word))
            {
                return k;
            }

            depth += DepthChange(tokens[k]);
        }

        return -1;
    }

    /// <summary>
    /// Whether the token at <paramref name="k"/> is the ORDER or GROUP of an index hint, as in
    /// <c>USE INDEX FOR ORDER BY (i)</c>, and not of a clause (#220).
    /// </summary>
    internal static bool IsInIndexHint(List<MySqlToken> tokens, int k)
        => k > 0 && tokens[k - 1].Is("FOR") && (tokens[k].Is("ORDER") || tokens[k].Is("GROUP"));

    /// <summary>The parts of <paramref name="sql"/> between its commas outside brackets, trimmed; blank text has none.</summary>
    internal static List<string> SplitAtCommas(string sql)
    {
        var parts = new List<string>();
        if (string.IsNullOrWhiteSpace(sql))
        {
            return parts;
        }

        var start = 0;
        var depth = 0;
        foreach (var token in Tokenize(sql))
        {
            depth += DepthChange(token);
            if (depth == 0 && token.Kind == MySqlTokenKind.Comma)
            {
                parts.Add(sql[start..token.Start].Trim());
                start = token.End;
            }
        }

        parts.Add(sql[start..].Trim());
        return parts;
    }

    /// <summary>
    /// When a string, backtick name, comment or version comment starts at <paramref name="i"/>, the index just
    /// after it; otherwise <paramref name="i"/>. A line comment stops before its line break.
    /// </summary>
    internal static int Skip(string sql, int i) => sql[i] switch
    {
        '\'' or '"' => QuotedEnd(sql, i, escapes: true),
        '`' => QuotedEnd(sql, i, escapes: false),
        '/' when At(sql, i, "/*!") => BlockCommentEnd(sql, i),
        _ => CommentEnd(sql, i),
    };

    /// <summary>
    /// When a comment starts at <paramref name="i"/>, the index just after it (before the line break for <c>#</c>
    /// and <c>-- </c>); otherwise <paramref name="i"/>. MySQL wants white space after <c>--</c>, and runs the
    /// text of a <c>/*! ... */</c> version comment, so neither <c>a--1</c> nor a version comment is a comment.
    /// <c>/*M! ... */</c> is a comment to MySQL, and code when <paramref name="mariaDb"/> is true (#179).
    /// </summary>
    internal static int CommentEnd(string sql, int i, bool mariaDb = false)
    {
        if (sql[i] == '#' || IsDashComment(sql, i))
        {
            var lineBreak = sql.IndexOfAny(LineBreaks, i);
            return lineBreak < 0 ? sql.Length : lineBreak;
        }

        var isCode = At(sql, i, "/*!") || (mariaDb && At(sql, i, "/*M!"));
        return At(sql, i, "/*") && !isCode ? BlockCommentEnd(sql, i) : i;
    }

    /// <summary>
    /// Reads the token at <paramref name="i"/> into <paramref name="tokens"/>, if there is one, and gives where
    /// reading goes on. Variables (<c>@name</c>, <c>@@name</c>) and words after a dot (<c>t.end</c>) are never
    /// keywords, so they give no token.
    /// </summary>
    internal static int ReadToken(string sql, int i, List<MySqlToken> tokens)
    {
        var c = sql[i];
        var kind = c switch
        {
            ';' => MySqlTokenKind.Semicolon,
            ',' => MySqlTokenKind.Comma,
            '(' => MySqlTokenKind.Open,
            ')' => MySqlTokenKind.Close,
            _ => MySqlTokenKind.None,
        };
        if (kind != MySqlTokenKind.None)
        {
            tokens.Add(new MySqlToken(kind, c.ToString(), i, i + 1));
            return i + 1;
        }

        if (c == '@')
        {
            var name = i;
            while (name < sql.Length && sql[name] == '@') name++;
            return WordEnd(sql, name);
        }

        if (!IsWordStart(c)) return i + 1;

        var end = WordEnd(sql, i);
        if (i > 0 && (IsWordPart(sql[i - 1]) || sql[i - 1] == '.')) return end;

        var colon = LabelColon(sql, end);
        tokens.Add(colon < 0
            ? new MySqlToken(MySqlTokenKind.Word, sql[i..end].ToUpperInvariant(), i, end)
            : new MySqlToken(MySqlTokenKind.Label, sql[i..end], i, colon + 1));
        return colon < 0 ? end : colon + 1;
    }

    /// <summary>The index after the word that starts at <paramref name="i"/>.</summary>
    internal static int WordEnd(string sql, int i)
    {
        var end = i;
        while (end < sql.Length && IsWordPart(sql[end])) end++;
        return end;
    }

    // $ is left out, so a $$ delimiter right after END still ends the statement.
    internal static bool IsWordPart(char c) => char.IsLetterOrDigit(c) || c == '_';

    private static bool IsWordStart(char c) => char.IsLetter(c) || c == '_';

    // The : after a label (lbl: BEGIN), or -1. := is an assignment, not a label.
    private static int LabelColon(string sql, int end)
    {
        var j = end;
        while (j < sql.Length && sql[j] is ' ' or '\t') j++;
        var isColon = j < sql.Length && sql[j] == ':' && (j + 1 == sql.Length || sql[j + 1] != '=');
        return isColon ? j : -1;
    }

    private static bool IsDashComment(string sql, int i)
        => At(sql, i, "--") && (i + 2 == sql.Length || char.IsWhiteSpace(sql[i + 2]) || char.IsControl(sql[i + 2]));

    private static int BlockCommentEnd(string sql, int i)
    {
        var close = sql.IndexOf("*/", i + 2, StringComparison.Ordinal);
        return close < 0 ? sql.Length : close + 2;
    }

    // After the quoted text that opens at i: a doubled quote is one inside it, and in a string so is one after a backslash.
    private static int QuotedEnd(string sql, int i, bool escapes)
    {
        var quote = sql[i];
        var j = i + 1;
        while (j < sql.Length)
        {
            if (escapes && sql[j] == '\\')
            {
                j += 2;
            }
            else if (sql[j] != quote)
            {
                j++;
            }
            else if (j + 1 < sql.Length && sql[j + 1] == quote)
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

    private static bool At(string sql, int i, string text) => string.CompareOrdinal(sql, i, text, 0, text.Length) == 0;
}
