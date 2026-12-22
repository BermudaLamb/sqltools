using SqlTools.Breakdowns.Redshift;
using SqlTools.SqlBreakdown.Expressions;
using SqlServerQueryBreakdown = SqlTools.Breakdowns.SqlServer.QueryBreakdown;

namespace SqlTools.Redshift.Tests.Redshift;

/// <summary>
/// #182: Redshift's SELECT, read as PostgreSQL's with what Redshift adds, and written back.
/// </summary>
[TestFixture]
public class QueryBreakdownTests
{
    private static string Written(SqlServerQueryBreakdown query) => query.GetSql(includeSetupFinish: false).ReplaceLineEndings("\n");

    private static string OneLine(string sql) => string.Join(' ', sql.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    [Test]
    public void Parse_Clauses_AreEachInTheirPlace()
    {
        var query = QueryBreakdown.Parse(
            "SELECT region, SUM(amount) AS total FROM sales s JOIN stores t ON s.store_id = t.id WHERE s.sold > $1 GROUP BY region HAVING SUM(amount) > 10 ORDER BY total DESC LIMIT 5 OFFSET 10");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("region, SUM(amount) AS total"));
            Assert.That(query.FromClause.Clause, Is.EqualTo("sales s JOIN stores t ON s.store_id = t.id"));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("s.sold > $1"));
            Assert.That(query.GroupByClause.Clause, Is.EqualTo("region"));
            Assert.That(query.HavingClause.Clause, Is.EqualTo("SUM(amount) > 10"));
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("total DESC"));
            Assert.That(query.FetchClause.Clause, Is.EqualTo("5"));
            Assert.That(query.OffsetClause.Clause, Is.EqualTo("10"));
            Assert.That(query.Parameters.Keys, Is.EqualTo(new[] { "$1" }));
            Assert.That(query.IsTopPaging, Is.False);
            Assert.That(OneLine(query.GetSql()), Does.EndWith("ORDER BY total DESC LIMIT 5 OFFSET 10"));
        });
    }

    [Test]
    public void Parse_Top_IsTheRowCountAndIsWrittenBackAsTop()
    {
        var query = QueryBreakdown.Parse("SELECT TOP 10 DISTINCT id, name FROM users ORDER BY id");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("DISTINCT id, name"));
            Assert.That(query.FetchClause.Clause, Is.EqualTo("10"));
            Assert.That(query.IsTopPaging, Is.True);
            Assert.That(Written(query), Is.EqualTo("SELECT TOP 10 \n     DISTINCT id, name\nFROM \n     users\nORDER BY \n     id\n"));
        });
    }

    [Test]
    public void GetSql_TopWithAnOffset_IsWrittenAsLimit()
    {
        var query = QueryBreakdown.Parse("SELECT TOP 10 id FROM users ORDER BY id");
        query.OffsetClause = 20;

        Assert.Multiple(() =>
        {
            Assert.That(OneLine(query.GetSql()), Does.StartWith("SELECT id").And.EndWith("LIMIT 10 OFFSET 20"));
            Assert.That(QueryBreakdown.Parse(query.GetSql()).FetchClause.Clause, Is.EqualTo("10"));
        });
    }

    [Test]
    public void GetSql_TopInACte_IsTheCtesAndTheMainQueryHasItsOwn()
    {
        var query = QueryBreakdown.Parse("WITH c AS (SELECT TOP 3 id FROM t) SELECT TOP 2 id FROM c");

        Assert.Multiple(() =>
        {
            Assert.That(OneLine(query.GetSql()), Does.Contain("SELECT TOP 3 id FROM t"));
            Assert.That(query.FetchClause.Clause, Is.EqualTo("2"));
            Assert.That(OneLine(query.GetSql()), Does.Contain("SELECT TOP 2 id FROM c"));
        });
    }

    [Test]
    public void TryParse_TopAndLimit_IsRefusedSayingWhy()
    {
        var isParsed = QueryBreakdown.TryParse("SELECT TOP 5 id FROM t LIMIT 3", out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(isParsed, Is.False);
            Assert.That(error, Does.Contain("TOP and LIMIT"));
        });
    }

    [TestCase("SELECT GETDATE() AS now, NVL(a, 0) AS a, DATEADD(day, 7, sold) AS due, DATEDIFF(day, sold, GETDATE()) AS age FROM t")]
    [TestCase("SELECT region, LISTAGG(name, ', ') WITHIN GROUP (ORDER BY name) AS names FROM t GROUP BY region")]
    [TestCase("SELECT APPROXIMATE COUNT(DISTINCT user_id) AS users FROM events")]
    [TestCase("SELECT c.c_name, o.o_orderstatus, c.orders[0].id FROM customer_orders c, c.c_orders o WHERE o.o_totalprice > 100")]
    [TestCase("SELECT JSON_PARSE('{\"a\": 1}')::SUPER AS doc, doc.a FROM t")]
    public void Parse_RedshiftFunctionsAndSuperPaths_StayInTheirClauses(string sql)
    {
        var query = QueryBreakdown.Parse(sql);

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.Not.Empty);
            Assert.That(query.FromClause.Clause, Is.Not.Empty);
            Assert.That(OneLine(QueryBreakdown.Parse(query.GetSql()).GetSql()), Is.EqualTo(OneLine(query.GetSql())));
        });
    }

    [Test]
    public void Parse_WithinGroupsOrderBy_IsNotTheQuerys()
    {
        var query = QueryBreakdown.Parse("SELECT LISTAGG(name, ',') WITHIN GROUP (ORDER BY name) FROM t ORDER BY 1");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("LISTAGG(name, ',') WITHIN GROUP (ORDER BY name)"));
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("1"));
        });
    }

    [Test]
    public void Parse_CreateTableAsWithTableDesign_IsTheSetup()
    {
        var query = QueryBreakdown.Parse(
            "CREATE TEMP TABLE recent DISTSTYLE KEY DISTKEY (user_id) COMPOUND SORTKEY (sold, user_id) AS SELECT user_id, sold FROM sales WHERE sold > GETDATE() - 7");

        Assert.Multiple(() =>
        {
            Assert.That(query.SetupClauses, Has.Count.EqualTo(1));
            Assert.That(query.SetupClauses[0], Does.Contain("DISTKEY (user_id)").And.Contain("COMPOUND SORTKEY (sold, user_id)"));
            Assert.That(query.SelectClause.Clause, Is.EqualTo("user_id, sold"));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("sold > GETDATE() - 7"));
        });
    }

    [Test]
    public void Parse_CreateTableWithEncodingsBefore_IsTheSetup()
    {
        var query = QueryBreakdown.Parse(
            "CREATE TEMP TABLE ids (id BIGINT ENCODE az64, name VARCHAR(20) ENCODE zstd) DISTSTYLE ALL; SELECT id FROM ids");

        Assert.Multiple(() =>
        {
            Assert.That(query.SetupClauses, Is.EqualTo(new[] { "CREATE TEMP TABLE ids (id BIGINT ENCODE az64, name VARCHAR(20) ENCODE zstd) DISTSTYLE ALL;" }));
            Assert.That(query.SelectClause.Clause, Is.EqualTo("id"));
        });
    }

    [Test]
    public void GetSelectExpressions_SuperPathAndApproximateCount_AreRead()
    {
        var query = QueryBreakdown.Parse("SELECT c.orders[0].id, APPROXIMATE COUNT(DISTINCT c.id), LISTAGG(c.name, ',') WITHIN GROUP (ORDER BY c.name), c.doc::VARCHAR(20) FROM c");

        var expressions = query.GetSelectExpressions().ToList();

        Assert.Multiple(() =>
        {
            Assert.That(expressions, Has.Count.EqualTo(4));
            Assert.That(expressions[0], Is.InstanceOf<RegisteredTableColumnExpression>());
            Assert.That(((RegisteredTableColumnExpression)expressions[0]).ColumnName, Is.EqualTo("c.orders[0].id"));
        });
    }

    [Test]
    public void AddCteWithTop_ThroughTheBaseType_IsReadAsRedshift()
    {
        SqlServerQueryBreakdown query = new QueryBreakdown("id", "c");
        query.AddWithClause("c", "SELECT TOP 5 id FROM t ORDER BY id", isMicrosoftSql: false);

        Assert.That(OneLine(query.GetSql()), Does.Contain("SELECT TOP 5 id FROM t ORDER BY id"));
    }

    [Test]
    public void Clone_TopPaging_IsKept()
    {
        var query = QueryBreakdown.Parse("SELECT TOP 3 id FROM t");

        var clone = (QueryBreakdown)query.Clone();

        Assert.Multiple(() =>
        {
            Assert.That(clone.IsTopPaging, Is.True);
            Assert.That(clone.GetSql(), Is.EqualTo(query.GetSql()));
        });
    }

    [Test]
    public void Constructor_ClausesWithComments_KeepTheirComments()
    {
        var query = new QueryBreakdown("id -- the key", "t", "a = 1 /* why */");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("id"));
            Assert.That(query.SelectClause.Comment, Is.EqualTo("-- the key"));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("a = 1"));
            Assert.That(query.WhereClause.Comment, Is.EqualTo("/* why */"));
        });
    }
}
