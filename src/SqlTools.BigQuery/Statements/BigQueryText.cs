using System.Text;
using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.Statements.BigQuery;

/// <summary>What a <see cref="BigQueryToken"/> is. Those from Space to Close are also the names of the lexer's groups.</summary>
internal enum BigQueryTokenKind
{
    None,
    Space,
    Comment,
    Quoted,
    SystemVariable,
    Parameter,
    Number,
    Word,
    Pipe,
    Semicolon,
    Comma,
    Colon,
    Dot,
    Open,
    Close,

    /// <summary>A word after a dot, or a dashed name: never a keyword.</summary>
    Name,
    Other
}

/// <summary>
/// A piece of GoogleSQL: what it is, where it starts and ends, and how many brackets it's inside. A bracket and the
/// one that closes it have the same depth. <c>Text</c> is a word in upper case, and empty for anything else.
/// </summary>
internal readonly record struct BigQueryToken(BigQueryTokenKind Kind, string Text, int Start, int End, int Depth)
{
    /// <summary>Whether this is the word <paramref name="word"/>, which must be upper case.</summary>
    internal bool Is(string word) => Kind == BigQueryTokenKind.Word && string.Equals(Text, word, StringComparison.Ordinal);

    /// <summary>Whether this is one of <paramref name="words"/>, which must be upper case.</summary>
    internal bool IsAny(params string[] words) => Kind == BigQueryTokenKind.Word && words.Contains(Text, StringComparer.Ordinal);
}

/// <summary>
/// Reads GoogleSQL's text as tokens (#181): strings in one or three quotes of either sort with their r and b
/// prefixes, backtick names, <c>#</c>, <c>--</c> and <c>/* */</c> comments, parameters, and dashed project names.
/// </summary>
internal static class BigQueryText
{
    /// <summary>What GoogleSQL's strings, names and comments have beyond standard SQL.</summary>
    internal const SqlTextRules Rules = SqlTextRules.BackslashEscapes | SqlTextRules.HashComments | SqlTextRules.GoogleSql;

    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant;

    // A backslash always takes the next character with it, in raw strings too. Text that's never closed runs to the end.
    private const string QuotedText =
        "(?:r?b|br|r)?(?:\"\"\"(?:\\\\.|[^\\\\])*?(?:\"\"\"|\\\\?\\z)|'''(?:\\\\.|[^\\\\])*?(?:'''|\\\\?\\z)"
        + "|\"(?:\\\\.|[^\"\\\\])*(?:\"|\\\\?\\z)|'(?:\\\\.|[^'\\\\])*(?:'|\\\\?\\z))"
        + "|`(?:\\\\.|[^`\\\\])*(?:`|\\\\?\\z)";

    // Characters no text should hold, standing in for a string's line breaks while the text around it is indented.
    private const char LineFeedMark = '\uFDD0';
    private const char CarriageReturnMark = '\uFDD1';

    private static readonly Regex Lexer = new(
        @"\G(?:(?<Space>\s+)"
        + @"|(?<Comment>(?:#|--)[^\r\n]*|/\*.*?\*/)"
        // A comment that is never closed stays where it is: moved above the code, it would swallow it.
        + $"|(?<Quoted>{QuotedText}|/\\*.*\\z)"
        + @"|(?<SystemVariable>@@\w+(?:\.\w+)*)"
        + @"|(?<Parameter>@[a-z_]\w*|\?)"
        + @"|(?<Number>\d\w*)"
        + @"|(?<Word>[\p{L}_]\w*)"
        + @"|(?<Pipe>\|>)|(?<Semicolon>;)|(?<Comma>,)|(?<Colon>:)|(?<Dot>\.)|(?<Open>[(\[])|(?<Close>[)\]]))",
        Options,
        RegexDefaults.MatchTimeout);

    private static readonly (BigQueryTokenKind Kind, string Name)[] Groups = Enum.GetValues<BigQueryTokenKind>()
        .Where(kind => kind is >= BigQueryTokenKind.Space and <= BigQueryTokenKind.Close)
        .Select(kind => (kind, kind.ToString()))
        .ToArray();

    // my-project: the parts after the first may be keywords, as in data-set.
    private static readonly Regex DashedName = new(@"\G\w+(?:-\w+)+", Options, RegexDefaults.MatchTimeout);

    // Words that can come just before a minus, so END-t.x is END and then a sum, not a project's name.
    private static readonly HashSet<string> BeforeMinus = new(StringComparer.Ordinal)
    {
        "AND", "BETWEEN", "BY", "CASE", "DEFAULT", "DISTINCT", "ELSE", "END", "HAVING", "IF", "IN", "LIKE", "LIMIT",
        "NOT", "OFFSET", "ON", "OR", "QUALIFY", "RETURN", "SELECT", "THEN", "UNTIL", "WHEN", "WHERE", "WHILE",
    };

    /// <summary>The token at <paramref name="start"/>, before its place among the others is known.</summary>
    internal static BigQueryToken TokenAt(string sql, int start)
    {
        var match = Lexer.Match(sql, start);
        if (!match.Success) return new BigQueryToken(BigQueryTokenKind.Other, string.Empty, start, start + 1, 0);

        var kind = Array.Find(Groups, group => match.Groups[group.Name].Success).Kind;
        var text = kind == BigQueryTokenKind.Word ? match.Value.ToUpperInvariant() : string.Empty;
        return new BigQueryToken(kind, text, start, start + match.Length, 0);
    }

