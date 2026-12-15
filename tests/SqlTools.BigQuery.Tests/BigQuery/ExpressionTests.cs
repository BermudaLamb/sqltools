using SqlTools.Breakdowns.BigQuery;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Exceptions;
using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Expressions.Conditional.Comparisons;
using SqlTools.SqlBreakdown.Expressions.Literals;
using SqlTools.Statements.BigQuery;
using SqlTools.Visitors.BigQuery;

namespace SqlTools.BigQuery.Tests;

/// <summary>
/// #181: GoogleSQL expressions, read token by token and written from expression objects.
/// </summary>
[TestFixture]
public class ExpressionTests
{
    private static List<(TokenType Type, string Value)> Read(string sql)
    {
        var reader = new StatementReader(sql);
        var tokens = new List<(TokenType, string)>();
        while (reader.Read()) tokens.Add((reader.TokenType, reader.TokenValue));
        return tokens;
    }

    private static string Written(QueryBreakdown query) => query.GetSql(includeSetupFinish: false).ReplaceLineEndings("\n");

    [TestCase("`my-project.d.t`", TokenType.ColumnIdentifier, "my-project.d.t")]
    [TestCase("`a\\`b`", TokenType.ColumnIdentifier, "a`b")]
    [TestCase("'it\\'s'", TokenType.String, "it's")]
    [TestCase("\"a\\n\\t\\x41\\u00e9\\101\\\\\"", TokenType.String, "a\n\tAéA\\")]
    [TestCase("'\\a\\b\\f\\r\\v\\?'", TokenType.String, "\a\b\f\r\v?")]
    [TestCase("'\\U0001F600\\ud800'", TokenType.String, "\U0001F600\\ud800")]
    [TestCase("''", TokenType.String, "")]
    [TestCase("'''it's'''", TokenType.String, "it's")]
    [TestCase("r'\\d+'", TokenType.String, "\\d+")]
    [TestCase("b\"ab\"", TokenType.String, "ab")]
    [TestCase("@name", TokenType.Parameter, "@name")]
    [TestCase("?", TokenType.Parameter, "?")]
    [TestCase("@@error.message", TokenType.String, "@@error.message")]
    [TestCase("_TABLE_SUFFIX", TokenType.String, "_TABLE_SUFFIX")]
    [TestCase("<=", TokenType.Operator, "<=")]
    [TestCase("||", TokenType.Operator, "||")]
    public void Reader_OneToken_IsRead(string sql, TokenType type, string value)
        => Assert.That(Read(sql), Is.EqualTo(new[] { (type, value) }));

    [TestCase("'abc")]
    [TestCase("'")]
    [TestCase("\"\"\"abc\"")]
    [TestCase("`abc")]
    [TestCase("{")]
    public void Reader_WhatIsNotClosedOrKnown_Throws(string sql)
        => Assert.That(() => Read(sql), Throws.InstanceOf<InvalidSyntaxException>());

    [Test]
    public void Expressions_OfAQuery_AreParsedAndWritten()
    {
        var query = QueryBreakdown.Parse("SELECT SUM(`7_revenue`) * @rate, `Net Cost` + 1 FROM t");

        var written = query.GetSelectExpressions().Select(expression => expression.Accept(new CommandVisitor()));

        Assert.That(written, Is.EqualTo(new[] { "SUM(`DEPT`.`7_revenue`) * @rate", "`DEPT`.`Net Cost` + 1" }));
    }

    [Test]
    public void AddExpressions_WritesGoogleSql()
    {
        var query = new QueryBreakdown("a", "`p-1.d.t` -- main");
        var table = new TableSource("orders", "p-1.sales");
        var name = new GenericColumnExpression("name", table);

        query.AddSelectExpression(name, "/* the name */");
        query.AddWhereExpression(new EqualToExpression(name, new StringLiteralExpression("it's a \\\n")));
        query.AddWhereExpression(new EqualToExpression(name, new ParameterExpression("@n")), operation: "or");
        query.AddGroupByExpression(name);
        query.AddHavingExpression(new EqualToExpression(name, new BooleanLiteralExpression(true)));
        query.AddOrderByExpression(name);
        query.OffsetClause.Clause = "5";

        const string column = "`p-1.sales`.`orders`.`name`";
        Assert.That(Written(query), Is.EqualTo(
            $"SELECT \n     /* the name */\n     a, {column}\nFROM \n     -- main\n     `p-1.d.t`\n"
            + $"WHERE \n     {column} = 'it\\'s a \\\\\\n' or {column} = @n\n"
            + $"GROUP BY \n     {column}\nHAVING \n     {column} = TRUE\nORDER BY \n     {column}\nLIMIT 9223372036854775807 OFFSET 5\n"));
    }

    [Test]
    public void AddWhereClause_ReadsItAsGoogleSql()
    {
        var query = new QueryBreakdown("a", "t");

        query.AddWhereClause("a = '''it's @no''' # note\n");
        query.AddWhereClause("b = @b AND c = ?");
        query.AddWhereClause(" ", "and");

        Assert.Multiple(() =>
        {
            Assert.That(query.WhereClause.Clause, Is.EqualTo("a = '''it's @no''' and b = @b AND c = ?"));
            Assert.That(query.WhereClause.Comment, Is.EqualTo("# note"));
            Assert.That(query.Parameters.Keys, Is.EqualTo(new[] { "@b" }));
        });
    }

    [Test]
    public void AddWithClause_ReadsItAsGoogleSql()
    {
        var query = new QueryBreakdown("n", "c");

        query.AddWithClause("c", "SELECT n FROM `p.d.t` QUALIFY n = 1");

        Assert.That(Written(query), Does.StartWith("WITH\n     c AS (\n").And.Contain("QUALIFY"));
    }
}
