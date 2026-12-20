namespace SqlTools.SqlBreakdown.Utilities;

/// <summary>
/// Finds keywords at the top level of a SQL statement: outside parentheses, quoted text,
/// bracketed names and comments. A statement's own FROM or WHERE is at the top level; the ones
/// in a subquery are not (#142).
/// </summary>
public static class TopLevelSql
{
    /// <summary>
    /// The index of the first top-level occurrence of <paramref name="keyword"/> at or after
    /// <paramref name="start"/>, as a whole word and ignoring case; -1 when there is none.
    /// </summary>
    /// <param name="sql">The SQL to search.</param>
    /// <param name="keyword">The keyword, such as <c>FROM</c>.</param>
    /// <param name="start">Where to start. It must itself be at the top level, such as just after another keyword.</param>
    /// <returns>The keyword's index, or -1.</returns>
    public static int IndexOfKeyword(string sql, string keyword, int start = 0)
    {
        ArgumentNullException.ThrowIfNull(sql);
        ArgumentException.ThrowIfNullOrEmpty(keyword);

        int depth = 0;
        int i = Math.Max(start, 0);
        while (i < sql.Length)
        {
            int skipped = SkipQuotedOrComment(sql, i);
            if (skipped > i)
            {
                i = skipped;
                continue;
            }

            char c = sql[i];
            if (c == '(')
            {
                depth++;
            }
            else if (c == ')')
            {
                depth = Math.Max(depth - 1, 0);
            }
            else if (depth == 0 && IsKeywordAt(sql, i, keyword))
            {
                return i;
            }

            i++;
        }

        return -1;
    }

    /// <summary>
    /// Splits <paramref name="sql"/> at each top-level <paramref name="separator"/>, so a separator in
    /// parentheses, quoted text, a bracketed name or a comment stays in its part. Each part is trimmed,
    /// and empty text gives no parts.
    /// </summary>
    /// <param name="sql">The SQL to split, such as a procedure's argument list.</param>
    /// <param name="separator">The separator, such as a comma.</param>
    /// <returns>The trimmed parts.</returns>
    public static List<string> Split(string sql, char separator)
    {
        ArgumentNullException.ThrowIfNull(sql);

        var parts = new List<string>();
        if (string.IsNullOrWhiteSpace(sql))
        {
            return parts;
        }

        int depth = 0;
        int partStart = 0;
        int i = 0;
        while (i < sql.Length)
        {
            int skipped = SkipQuotedOrComment(sql, i);
            if (skipped > i)
            {
                i = skipped;
                continue;
            }

            char c = sql[i];
            if (c == '(')
            {
                depth++;
            }
            else if (c == ')')
            {
                depth = Math.Max(depth - 1, 0);
            }
            else if (c == separator && depth == 0)
            {
                parts.Add(sql[partStart..i].Trim());
                partStart = i + 1;
            }

            i++;
        }

        parts.Add(sql[partStart..].Trim());
        return parts;
    }

    /// <summary>
    /// Splits a script at each top-level <c>;</c>, so one in a string, a quoted name, a comment or parentheses ends no
    /// statement (#239). Strings and comments are read by <paramref name="rules"/>, so PostgreSQL's <c>$$…$$</c> and
    /// <c>E'…'</c> are strings too. Each statement is trimmed, without its <c>;</c>, and empty ones are left out.
    /// </summary>
    /// <param name="script">The script.</param>
    /// <param name="rules">What the dialect's strings and comments have beyond standard SQL.</param>
    /// <returns>The statements, in order.</returns>
    internal static List<string> SplitStatements(string script, SqlTextRules rules = SqlTextRules.None)
    {
        ArgumentNullException.ThrowIfNull(script);

        // The code has the same positions as the script, with its strings, quoted names and comments blanked out.
        var code = SqlUtils.CodeOnly(script, rules);
        var statements = new List<string>();
        int depth = 0;
        int start = 0;
        for (int i = 0; i < code.Length; i++)
        {
            switch (code[i])
            {
                case '(':
                    depth++;
                    break;
                case ')':
                    depth = Math.Max(depth - 1, 0);
                    break;
                case ';' when depth == 0:
                    AddStatement(statements, script[start..i]);
                    start = i + 1;
                    break;
            }
        }

        AddStatement(statements, script[start..]);
        return statements;
    }

    private static void AddStatement(List<string> statements, string statement)
    {
        var trimmed = statement.Trim();
        if (trimmed.Length > 0) statements.Add(trimmed);
    }

    /// <summary>
    /// <paramref name="sql"/> without a trailing <c>;</c> (or several) and the white space around it.
    /// </summary>
    /// <param name="sql">The SQL statement.</param>
    /// <returns>The statement without its final semicolons.</returns>
    public static string TrimTrailingSemicolons(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);
        return sql.TrimEnd().TrimEnd(';', ' ', '\t', '\r', '\n');
    }

    /// <summary>
    /// When a quoted string, bracketed name or comment starts at <paramref name="i"/>, the index just
    /// after it; otherwise <paramref name="i"/>.
    /// </summary>
    private static int SkipQuotedOrComment(string sql, int i)
    {
        // #234: $$...$$ and q'[...]', where an apostrophe is text.
        var prefixedEnd = SqlTextSpans.EndOfPrefixedString(sql, i);
        if (prefixedEnd > i) return prefixedEnd;

        char c = sql[i];
        char next = i + 1 < sql.Length ? sql[i + 1] : '\0';
        return c switch
        {
            '\'' or '"' => SkipDelimited(sql, i, c),
            '[' => SkipDelimited(sql, i, ']'),
            '-' when next == '-' => EndOf(sql, sql.IndexOf('\n', i), 1),
            '/' when next == '*' => EndOf(sql, sql.IndexOf("*/", i + 2, StringComparison.Ordinal), 2),
            _ => i,
        };
    }

    /// <summary>The index after text that ends with <paramref name="close"/>, where a doubled close is an escaped one.</summary>
    private static int SkipDelimited(string sql, int open, char close)
    {
        int j = open + 1;
        while (j < sql.Length)
        {
            if (sql[j] != close)
            {
                j++;
            }
            else if (j + 1 < sql.Length && sql[j + 1] == close)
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

    private static int EndOf(string sql, int found, int length) => found < 0 ? sql.Length : found + length;

    private static bool IsKeywordAt(string sql, int i, string keyword)
    {
        int end = i + keyword.Length;
        return end <= sql.Length
            && string.Compare(sql, i, keyword, 0, keyword.Length, StringComparison.OrdinalIgnoreCase) == 0
            && (i == 0 || !IsWordChar(sql[i - 1]))
            && (end == sql.Length || !IsWordChar(sql[end]));
    }

    private static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c is '_' or '@' or '#' or '$';
}
