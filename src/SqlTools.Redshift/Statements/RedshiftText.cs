using System.Text;
using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.Statements.Redshift;

/// <summary>What a <see cref="RedshiftToken"/> is. Those from Space to Other are also the names of the lexer's groups.</summary>
internal enum RedshiftTokenKind
{
    None,
    Space,
    Comment,
    Quoted,
    Label,
    Parameter,
    Number,
    Word,
    Semicolon,
    Comma,
    Dot,
    Open,
    Close,
    Other,

    /// <summary>A word after a dot, as in <c>t.end</c>: never a keyword.</summary>
    Name,
}

/// <summary>
/// A piece of Redshift SQL: what it is, where it starts and ends, and how many brackets it's inside. A bracket and the
/// one that closes it have the same depth. <c>Text</c> is a word in upper case, and empty for anything else.
/// </summary>
internal readonly record struct RedshiftToken(RedshiftTokenKind Kind, string Text, int Start, int End, int Depth)
{
    /// <summary>Whether this is the word <paramref name="word"/>, which must be upper case.</summary>
    internal bool Is(string word) => Kind == RedshiftTokenKind.Word && string.Equals(Text, word, StringComparison.Ordinal);

    /// <summary>Whether this is one of <paramref name="words"/>, which must be upper case.</summary>
    internal bool IsAny(params string[] words) => Kind == RedshiftTokenKind.Word && words.Contains(Text, StringComparer.Ordinal);
}

/// <summary>
/// Reads Redshift's text as tokens (#182): strings in single quotes, with <c>''</c> or <c>\'</c> for a quote and a
/// backslash escaping the character after it; names in double quotes; the <c>$$ ... $$</c> bodies of procedures;
/// <c>--</c> and <c>/* */</c> comments; <c>$1</c> parameters; and the <c>&lt;&lt;label&gt;&gt;</c> of a PL/pgSQL block.
/// </summary>
internal static class RedshiftText
{
    /// <summary>
    /// Redshift's names and comments are standard SQL's, but its strings are PostgreSQL 8's: a backslash escapes the
    /// character after it, as in <c>'it\'s'</c>.
    /// </summary>
    internal const SqlTextRules Rules = SqlTextRules.BackslashEscapes;

    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant;

    // Characters no text should hold, standing in for a string's line breaks while the text around it is indented.
    private const char LineFeedMark = '\uFDD0';
    private const char CarriageReturnMark = '\uFDD1';

