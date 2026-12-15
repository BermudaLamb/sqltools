using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Exceptions;
using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Expressions.Literals;
using SqlTools.Statements.MySql;

namespace SqlTools.MySql.Tests;

/// <summary>
/// #178: reading MySQL's tokens: backtick names, strings with escapes, ? and @name parameters, @@ variables and operators.
/// </summary>
[TestFixture]
public class StatementReaderTests
{
    private static List<(TokenType Type, string Value)> ReadAll(string sql)
    {
        var reader = new StatementReader(sql);
        var tokens = new List<(TokenType Type, string Value)>();
        while (reader.Read())
        {
            tokens.Add((reader.TokenType, reader.TokenValue));
        }

        return tokens;
    }

    [Test]
    public void Read_MySqlTokens()
    {
        var tokens = ReadAll("`order id` <=> 'it''s' AND \"a\\nb\" = ? OR @dept != @@version");

        Assert.That(tokens, Is.EqualTo(new[]
        {
            (TokenType.ColumnIdentifier, "order id"),
            (TokenType.Operator, "<=>"),
            (TokenType.String, "it's"),
            (TokenType.String, "AND"),
            (TokenType.String, "a\nb"),
            (TokenType.Operator, "="),
            (TokenType.Parameter, "?"),
            (TokenType.String, "OR"),
            (TokenType.Parameter, "@dept"),
            (TokenType.Operator, "!="),
            (TokenType.String, "@@version"),
        }));
    }

    [Test]
    public void Read_BacktickName_DoubledBacktickIsOne_AndABackslashIsKept() =>
        Assert.That(ReadAll("`a``b\\c`"), Is.EqualTo(new[] { (TokenType.ColumnIdentifier, "a`b\\c") }));

    [Test]
    public void Read_StringEscapes()
    {
        var tokens = ReadAll("'\\0\\b\\n\\r\\t\\Z\\%\\_\\q'");

        Assert.That(tokens, Is.EqualTo(new[] { (TokenType.String, "\0\b\n\r\t\u001A\\%\\_q") }));
    }

    [Test]
    public void Read_Operators_LongestFirst()
    {
        var values = ReadAll("a <= b >= c <> d || e && f := g < h > i ! j | k & l ^ m ~ n % o . p").Where(t => t.Type == TokenType.Operator).Select(t => t.Value);

        Assert.That(values, Is.EqualTo(new[] { "<=", ">=", "<>", "||", "&&", ":=", "<", ">", "!", "|", "&", "^", "~", "%", "." }));
    }

    [TestCase("'unclosed")]
    [TestCase("\"unclosed")]
    [TestCase("`unclosed")]
    [TestCase("'ends with a backslash\\")]
    [TestCase("a = @ b")]
    [TestCase("a = @")]
    [TestCase("a $ b")]
    public void Read_BadSyntax_Throws(string sql)
    {
        var reader = new StatementReader(sql);

        Assert.That(() => { while (reader.Read()) { } }, Throws.InstanceOf<InvalidSyntaxException>());
    }

    [TestCase("?")]
    [TestCase("@dept")]
    public void ExpressionParser_ReadsAParameter(string sql)
    {
        var expression = new StatementExpressionParser().Parse(sql);

        Assert.That(expression, Is.InstanceOf<ParameterLiteralExpression>());
        Assert.That(((ParameterLiteralExpression)expression).Value, Is.EqualTo(sql));
    }

    [Test]
    public void ExpressionParser_ReadsABacktickNameAsAColumn()
    {
        var expression = new StatementExpressionParser().Parse("`order id`");

        Assert.That(expression, Is.InstanceOf<RegisteredTableColumnExpression>());
    }

    [Test]
    public void ExpressionParser_ReadsOtherFactorsAsUsual() =>
        Assert.That(new StatementExpressionParser().Parse("1 + 2"), Is.Not.InstanceOf<ParameterLiteralExpression>());
}
