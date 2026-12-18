using SqlTools.Breakdowns.SqlServer;

namespace SqlTools.SqlBreakdown.Tests.SqlServer;

/// <summary>
/// #206: a parsed CTE is kept as text, and is written back with the query.
/// </summary>
[TestFixture]
public class ParsedCteTests
{
    private const string Sql = "WITH r AS (SELECT id FROM orders WHERE x = 1), s AS (SELECT id FROM r) SELECT id FROM s WHERE id > 5";

    // The SQL on one line, so the dialects' indents don't matter.
    private static string OneLine(string sql) => string.Join(' ', sql.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    [Test]
    public void GetSql_WritesTheParsedCtes()
    {
        var query = QueryBreakdown.Parse(Sql);

        Assert.That(OneLine(query.GetSql()), Is.EqualTo(Sql));
    }

    [Test]
    public void GetSql_WritesCtesAddedInCodeAfterTheParsedOnes()
    {
        var query = QueryBreakdown.Parse("WITH r AS (SELECT id FROM orders) SELECT id FROM r");
        query.AddWithClause("s", new QueryBreakdown("id", "customers"));

        Assert.That(OneLine(query.GetSql()), Is.EqualTo(
            "WITH r AS (SELECT id FROM orders), s AS ( SELECT id FROM customers ) SELECT id FROM r"));
    }

    [Test]
    public void Clone_KeepsTheParsedCtes()
    {
        var query = QueryBreakdown.Parse(Sql);

        Assert.That(((QueryBreakdown)query.Clone()).GetSql(), Is.EqualTo(query.GetSql()));
    }

    [Test]
    public void Parse_CteAfterASetupStatement_KeepsBoth()
    {
        const string AfterSetup = "DECLARE @x INT = 1; WITH a (n) AS (SELECT 1) SELECT n FROM a WHERE n > 0";

        var query = QueryBreakdown.Parse(AfterSetup);

        Assert.Multiple(() =>
        {
            Assert.That(query.SetupClauses, Is.EqualTo(new[] { "DECLARE @x INT = 1;" }));
            Assert.That(query.SelectClause.Clause?.Trim(), Is.EqualTo("n"));
            Assert.That(query.WhereClause.Clause?.Trim(), Is.EqualTo("n > 0"));
            Assert.That(OneLine(query.GetSql()), Is.EqualTo(AfterSetup));
        });
    }

    [Test]
    public void Parse_SemicolonBeforeWith_IsLeftOut()
        => Assert.That(OneLine(QueryBreakdown.Parse($";{Sql}").GetSql()), Is.EqualTo(Sql));

    [Test]
    public void Parse_ViewOfACte_LeadsIntoTheQuery()
    {
        const string View = "CREATE VIEW v AS WITH [my cte] AS (SELECT 1 AS n) SELECT n FROM [my cte]";

        var query = QueryBreakdown.Parse(View);

        Assert.Multiple(() =>
        {
            Assert.That(query.SetupClauses, Is.EqualTo(new[] { "CREATE VIEW v AS" }));
            Assert.That(OneLine(query.GetSql()), Is.EqualTo(View));
        });
    }

    [Test]
    public void Parse_CommentsAroundSetup_StayWithWhatTheyAreAbove()
    {
        // #257: a comment above DECLARE stopped the query from being read.
        var query = QueryBreakdown.Parse("-- top; really\nDECLARE @a INT = 1;\n-- main\nSELECT n FROM x WHERE n = @a");

        Assert.Multiple(() =>
        {
            Assert.That(query.SetupClauses, Is.EqualTo(new[] { "-- top; really\nDECLARE @a INT = 1;" }));
            Assert.That(query.Comment, Is.EqualTo("-- main"));
            Assert.That(query.GetSql(includeSetupFinish: false), Does.StartWith("-- main").And.Not.Contain("DECLARE"));
            Assert.That(QueryBreakdown.Parse(query.GetSql()).SetupClauses, Is.EqualTo(query.SetupClauses));
        });
    }

    [TestCase("-- top\n;WITH a AS (SELECT 1 AS n) SELECT n FROM a")]
    [TestCase(";-- top\nWITH a AS (SELECT 1 AS n) SELECT n FROM a")]
    public void Parse_SemicolonBesideTheComment_IsLeftOut(string sql)
    {
        var query = QueryBreakdown.Parse(sql);

        Assert.Multiple(() =>
        {
            Assert.That(query.Comment, Is.EqualTo("-- top"));
            Assert.That(query.GetWithClauseValue(), Is.EqualTo("a AS (SELECT 1 AS n)"));
        });
    }
}
