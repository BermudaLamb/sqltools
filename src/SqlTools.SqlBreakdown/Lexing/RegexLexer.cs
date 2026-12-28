using System.Text;
using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.SqlBreakdown.Lexing;

/// <summary>
/// What a dialect's <see cref="RegexLexer"/> reads (#328): its pattern, whose named groups are
/// <see cref="RegexTokenKind"/> names; the rules its strings and comments follow when text is indented; and the kinds
/// whose tokens keep their text, in upper case.
/// </summary>
internal sealed class RegexLexerSpec
{
    /// <summary>
    /// One token at the start, from <c>\G</c>. Each alternative is a group named after its <see cref="RegexTokenKind"/>,
    /// and something should match at every place, as a last <c>(?&lt;Other&gt;.)</c> does.
    /// </summary>
    public required string Pattern { get; init; }

    /// <summary>What the dialect's strings and comments have beyond standard SQL, for indenting.</summary>
    public SqlTextRules Rules { get; init; }

    /// <summary>The kinds whose <see cref="RegexToken.Text"/> is the token in upper case: words, and others if asked.</summary>
    public IReadOnlyCollection<RegexTokenKind> TextKinds { get; init; } = [RegexTokenKind.Word];
}

/// <summary>
/// Reads a dialect's SQL as <see cref="RegexToken"/>s with a regular expression (#328): one token at a time, each word
/// after a dot a <see cref="RegexTokenKind.Member"/>, and each token knowing how many brackets it's inside. What a
/// dialect has of its own is in its <see cref="RegexLexerSpec"/>.
/// </summary>
internal sealed class RegexLexer
{
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant;

    // Characters no text should hold, standing in for a string's line breaks while the text around it is indented.
    private const char LineFeedMark = '\uFDD0';
    private const char CarriageReturnMark = '\uFDD1';

    private readonly Regex _lexer;
    private readonly (RegexTokenKind Kind, string Name)[] _groups;
    private readonly HashSet<RegexTokenKind> _textKinds;

    /// <summary>A lexer for the dialect that <paramref name="spec"/> describes.</summary>
    internal RegexLexer(RegexLexerSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        _lexer = new Regex(spec.Pattern, Options, RegexDefaults.MatchTimeout);
        _groups = Enum.GetValues<RegexTokenKind>()
            .Where(kind => _lexer.GroupNumberFromName(kind.ToString()) >= 0)
            .Select(kind => (kind, kind.ToString()))
            .ToArray();
        _textKinds = [.. spec.TextKinds];
        Rules = spec.Rules;
    }

    /// <summary>What the dialect's strings and comments have beyond standard SQL.</summary>
    internal SqlTextRules Rules { get; }

    /// <summary>Every token of <paramref name="sql"/>, white space and comments included, so none of it is left out.</summary>
    internal List<RegexToken> TokenizeAll(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);
        var tokens = new List<RegexToken>();
        var previous = default(RegexToken);
        var depth = 0;
        var i = 0;
        while (i < sql.Length)
        {
            var token = TokenAt(sql, i);
            if (token.Kind == RegexTokenKind.Word && previous.Kind == RegexTokenKind.Dot)
            {
                token = token with { Kind = RegexTokenKind.Member };
            }

            if (token.Kind == RegexTokenKind.Close) depth = Math.Max(depth - 1, 0);
            tokens.Add(token with { Depth = depth });
            if (token.Kind == RegexTokenKind.Open) depth++;
            if (IsCode(token)) previous = token;
            i = token.End;
        }

        return tokens;
    }

    /// <summary>The tokens of <paramref name="sql"/> that aren't white space or comments.</summary>
    internal List<RegexToken> Tokenize(string sql) => TokenizeAll(sql).FindAll(IsCode);

    /// <summary>Whether the token is code: not white space or a comment.</summary>
    internal static bool IsCode(RegexToken token) => token.Kind is not (RegexTokenKind.Space or RegexTokenKind.Comment);

    /// <summary>The index of the bracket that closes the one at <paramref name="open"/>, or -1 when it isn't closed.</summary>
    internal static int ClosingIndex(List<RegexToken> tokens, int open)
        => tokens.FindIndex(open + 1, token => token.Kind == RegexTokenKind.Close && token.Depth == tokens[open].Depth);

    /// <summary>The token at <paramref name="k"/>, or none past either end.</summary>
    internal static RegexToken At(List<RegexToken> tokens, int k) => k >= 0 && k < tokens.Count ? tokens[k] : default;

    /// <summary>The first word of <paramref name="sql"/>, in upper case; empty when it doesn't start with one.</summary>
    internal string FirstWord(string sql) => Tokenize(sql) is [{ Kind: RegexTokenKind.Word } first, ..] ? first.Text : string.Empty;

    /// <summary>
    /// <paramref name="sql"/> without its comments, each run of white space one space or one line break. A line keeps
    /// its indent, and strings stay as they are. The comments are joined in <paramref name="comment"/>, or it's null.
    /// </summary>
    internal string WithoutComments(string sql, out string? comment)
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
                case RegexTokenKind.Space:
                    space = Joined(space, written);
                    break;
                case RegexTokenKind.Comment:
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
    internal string Indent(string? text, string indent)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;

        var marked = new StringBuilder(text);
        foreach (var token in TokenizeAll(text).Where(token => token.Kind is RegexTokenKind.Quoted or RegexTokenKind.QuotedName))
        {
            marked.Replace('\n', LineFeedMark, token.Start, token.End - token.Start);
            marked.Replace('\r', CarriageReturnMark, token.Start, token.End - token.Start);
        }

        return SqlUtils.IndentBlock(marked.ToString(), indent, Rules).Replace(LineFeedMark, '\n').Replace(CarriageReturnMark, '\r');
    }

    private RegexToken TokenAt(string sql, int start)
    {
        var match = _lexer.Match(sql, start);
        if (!match.Success) return new RegexToken(RegexTokenKind.Other, string.Empty, start, start + 1, 0);

        var kind = Array.Find(_groups, group => match.Groups[group.Name].Success).Kind;
        var text = _textKinds.Contains(kind) ? match.Value.ToUpperInvariant() : string.Empty;
        return new RegexToken(kind, text, start, start + match.Length, 0);
    }

    // One line break with its indent when either has one; otherwise one space.
    private static string Joined(string before, string added)
    {
        var lineBreak = added.LastIndexOf('\n');
        if (lineBreak >= 0) return added[lineBreak..];
        return before.Length > 0 ? before : " ";
    }
}
