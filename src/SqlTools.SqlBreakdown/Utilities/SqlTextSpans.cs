using System.Text.RegularExpressions;

namespace SqlTools.SqlBreakdown.Utilities;

/// <summary>A string, quoted name or comment in a piece of SQL, from <c>Start</c> up to <c>End</c>.</summary>
internal readonly record struct SqlTextSpan(bool IsComment, bool IsLineComment, int Start, int End);

/// <summary>Finds the strings, quoted names and comments in a piece of SQL (#230).</summary>
internal static class SqlTextSpans
{
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant;

    private const string BlockComment = @"(?<block>/\*.*?(?:\*/|\z))";

    // PostgreSQL's E'...' and $tag$...$tag$, and Oracle's q'[...]'. No other dialect has them, so they need no rule.
    internal const string PrefixedStrings =
        @"(?<![\w$])e'(?:[^'\\]|\\.|'')*(?:'|\\?\z)"
        + @"|(?<![\w$])n?q'(?:\[.*?\]|\(.*?\)|\{.*?\}|<.*?>|(?<mark>[^\s\[({<]).*?\k<mark>)'"
        + @"|(?<![\w$])(?<tag>\$(?:[a-z_]\w*)?\$).*?\k<tag>";

    // GoogleSQL's. A backslash takes the next character with it in raw strings too.
    private const string GoogleSqlStrings =
        @"(?<![\w$])(?:r?b|br|r)?(?:""""""(?:\\.|[^\\])*?(?:""""""|\\?\z)|'''(?:\\.|[^\\])*?(?:'''|\\?\z)"
        + @"|""(?:\\.|[^""\\])*(?:""|\\?\z)|'(?:\\.|[^'\\])*(?:'|\\?\z))";

    private const string PlainStrings = @"'[^']*(?:'|\z)|""[^""]*(?:""|\z)";

    private const string StringsWithEscapes = @"'(?:[^'\\]|\\.)*(?:'|\\?\z)|""(?:[^""\\]|\\.)*(?:""|\\?\z)";

    // Names in backticks, and in brackets on one line. A bracket with a quote right after it is an array: ARRAY['a'].
    private const string QuotedNames = @"|`[^`]*(?:`|\z)|\[(?!\s*['""])[^\]\r\n]*\]";

    // One for each combination of the rules, which is its index.
    private static readonly Regex[] Patterns = Enumerable.Range(0, 8).Select(rules => PatternFor((SqlTextRules)rules)).ToArray();

    private static readonly Regex PrefixedStringHere = new($@"\G(?:{PrefixedStrings})", Options, RegexDefaults.MatchTimeout);

    // A name with dashes has a dot after it: my-project.sales.orders.
    private static readonly Regex GoogleSqlTextHere = new(
        $@"\G(?:{GoogleSqlStrings}|(?<![\w$])[a-z_]\w*(?:-\w+)+(?=\.))", Options, RegexDefaults.MatchTimeout);

    /// <summary>
    /// The end of the string at <paramref name="start"/> when it has a form that only some dialects have, such as
    /// <c>E'…'</c>, <c>$$…$$</c> or <c>q'[…]'</c>, or of a GoogleSQL string or name with dashes when
    /// <paramref name="rules"/> has those; -1 for anything else.
    /// </summary>
    internal static int EndOfDialectText(string sql, int start, SqlTextRules rules)
    {
        var match = rules.HasFlag(SqlTextRules.GoogleSql) ? GoogleSqlTextHere.Match(sql, start) : PrefixedStringHere.Match(sql, start);
        return match.Success ? start + match.Length : -1;
    }

    /// <summary>
    /// The end of the <c>E'…'</c>, <c>$$…$$</c>, <c>$tag$…$tag$</c> or <c>q'[…]'</c> that starts at
    /// <paramref name="start"/> (#234); -1 for anything else. An apostrophe inside one isn't the start of a string.
    /// </summary>
    internal static int EndOfPrefixedString(string sql, int start)
        => sql[start] is '$' or 'e' or 'E' or 'q' or 'Q' or 'n' or 'N' ? EndOfDialectText(sql, start, SqlTextRules.None) : -1;

    /// <summary>
    /// Just past the closing quote of the <c>'…'</c> or <c>"…"</c> that starts at <paramref name="start"/>; the end of
    /// <paramref name="sql"/> when it isn't closed. With <see cref="SqlTextRules.BackslashEscapes"/>, a backslash takes
    /// the next character with it, so <c>'it\'s'</c> and <c>'C:\\'</c> are whole strings; without it a backslash is
    /// text, as in <c>'C:\'</c> (#271).
    /// </summary>
    internal static int EndOfQuoted(string sql, int start, SqlTextRules rules)
    {
        var quote = sql[start];
        var escapes = rules.HasFlag(SqlTextRules.BackslashEscapes);
        for (var i = start + 1; i < sql.Length; i++)
        {
            if (escapes && sql[i] == '\\')
            {
                i++;
            }
            else if (sql[i] == quote)
            {
                return i + 1;
            }
        }

        return sql.Length;
    }

    internal static IEnumerable<SqlTextSpan> Find(string sql, SqlTextRules rules)
        => Patterns[(int)rules].Matches(sql).Select(match =>
        {
            var isLine = match.Groups["line"].Success;
            return new SqlTextSpan(isLine || match.Groups["block"].Success, isLine, match.Index, match.Index + match.Length);
        });

    /// <summary>Whether <paramref name="sql"/> ends inside a comment that runs to the end of its line.</summary>
    internal static bool EndsInLineComment(string sql, SqlTextRules rules)
        => Find(sql, rules).LastOrDefault() is { IsLineComment: true } last && last.End == sql.Length;

    private static Regex PatternFor(SqlTextRules rules)
    {
        var line = rules.HasFlag(SqlTextRules.HashComments) ? "(?:--|#)" : "--";
        var plain = rules.HasFlag(SqlTextRules.BackslashEscapes) ? StringsWithEscapes : PlainStrings;
        var strings = rules.HasFlag(SqlTextRules.GoogleSql) ? GoogleSqlStrings : $"{PrefixedStrings}|{plain}";
        return new Regex(
            $@"(?<line>{line}[^\r\n]*)|{BlockComment}|{strings}{QuotedNames}", Options, RegexDefaults.MatchTimeout);
    }
}
