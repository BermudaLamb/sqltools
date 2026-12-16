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
    private const string PrefixedStrings =
        @"(?<![\w$])e'(?:[^'\\]|\\.)*(?:'|\\?\z)"
        + @"|(?<![\w$])n?q'(?:\[.*?\]|\(.*?\)|\{.*?\}|<.*?>|(?<mark>[^\s\[({<]).*?\k<mark>)'"
        + @"|(?<![\w$])(?<tag>\$(?:[a-z_]\w*)?\$).*?\k<tag>";

    private const string PlainStrings = @"'[^']*(?:'|\z)|""[^""]*(?:""|\z)";

    private const string StringsWithEscapes = @"'(?:[^'\\]|\\.)*(?:'|\\?\z)|""(?:[^""\\]|\\.)*(?:""|\\?\z)";

    // Names in backticks, and in brackets on one line. A bracket with a quote right after it is an array: ARRAY['a'].
    private const string QuotedNames = @"|`[^`]*(?:`|\z)|\[(?!\s*['""])[^\]\r\n]*\]";

    // One for each combination of the rules, which is its index.
    private static readonly Regex[] Patterns = Enumerable.Range(0, 4).Select(rules => PatternFor((SqlTextRules)rules)).ToArray();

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
        var strings = rules.HasFlag(SqlTextRules.BackslashEscapes) ? StringsWithEscapes : PlainStrings;
        return new Regex(
            $@"(?<line>{line}[^\r\n]*)|{BlockComment}|{PrefixedStrings}|{strings}{QuotedNames}", Options, RegexDefaults.MatchTimeout);
    }
}
