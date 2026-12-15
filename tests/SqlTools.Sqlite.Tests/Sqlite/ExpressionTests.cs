using SqlTools.Breakdowns.Sqlite;
using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Exceptions;
using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Expressions.Literals;
using SqlTools.Statements.Sqlite;
using SqliteExpressionFactory = SqlTools.Sqlite.ExpressionFactory.ExpressionFactory;

namespace SqlTools.Sqlite.Tests;

/// <summary>
/// #180: SQLite's tokens, its expression parser, and the base class for its expression factories.
/// </summary>
[TestFixture]
public class ExpressionTests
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
    public void Read_NamesStringsAndParameters()
    {
        var tokens = ReadAll("\"a\"\"b\" `c d` [e f] 'it''s' ? ?2 :n @n $n");

        Assert.That(tokens, Is.EqualTo(new[]
        {
            (TokenType.ColumnIdentifier, "a\"b"),
            (TokenType.ColumnIdentifier, "c d"),
            (TokenType.ColumnIdentifier, "e f"),
            (TokenType.String, "it's"),
            (TokenType.Parameter, "?"),
            (TokenType.Parameter, "?2"),
            (TokenType.Parameter, ":n"),
            (TokenType.Parameter, "@n"),
            (TokenType.Parameter, "$n"),
        }));
    }

    [TestCase("||")]
    [TestCase("|")]
    [TestCase("==")]
    [TestCase("=")]
    [TestCase("!=")]
    [TestCase("<=")]
    [TestCase("<>")]
    [TestCase("<<")]
    [TestCase("<")]
    [TestCase(">>")]
    [TestCase(">=")]
    [TestCase(">")]
    [TestCase("%")]
    [TestCase("&")]
    [TestCase(".")]
    public void Read_Operators(string written)
    {
        var tokens = ReadAll($"a {written} b");

        Assert.That(tokens, Is.EqualTo(new[]
        {
            (TokenType.String, "a"),
            (TokenType.Operator, written),
            (TokenType.String, "b"),
        }));
    }

    [TestCase("\"open")]
    [TestCase("'open")]
    [TestCase("[open")]
    [TestCase("a = : b")]
    [TestCase("a ^ b")]
    public void Read_BadSyntax_Throws(string sql)
        => Assert.That(() => ReadAll(sql), Throws.InstanceOf<InvalidSyntaxException>());

    [TestCase("?")]
    [TestCase("?3")]
    [TestCase("$team")]
    public void ExpressionParser_ReadsAParameterAsWritten(string written)
    {
        var expression = new StatementExpressionParser().Parse(written);

        Assert.That((expression as ParameterLiteralExpression)?.Value, Is.EqualTo(written));
    }

    [Test]
    public void GetSelectExpressions_UsesSqlitesParser()
    {
        var expressions = QueryBreakdown.Parse("SELECT ?1").GetSelectExpressions().ToList();

        Assert.That(expressions, Has.Count.EqualTo(1));
        Assert.That(expressions[0], Is.InstanceOf<ParameterLiteralExpression>());
    }

    [Test]
    public void ExpressionParser_ColumnTokens()
    {
        var parser = new ParserProbe();

        Assert.Multiple(() =>
        {
            Assert.That(parser.Id("12_revenue"), Is.EqualTo(12));
            Assert.That(parser.Id("revenue"), Is.EqualTo(parser.Id("REVENUE")));
            Assert.That(parser.Name("Revenue"), Is.EqualTo("Revenue"));
        });
    }

    [Test]
    public void ExpressionFactory_CanBeDerived()
    {
        Assert.Multiple(() =>
        {
            Assert.That(new FactoryProbe(), Is.InstanceOf<SqliteExpressionFactory>());
            Assert.That(new FactoryProbe(TimeProvider.System), Is.InstanceOf<SqliteExpressionFactory>());
        });
    }

    private sealed class ParserProbe : StatementExpressionParser
    {
        public int Id(string token) => GetColumnIdFromToken(token);

        public string Name(string token) => GetDefaultColumnName(token);
    }

    private sealed class FactoryProbe : SqliteExpressionFactory
    {
        public FactoryProbe()
        {
        }

        public FactoryProbe(TimeProvider timeProvider) : base(timeProvider)
        {
        }

        protected override RegisteredTableColumnExpression GetColumnExpression(int dataColumnId)
            => throw new NotSupportedException();

        protected override DateTime GetCurrentFiscalYearStart() => new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    }
}
