using SqlTools.SqlBreakdown.Lexing;
using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.Statements.SapAse;

/// <summary>
/// Reads SAP ASE's Transact-SQL as tokens (#183): strings in single quotes, with <c>''</c> for a quote; names in
/// double quotes or in square brackets; <c>--</c> and <c>/* */</c> comments; <c>@name</c> variables and
/// <c>@@name</c> globals; <c>#temp</c> tables, which are words; and operators, the old outer joins <c>*=</c> and
/// <c>=*</c> among them. A word or an operator keeps its text, in upper case. The core <see cref="RegexLexer"/> does
/// the reading (#328).
/// </summary>
/// <remarks>
/// A double-quoted text is a name, as it is with <c>set quoted_identifier on</c>; with it off ASE reads it as a
/// string. Either way it's quoted text, so nothing in it is read as code.
/// </remarks>
internal static class AseText
{
    /// <summary>ASE's strings and comments are standard SQL's: a backslash in a string is a backslash.</summary>
    internal const SqlTextRules Rules = SqlTextRules.None;

    /// <summary>SAP ASE's lexer.</summary>
    internal static readonly RegexLexer Lexer = new(new RegexLexerSpec
    {
        // Text that's never closed runs to the end, so it isn't read as code.
        Pattern = @"\G(?:(?<Space>\s+)"
            + @"|(?<Comment>--[^\r\n]*|/\*.*?(?:\*/|\z))"
            + @"|(?<Quoted>'(?:''|[^'])*(?:'|\z))"
            + @"|(?<QuotedName>""(?:""""|[^""])*(?:""|\z)|\[(?:\]\]|[^\]])*(?:\]|\z))"
            + @"|(?<Variable>@@?[\p{L}\d_$#@]*)"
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

    /// <summary>The index of the bracket that closes the one at <paramref name="open"/>, or -1 when it isn't closed.</summary>
    internal static int ClosingIndex(List<RegexToken> tokens, int open) => RegexLexer.ClosingIndex(tokens, open);

    /// <inheritdoc cref="RegexLexer.WithoutComments"/>
    internal static string WithoutComments(string sql, out string? comment) => Lexer.WithoutComments(sql, out comment);

    /// <inheritdoc cref="RegexLexer.Indent"/>
    internal static string Indent(string? text, string indent) => Lexer.Indent(text, indent);

    /// <summary>The first word of <paramref name="sql"/>, in upper case; empty when it doesn't start with one.</summary>
    internal static string FirstWord(string sql) => Lexer.FirstWord(sql);
}
