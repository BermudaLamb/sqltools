using SqlTools.Breakdowns.Redshift;
using SqlTools.SqlBreakdown.Expressions.Literals;
using RedshiftCollection = SqlTools.Breakdowns.Redshift.QueryBreakdownCollection;

namespace SqlTools.Redshift.Tests.Redshift;

/// <summary>
/// #182: in Redshift's strings a backslash escapes the character after it, as in PostgreSQL 8's, so <c>'it\'s; x'</c>
/// is one string: its quote and semicolon don't end it or the statement, wherever it's read.
/// </summary>
[TestFixture]
public class BackslashEscapeTests
{
    private static string OneLine(string sql) => string.Join(' ', sql.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    [Test]
    public void Parse_EscapedQuoteAndBackslash_AreInTheirStringsAndRoundTrip()
    {
        const string sql = @"SELECT 'it\'s; x' AS a, 'C:\\' AS b FROM t WHERE c = 'it\'s' AND d = 'C:\\' ORDER BY a";

        var query = QueryBreakdown.Parse(sql);

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo(@"'it\'s; x' AS a, 'C:\\' AS b"));
            Assert.That(query.FromClause.Clause, Is.EqualTo("t"));
            Assert.That(query.WhereClause.Clause, Is.EqualTo(@"c = 'it\'s' AND d = 'C:\\'"));
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("a"));
            Assert.That(OneLine(query.GetSql()), Is.EqualTo(sql));
            Assert.That(OneLine(QueryBreakdown.Parse(query.GetSql()).GetSql()), Is.EqualTo(sql));
        });
    }

    [Test]
    public void GetSelectExpressions_EscapedStrings_AreTheirValues()
    {
        var query = QueryBreakdown.Parse(@"SELECT 'it\'s; x', 'C:\\', 'a''b' FROM t");

        var values = query.GetSelectExpressions().Select(expression => ((StringLiteralExpression)expression).Value).ToList();

        Assert.That(values, Is.EqualTo(new[] { "it's; x", @"C:\", "a'b" }));
    }

    [Test]
    public void GetFormattedSql_EscapedQuote_KeepsTheStringExactly()
    {
        var query = QueryBreakdown.Parse(@"SELECT 'it\'s  x' AS a,   b FROM t");

        var formatted = query.GetFormattedSql();

        Assert.Multiple(() =>
        {
            Assert.That(formatted, Does.Contain(@"'it\'s  x'"));
            Assert.That(QueryBreakdown.Parse(formatted).SelectClause.Clause, Does.StartWith(@"'it\'s  x' AS a,"));
            Assert.That(QueryBreakdown.Parse(formatted).FromClause.Clause, Is.EqualTo("t"));
        });
    }

    [Test]
    public void SplitStatements_EscapedQuoteAndSemicolon_SplitNothing()
    {
        var statements = RedshiftCollection.SplitStatements(@"SELECT 'it\'s; x' AS a; SELECT 'C:\\'; SELECT 3");

        Assert.That(statements, Is.EqualTo(new[] { @"SELECT 'it\'s; x' AS a", @"SELECT 'C:\\'", "SELECT 3" }));
    }

    [Test]
    public void ParseScript_EscapedQuote_IsOneStatementBrokenDown()
    {
        var script = new RedshiftCollection();
        script.ParseScript(@"INSERT INTO t (a) VALUES ('it\'s; x'), ('b');" + "\n" + @"SELECT 'it\'s; y' AS a FROM t;");

        Assert.Multiple(() =>
        {
            Assert.That(script.Breakdowns, Has.Count.EqualTo(2));
            Assert.That(script.Breakdowns[0], Is.InstanceOf<InsertBreakdown>());
            Assert.That(((InsertBreakdown)script.Breakdowns[0]).ValuesClause.Clause, Is.EqualTo(@"'it\'s; x'"));
            Assert.That(((InsertBreakdown)script.Breakdowns[0]).AdditionalRows, Is.EqualTo(new[] { "'b'" }));
            Assert.That(script.Breakdowns[1], Is.InstanceOf<QueryBreakdown>());
            Assert.That(((QueryBreakdown)script.Breakdowns[1]).SelectClause.Clause, Is.EqualTo(@"'it\'s; y' AS a"));
        });
    }

    [Test]
    public void Unload_EscapedQuotesInItsQuery_AreTheQuerysQuotes()
    {
        var unload = UnloadBreakdown.Parse(@"UNLOAD ('SELECT * FROM users WHERE name = \'bob\' AND dir = \'C:\\\\\'') TO 's3://b/u_' IAM_ROLE default");

        Assert.Multiple(() =>
        {
            Assert.That(unload.Query.Clause, Is.EqualTo(@"SELECT * FROM users WHERE name = 'bob' AND dir = 'C:\\'"));
            Assert.That(unload.GetQueryBreakdown().WhereClause.Clause, Is.EqualTo(@"name = 'bob' AND dir = 'C:\\'"));
            Assert.That(UnloadBreakdown.Parse(unload.GetSql()).Query.Clause, Is.EqualTo(unload.Query.Clause));
        });
    }

    [Test]
    public void Copy_EscapedStrings_AreTheirValues()
    {
        var copy = CopyBreakdown.Parse(@"COPY t FROM 's3://b/it\'s/' IAM_ROLE default DELIMITER '\t' NULL AS '\\N'");

        Assert.Multiple(() =>
        {
            Assert.That(copy.SourceLocation, Is.EqualTo("s3://b/it's/"));
            Assert.That(copy.Options.Select(option => option.Clause), Is.EqualTo(new[] { @"DELIMITER '\t'", @"NULL AS '\\N'" }));
        });
    }
}