    /// <summary>Every token of <paramref name="sql"/>, white space and comments included, so none of it is left out.</summary>
    internal static List<BigQueryToken> TokenizeAll(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);
        var tokens = new List<BigQueryToken>();
        var previous = default(BigQueryToken);
        var depth = 0;
        var i = 0;
        while (i < sql.Length)
        {
            var token = AsName(sql, TokenAt(sql, i), previous);
            if (token.Kind == BigQueryTokenKind.Close) depth = Math.Max(depth - 1, 0);
            tokens.Add(token with { Depth = depth });
            if (token.Kind == BigQueryTokenKind.Open) depth++;
            if (IsCode(token)) previous = token;
            i = token.End;
        }

        return tokens;
    }

    /// <summary>The tokens of <paramref name="sql"/> that aren't white space or comments.</summary>
    internal static List<BigQueryToken> Tokenize(string sql) => TokenizeAll(sql).FindAll(IsCode);

    /// <summary>The index of the bracket that closes the one at <paramref name="open"/>, or -1 when it isn't closed.</summary>
    internal static int ClosingIndex(List<BigQueryToken> tokens, int open)
        => tokens.FindIndex(open + 1, token => token.Kind == BigQueryTokenKind.Close && token.Depth == tokens[open].Depth);

    /// <summary>
    /// <paramref name="sql"/> without its comments, each run of white space one space or one line break. A line keeps
    /// its indent, and strings stay as they are. The comments are joined in <paramref name="comment"/>, or it's null.
    /// </summary>
    internal static string WithoutComments(string sql, out string? comment)
    {
        var text = new StringBuilder();
        var comments = new StringBuilder();
        var separator = string.Empty;
        var space = string.Empty;
        foreach (var token in TokenizeAll(sql))
        {
            var written = sql[token.Start..token.End];
            switch (token.Kind)
            {
                case BigQueryTokenKind.Space:
                    space = Joined(space, written);
                    break;
                case BigQueryTokenKind.Comment:
                    // One that runs to the end of its line needs a line break before the next.
                    comments.Append(separator).Append(written);
                    separator = written.StartsWith("/*", StringComparison.Ordinal) ? " " : "\n";
                    space = Joined(space, " ");
                    break;
                default:
                    if (text.Length > 0) text.Append(space);
                    text.Append(written);
                    space = string.Empty;
                    break;
            }
        }

        comment = comments.Length > 0 ? comments.ToString() : null;
        return text.ToString();
    }

    /// <summary>
    /// <paramref name="text"/> with each line indented, except the lines inside a string: those are part of its value.
    /// </summary>
    internal static string Indent(string? text, string indent)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;

        var marked = new StringBuilder(text);
        foreach (var token in TokenizeAll(text).Where(token => token.Kind == BigQueryTokenKind.Quoted))
        {
            marked.Replace('\n', LineFeedMark, token.Start, token.End - token.Start);
            marked.Replace('\r', CarriageReturnMark, token.Start, token.End - token.Start);
        }

        return SqlUtils.IndentBlock(marked.ToString(), indent, Rules).Replace(LineFeedMark, '\n').Replace(CarriageReturnMark, '\r');
    }

    /// <summary>
    /// <paramref name="sql"/> with a semicolon at its end, on a line of its own after a comment that runs to the end
    /// of its line. Text with nothing but comments gets none.
    /// </summary>
    internal static string Terminated(string sql)
    {
        var tokens = TokenizeAll(sql);
        var last = tokens.FindLast(IsCode);
        if (last.Kind is BigQueryTokenKind.None or BigQueryTokenKind.Semicolon) return sql;

        return tokens[^1].Kind == BigQueryTokenKind.Comment ? $"{sql}{Environment.NewLine};" : $"{sql};";
    }

    private static bool IsCode(BigQueryToken token) => token.Kind is not (BigQueryTokenKind.Space or BigQueryTokenKind.Comment);

    // One line break with its indent when either has one; otherwise one space.
    private static string Joined(string before, string added)
    {
        var lineBreak = added.LastIndexOf('\n');
        if (lineBreak >= 0) return added[lineBreak..];
        return before.Length > 0 ? before : " ";
    }

    // The word as a name when it can't be a keyword: after a dot, or the first part of a dashed name.
    private static BigQueryToken AsName(string sql, BigQueryToken token, BigQueryToken previous)
    {
        if (token.Kind != BigQueryTokenKind.Word) return token;
        if (previous.Kind == BigQueryTokenKind.Dot) return token with { Kind = BigQueryTokenKind.Name };
        if (token.End == sql.Length || sql[token.End] != '-' || BeforeMinus.Contains(token.Text)) return token;

        var dashed = DashedName.Match(sql, token.Start);
        var end = token.Start + dashed.Length;
        var isName = dashed.Success
            && ((end < sql.Length && sql[end] == '.')
                || previous.IsAny("FROM", "JOIN", "INTO", "INSERT", "UPDATE", "DELETE", "TABLE", "USING"));
        return isName ? token with { Kind = BigQueryTokenKind.Name, End = end } : token;
    }
}
