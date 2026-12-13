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
