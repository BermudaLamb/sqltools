using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Expressions.Literals;
using SqlTools.Statements.Oracle;

namespace SqlTools.Oracle.Tests;

/// <summary>
/// #170: reading Oracle's tokens: quoted names, strings with doubled quotes, bind parameters and ||.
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

    [TestCase("q'[it's, x]'", "it's, x")]
    [TestCase("nq'!it's!'", "it's")]
    public void Read_QuoteDelimitedString_IsOneToken(string sql, string text)
        => Assert.That(ReadAll($"a = {sql} || q"), Is.EqualTo(new[]
        {
            (TokenType.String, "a"),
            (TokenType.Operator, "="),
            (TokenType.String, text),
            (TokenType.Operator, "||"),
            (TokenType.String, "q"),
        }));

    [Test]
    public void Read_OracleTokens()
    {
        var tokens = ReadAll("\"Order Id\" || 'it''s' = :1 <> :dept_id");

        Assert.That(tokens, Is.EqualTo(new[]
        {
            (TokenType.ColumnIdentifier, "Order Id"),
            (TokenType.Operator, "||"),
            (TokenType.String, "it's"),
            (TokenType.Operator, "="),
            (TokenType.Parameter, ":1"),
            (TokenType.Operator, "<>"),
            (TokenType.Parameter, ":dept_id"),
        }));
    }

    [Test]
    public void ExpressionParser_ReadsABindParameter()
    {
        var expression = new StatementExpressionParser().Parse(":dept");

        Assert.That(expression, Is.InstanceOf<ParameterLiteralExpression>());
        Assert.That(((ParameterLiteralExpression)expression).Value, Is.EqualTo(":dept"));
    }
}
