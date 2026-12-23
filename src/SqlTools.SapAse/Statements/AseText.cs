using System.Text;
using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.Statements.SapAse;

/// <summary>What an <see cref="AseToken"/> is. Those from Space to Other are also the names of the lexer's groups.</summary>
internal enum AseTokenKind
{
    None,
    Space,
    Comment,
    Quoted,
    QuotedName,
    Variable,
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
/// A piece of SAP ASE SQL: what it is, where it starts and ends, and how many brackets it's inside. A bracket and the
/// one that closes it have the same depth. <c>Text</c> is a word in upper case, or an operator such as <c>*=</c>, and
/// empty for anything else.
/// </summary>
internal readonly record struct AseToken(AseTokenKind Kind, string Text, int Start, int End, int Depth)
{
    /// <summary>Whether this is the word <paramref name="word"/>, which must be upper case.</summary>
    internal bool Is(string word) => Kind == AseTokenKind.Word && string.Equals(Text, word, StringComparison.Ordinal);

    /// <summary>Whether this is one of <paramref name="words"/>, which must be upper case.</summary>
    internal bool IsAny(params string[] words) => Kind == AseTokenKind.Word && words.Contains(Text, StringComparer.Ordinal);
}

/// <summary>
/// Reads SAP ASE's Transact-SQL as tokens (#183): strings in single quotes, with <c>''</c> for a quote; names in
/// double quotes or in square brackets; <c>--</c> and <c>/* */</c> comments; <c>@name</c> variables and
/// <c>@@name</c> globals; <c>#temp</c> tables, which are words; and operators, the old outer joins <c>*=</c> and
/// <c>=*</c> among them.
/// </summary>
/// <remarks>
/// A double-quoted text is a name, as it is with <c>set quoted_identifier on</c>; with it off ASE reads it as a
/// string. Either way it's quoted text, so nothing in it is read as code.
/// </remarks>
internal static class AseText
{
    /// <summary>ASE's strings and comments are standard SQL's: a backslash in a string is a backslash.</summary>
    internal const SqlTextRules Rules = SqlTextRules.None;

    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant;

    // Characters no text should hold, standing in for a string's line breaks while the text around it is indented.
    private const char LineFeedMark = '\uFDD0';
    private const char CarriageReturnMark = '\uFDD1';

    // Text that's never closed runs to the end, so it isn't read as code.
    private static readonly Regex Lexer = new(
        @"\G(?:(?<Space>\s+)"
        + @"|(?<Comment>--[^\r\n]*|/\*.*?(?:\*/|\z))"
        + @"|(?<Quoted>'(?:''|[^'])*(?:'|\z))"
        + @"|(?<QuotedName>""(?:""""|[^""])*(?:""|\z)|\[(?:\]\]|[^\]])*(?:\]|\z))"
        + @"|(?<Variable>@@?[\p{L}\d_$#@]*)"
        + @"|(?<Number>0x[0-9a-f]*|\d+(?:\.\d*)?(?:e[+-]?\d+)?|\.\d+(?:e[+-]?\d+)?)"
        + @"|(?<Word>[\p{L}_#][\w$#@]*)"
        + @"|(?<Semicolon>;)|(?<Comma>,)|(?<Dot>\.)|(?<Open>\()|(?<Close>\))"
        + @"|(?<Other>\*=|=\*|<=|>=|<>|!=|!<|!>|\|\||.))",
        Options,
        RegexDefaults.MatchTimeout);

    private static readonly (AseTokenKind Kind, string Name)[] Groups = Enum.GetValues<AseTokenKind>()
        .Where(kind => kind is >= AseTokenKind.Space and <= AseTokenKind.Other)
        .Select(kind => (kind, kind.ToString()))
        .ToArray();

    /// <summary>Every token of <paramref name="sql"/>, white space and comments included, so none of it is left out.</summary>
    internal static List<AseToken> TokenizeAll(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);
        var tokens = new List<AseToken>();
        var previous = default(AseToken);
        var depth = 0;
        var i = 0;
        while (i < sql.Length)
        {
            var token = TokenAt(sql, i);
            if (token.Kind == AseTokenKind.Word && previous.Kind == AseTokenKind.Dot)
            {
                token = token with { Kind = AseTokenKind.Member };
            }

            if (token.Kind == AseTokenKind.Close) depth = Math.Max(depth - 1, 0);
            tokens.Add(token with { Depth = depth });
            if (token.Kind == AseTokenKind.Open) depth++;
            if (IsCode(token)) previous = token;
            i = token.End;
        }

        return tokens;
    }

    /// <summary>The tokens of <paramref name="sql"/> that aren't white space or comments.</summary>
    internal static List<AseToken> Tokenize(string sql) => TokenizeAll(sql).FindAll(IsCode);

    /// <summary>Whether the token is code: not white space or a comment.</summary>
    internal static bool IsCode(AseToken token) => token.Kind is not (AseTokenKind.Space or AseTokenKind.Comment);

    /// <summary>The index of the bracket that closes the one at <paramref name="open"/>, or -1 when it isn't closed.</summary>
    internal static int ClosingIndex(List<AseToken> tokens, int open)
        => tokens.FindIndex(open + 1, token => token.Kind == AseTokenKind.Close && token.Depth == tokens[open].Depth);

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
                case AseTokenKind.Space:
                    space = Joined(space, written);
                    break;
                case AseTokenKind.Comment:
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
    /// <paramref name="text"/> with each line indented, except the lines inside a string or a quoted name: those are
    /// part of its value.
    /// </summary>
    internal static string Indent(string? text, string indent)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;

        var marked = new StringBuilder(text);
        foreach (var token in TokenizeAll(text).Where(token => token.Kind is AseTokenKind.Quoted or AseTokenKind.QuotedName))
        {
            marked.Replace('\n', LineFeedMark, token.Start, token.End - token.Start);
            marked.Replace('\r', CarriageReturnMark, token.Start, token.End - token.Start);
        }

        return SqlUtils.IndentBlock(marked.ToString(), indent, Rules).Replace(LineFeedMark, '\n').Replace(CarriageReturnMark, '\r');
    }

    /// <summary>The first word of <paramref name="sql"/>, in upper case; empty when it doesn't start with one.</summary>
    internal static string FirstWord(string sql) => Tokenize(sql) is [{ Kind: AseTokenKind.Word } first, ..] ? first.Text : string.Empty;

    private static AseToken TokenAt(string sql, int start)
    {
        var match = Lexer.Match(sql, start);
        var kind = Array.Find(Groups, group => match.Groups[group.Name].Success).Kind;
        var text = kind is AseTokenKind.Word or AseTokenKind.Other ? match.Value.ToUpperInvariant() : string.Empty;
        return new AseToken(kind, text, start, start + match.Length, 0);
    }

    // One line break with its indent when either has one; otherwise one space.
    private static string Joined(string before, string added)
    {
        var lineBreak = added.LastIndexOf('\n');
        if (lineBreak >= 0) return added[lineBreak..];
        return before.Length > 0 ? before : " ";
    }
}
