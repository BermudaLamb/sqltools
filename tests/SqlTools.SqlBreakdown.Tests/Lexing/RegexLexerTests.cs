using SqlTools.SqlBreakdown.Lexing;

namespace SqlTools.SqlBreakdown.Tests.Lexing;

/// <summary><see cref="RegexLexer"/> and <see cref="ClauseText"/> with a small spec of their own (#328).</summary>
[TestFixture]
public class RegexLexerTests
{
    private static readonly RegexLexer Lexer = new(new RegexLexerSpec
    {
        Pattern = @"\G(?:(?<Space>\s+)|(?<Comment>--[^\r\n]*|/\*.*?(?:\*/|\z))|(?<Quoted>'(?:''|[^'])*(?:'|\z))"
            + @"|(?<Word>[a-z_]\w*)|(?<Dot>\.)|(?<Open>\()|(?<Close>\))|(?<Other>.))",
    });

    [Test]
    public void TokenizeAll_NamesEachTokenByItsGroup_AndKeepsEveryCharacter()
    {
        const string sql = "select t.end -- x\nfrom (t)";

        var tokens = Lexer.TokenizeAll(sql);

        Assert.That(tokens.Select(token => token.Kind), Is.EqualTo(new[]
        {
            RegexTokenKind.Word, RegexTokenKind.Space, RegexTokenKind.Word, RegexTokenKind.Dot, RegexTokenKind.Member,
            RegexTokenKind.Space, RegexTokenKind.Comment, RegexTokenKind.Space, RegexTokenKind.Word, RegexTokenKind.Space,
            RegexTokenKind.Open, RegexTokenKind.Word, RegexTokenKind.Close,
        }));
        Assert.That(string.Concat(tokens.Select(token => sql[token.Start..token.End])), Is.EqualTo(sql));
    }

    [Test]
    public void Tokenize_UpperCasesOnlyTheTextKinds_AndCountsBrackets()
    {
        var tokens = Lexer.Tokenize("a(b)+");

        Assert.That(tokens.Select(token => token.Text), Is.EqualTo(new[] { "A", "", "B", "", "" }));
        Assert.That(tokens.Select(token => token.Depth), Is.EqualTo(new[] { 0, 0, 1, 0, 0 }));
        Assert.That(RegexLexer.ClosingIndex(tokens, 1), Is.EqualTo(3));
    }

    [Test]
    public void WithoutComments_JoinsTheComments_AndKeepsStrings()
    {
        var text = Lexer.WithoutComments("a /* one */  'x  y' -- two", out var comment);

        Assert.That(text, Is.EqualTo("a 'x  y'"));
        Assert.That(comment, Is.EqualTo("/* one */ -- two"));
    }

    [Test]
    public void ClauseText_CutsAtTopLevelKeywordsInOrder()
    {
        var clauses = ClauseText.Of(Lexer, "UPDATE t SET a = (select b from s) WHERE 'from' = c", "UPDATE", "SET", "FROM", "WHERE");

        Assert.That(clauses, Is.Not.Null);
        Assert.That(clauses!.Raw("SET"), Is.EqualTo("a = (select b from s)"));
        Assert.That(clauses.Raw("FROM"), Is.Empty);
        Assert.That(clauses.Raw("WHERE"), Is.EqualTo("'from' = c"));
        Assert.That(ClauseText.Of(Lexer, "UPDATE t WHERE a SET b", "UPDATE", "SET", "WHERE"), Is.Null);
    }
}