    // Text that's never closed runs to the end, so it isn't read as code.
    private static readonly Regex Lexer = new(
        @"\G(?:(?<Space>\s+)"
        + @"|(?<Comment>--[^\r\n]*|/\*.*?\*/)"
        + @"|(?<Quoted>'(?:''|\\.|[^'\\])*(?:'|\\?\z)|""(?:""""|[^""])*(?:""|\z)|\$(?<tag>(?:[a-z_]\w*)?)\$.*?(?:\$\k<tag>\$|\z)|/\*.*\z)"
        + @"|(?<Label><<\s*[\p{L}_][\w$]*\s*>>)"
        + @"|(?<Parameter>\$\d+)"
        + @"|(?<Number>\d+(?:\.\d+)?(?:e[+-]?\d+)?)"
        + @"|(?<Word>[\p{L}_][\w$]*)"
        + @"|(?<Semicolon>;)|(?<Comma>,)|(?<Dot>\.)|(?<Open>[(\[])|(?<Close>[)\]])"
        + @"|(?<Other>::|<=|>=|<>|!=|\|\||.))",
        Options,
        RegexDefaults.MatchTimeout);

    private static readonly (RedshiftTokenKind Kind, string Name)[] Groups = Enum.GetValues<RedshiftTokenKind>()
        .Where(kind => kind is >= RedshiftTokenKind.Space and <= RedshiftTokenKind.Other)
        .Select(kind => (kind, kind.ToString()))
        .ToArray();

    /// <summary>Every token of <paramref name="sql"/>, white space and comments included, so none of it is left out.</summary>
    internal static List<RedshiftToken> TokenizeAll(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);
        var tokens = new List<RedshiftToken>();
        var previous = default(RedshiftToken);
        var depth = 0;
        var i = 0;
        while (i < sql.Length)
        {
            var token = TokenAt(sql, i);
            if (token.Kind == RedshiftTokenKind.Word && previous.Kind == RedshiftTokenKind.Dot)
            {
                token = token with { Kind = RedshiftTokenKind.Name };
            }

            if (token.Kind == RedshiftTokenKind.Close) depth = Math.Max(depth - 1, 0);
            tokens.Add(token with { Depth = depth });
            if (token.Kind == RedshiftTokenKind.Open) depth++;
            if (IsCode(token)) previous = token;
            i = token.End;
        }

        return tokens;
    }

    /// <summary>The tokens of <paramref name="sql"/> that aren't white space or comments.</summary>
    internal static List<RedshiftToken> Tokenize(string sql) => TokenizeAll(sql).FindAll(IsCode);

    /// <summary>The index of the bracket that closes the one at <paramref name="open"/>, or -1 when it isn't closed.</summary>
    internal static int ClosingIndex(List<RedshiftToken> tokens, int open)
        => tokens.FindIndex(open + 1, token => token.Kind == RedshiftTokenKind.Close && token.Depth == tokens[open].Depth);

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
                case RedshiftTokenKind.Space:
                    space = Joined(space, written);
                    break;
                case RedshiftTokenKind.Comment:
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
        foreach (var token in TokenizeAll(text).Where(token => token.Kind == RedshiftTokenKind.Quoted))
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
        if (last.Kind is RedshiftTokenKind.None or RedshiftTokenKind.Semicolon) return sql;

        return tokens[^1].Kind == RedshiftTokenKind.Comment ? $"{sql}{Environment.NewLine};" : $"{sql};";
    }

    /// <summary>
    /// The value of a string in single quotes, as written: its quotes taken off, each <c>''</c> one quote, and each
    /// backslash escape the character it stands for. Null when <paramref name="written"/> isn't one closed string.
    /// </summary>
    internal static string? StringValue(string written)
    {
        if (written.Length < 2 || written[0] != '\'') return null;

        var value = new StringBuilder();
        var i = 1;
        while (i < written.Length)
        {
            var c = written[i++];
            if (c == '\\' && i < written.Length)
            {
                value.Append(Unescaped(written, ref i));
            }
            else if (c != '\'')
            {
                value.Append(c);
            }
            else if (i < written.Length && written[i] == '\'')
            {
                value.Append('\'');
                i++;
            }
            else
            {
                return i == written.Length ? value.ToString() : null;
            }
        }

        return null;
    }

    /// <summary><paramref name="value"/> in single quotes, each quote in it doubled and each backslash escaped.</summary>
    internal static string Quoted(string value)
        => $"'{value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("'", "''", StringComparison.Ordinal)}'";

    /// <summary>Just past the end of the string, name or other token that starts at <paramref name="start"/>.</summary>
    internal static int TokenEnd(string sql, int start) => TokenAt(sql, start).End;

    /// <summary>The first word of <paramref name="sql"/>, in upper case; empty when it doesn't start with one.</summary>
    internal static string FirstWord(string sql) => Tokenize(sql) is [{ Kind: RedshiftTokenKind.Word } first, ..] ? first.Text : string.Empty;

    private static RedshiftToken TokenAt(string sql, int start)
    {
        var match = Lexer.Match(sql, start);
        var kind = Array.Find(Groups, group => match.Groups[group.Name].Success).Kind;
        var text = kind == RedshiftTokenKind.Word ? match.Value.ToUpperInvariant() : string.Empty;
        return new RedshiftToken(kind, text, start, start + match.Length, 0);
    }

    // What the backslash escape before position stands for: \b, \f, \n, \r and \t their control characters, up to three
    // octal digits the character with that code, and any other character itself. Moves position past the escape.
    private static char Unescaped(string written, ref int position)
    {
        var c = written[position++];
        if (!IsOctal(c))
        {
            return c switch { 'b' => '\b', 'f' => '\f', 'n' => '\n', 'r' => '\r', 't' => '\t', _ => c };
        }

        var code = c - '0';
        for (var digits = 1; digits < 3 && position < written.Length && IsOctal(written[position]); digits++)
        {
            code = (code * 8) + (written[position++] - '0');
        }

        return (char)code;
    }

    private static bool IsOctal(char c) => c is >= '0' and <= '7';

    private static bool IsCode(RedshiftToken token) => token.Kind is not (RedshiftTokenKind.Space or RedshiftTokenKind.Comment);

    // One line break with its indent when either has one; otherwise one space.
    private static string Joined(string before, string added)
    {
        var lineBreak = added.LastIndexOf('\n');
        if (lineBreak >= 0) return added[lineBreak..];
        return before.Length > 0 ? before : " ";
    }
}
