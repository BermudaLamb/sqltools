using SqlTools.SqlBreakdown.Lexing;
using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.Statements.SqlAnywhere;

/// <summary>
/// Reads SQL Anywhere's SQL, Watcom SQL and Transact-SQL alike, as tokens (#184): strings in single quotes, with
/// <c>''</c> for a quote; names in double quotes or in square brackets; <c>--</c>, <c>//</c> and <c>/* */</c>
/// comments; <c>@name</c> variables and <c>@@name</c> globals; <c>?</c> and <c>:name</c> host variables; and
/// operators. A word or an operator such as <c>||</c> keeps its text, in upper case. The core
/// <see cref="RegexLexer"/> does the reading (#328).
/// </summary>
internal static class SaText
{
    /// <summary>
    /// A quote in a string is written <c>''</c>, as in standard SQL: a backslash doesn't take the quote after it.
    /// </summary>
    internal const SqlTextRules Rules = SqlTextRules.None;

    /// <summary>SQL Anywhere's lexer.</summary>
    internal static readonly RegexLexer Lexer = new(new RegexLexerSpec
    {
        // Text that's never closed runs to the end, so it isn't read as code.
        Pattern = @"\G(?:(?<Space>\s+)"
            + @"|(?<Comment>--[^\r\n]*|//[^\r\n]*|/\*.*?(?:\*/|\z))"
            + @"|(?<Quoted>'(?:''|[^'])*(?:'|\z))"
            + @"|(?<QuotedName>""(?:""""|[^""])*(?:""|\z)|\[(?:\]\]|[^\]])*(?:\]|\z))"
            + @"|(?<Variable>@@?[\p{L}\d_$#@]*)"
            + @"|(?<Host>\?|:[\p{L}_][\w$#@]*)"
            + @"|(?<Number>0x[0-9a-f]*|\d+(?:\.\d*)?(?:e[+-]?\d+)?|\.\d+(?:e[+-]?\d+)?)"
            + @"|(?<Word>[\p{L}_#][\w$#@]*)"
            + @"|(?<Semicolon>;)|(?<Comma>,)|(?<Dot>\.)|(?<Open>\()|(?<Close>\))"
            + @"|(?<Other>\*=|=\*|<=|>=|<>|!=|!<|!>|\|\||.))",
        Rules = Rules,
        TextKinds = [RegexTokenKind.Word, RegexTokenKind.Other],
    });

    /// <summary>Every token of <paramref name="sql"/>, white space and comments included, so none of it is left out.</summary>
    internal static List<RegexToken> TokenizeAll(string sql) => Lexer.TokenizeAll(sql);

    /// <summary>The tokens of <paramref name="sql"/> that aren't white space or comments.</summary>
    internal static List<RegexToken> Tokenize(string sql) => Lexer.Tokenize(sql);

    /// <summary>Whether the token is code: not white space or a comment.</summary>
    internal static bool IsCode(RegexToken token) => RegexLexer.IsCode(token);

    /// <summary>Whether <paramref name="sql"/> has a comment that starts with <c>//</c>.</summary>
    internal static bool HasSlashComment(string sql)
        => TokenizeAll(sql).Exists(token => token.Kind == RegexTokenKind.Comment && sql.AsSpan(token.Start).StartsWith("//"));

    /// <summary>The index of the bracket that closes the one at <paramref name="open"/>, or -1 when it isn't closed.</summary>
    internal static int ClosingIndex(List<RegexToken> tokens, int open) => RegexLexer.ClosingIndex(tokens, open);

    /// <inheritdoc cref="RegexLexer.WithoutComments"/>
    internal static string WithoutComments(string sql, out string? comment) => Lexer.WithoutComments(sql, out comment);

    /// <inheritdoc cref="RegexLexer.Indent"/>
    internal static string Indent(string? text, string indent) => Lexer.Indent(text, indent);

    /// <summary>The token at <paramref name="k"/>, or none past either end.</summary>
    internal static RegexToken At(List<RegexToken> tokens, int k) => RegexLexer.At(tokens, k);
}
