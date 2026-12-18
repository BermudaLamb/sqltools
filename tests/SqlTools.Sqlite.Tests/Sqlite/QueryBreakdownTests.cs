using SqlTools.Breakdowns.Sqlite;
using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Expressions.Conditional.Comparisons;

namespace SqlTools.Sqlite.Tests;

/// <summary>
/// #180: SQLite's SELECT: its clauses, names, LIMIT paging and parameters, read and written back.
/// </summary>
[TestFixture]
public class QueryBreakdownTests
{
    private static string Written(QueryBreakdown query)
        => query.GetSql(includeSetupFinish: false).ReplaceLineEndings("\n");

    private static string Lines(params string[] lines) => string.Join('\n', lines) + "\n";

    private static string Names(QueryBreakdown query) => string.Join(',', query.ParameterList.Select(parameter => parameter.Name));

    [Test]
    public void Parse_AllClauses_WritesThemBack()
    {
        var query = QueryBreakdown.Parse(
            "SELECT id, count(*) AS n FROM users u JOIN teams t ON t.id = u.team WHERE u.age > 3 "
            + "GROUP  BY id HAVING count(*) > 1 ORDER\nBY n DESC LIMIT 10;");

        Assert.That(Written(query), Is.EqualTo(Lines(
            "SELECT ",
            "     id, count(*) AS n",
            "FROM ",
            "     users u JOIN teams t ON t.id = u.team",
            "WHERE ",
            "     u.age > 3",
            "GROUP BY ",
            "     id",
            "HAVING ",
            "     count(*) > 1",
            "ORDER BY ",
            "     n DESC",
            "LIMIT 10")));
    }

    [Test]
    public void GetFormattedSql_ReadsSqlitesParametersAndOperators()
    {
        // #225: ?1 was laid out as ? 1, and == as = =.
        var query = QueryBreakdown.Parse("SELECT [a b], $c FROM t WHERE a==?1 AND b>>2 = :b LIMIT 5, ?2");

        Assert.That(query.GetFormattedSql().ReplaceLineEndings("\n"), Is.EqualTo(
            "SELECT\n    \"a b\",\n    $c\nFROM\n    t\nWHERE\n    a == ?1\n    AND b >> 2 = :b\nLIMIT ?2\nOFFSET 5"));
    }

    [Test]
    public void Parse_Functions_KeepsSpacesInStrings()
    {
        var query = QueryBreakdown.Parse("SELECT IFNULL(a, '')  ||  '  ' || b, strftime('%Y', d), datetime('now') FROM t");

        Assert.That(
            query.SelectClause.Clause,
            Is.EqualTo("IFNULL(a, '') || '  ' || b, strftime('%Y', d), datetime('now')"));
    }

    [Test]
    public void Parse_QuotedNames_AreWrittenInDoubleQuotes()
    {
        var query = QueryBreakdown.Parse(
            "SELECT `from`, [order by], \"limit\", `a``b\"c` FROM `my table` WHERE [where] = 'it''s FROM'");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("\"from\", \"order by\", \"limit\", \"a`b\"\"c\""));
            Assert.That(query.FromClause.Clause, Is.EqualTo("\"my table\""));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("\"where\" = 'it''s FROM'"));
        });
    }

    [TestCase("LIMIT 10", "10", "", "LIMIT 10")]
    [TestCase("LIMIT 10 OFFSET 5", "10", "5", "LIMIT 10 OFFSET 5")]
    [TestCase("LIMIT 5, 10", "10", "5", "LIMIT 10 OFFSET 5")]
    [TestCase("LIMIT -1 OFFSET 5", "", "5", "LIMIT -1 OFFSET 5")]
    [TestCase("LIMIT :limit OFFSET :offset", ":limit", ":offset", "LIMIT :limit OFFSET :offset")]
    [TestCase("limit max(1, 2)", "max(1, 2)", "", "LIMIT max(1, 2)")]
    public void Parse_Limit_NeedsNoOrderBy(string paging, string take, string skip, string written)
    {
        var query = QueryBreakdown.Parse($"SELECT id FROM t {paging}");

        Assert.Multiple(() =>
        {
            Assert.That(query.FetchClause.Clause ?? "", Is.EqualTo(take));
            Assert.That(query.OffsetClause.Clause ?? "", Is.EqualTo(skip));
            Assert.That(Written(query), Is.EqualTo(Lines("SELECT ", "     id", "FROM ", "     t", written)));
        });
    }

    [Test]
    public void Parse_NegativeLimitAlone_WritesNoLimit()
        => Assert.That(Written(QueryBreakdown.Parse("SELECT id FROM t LIMIT -1")), Does.Not.Contain("LIMIT"));

    [Test]
    public void Parse_LimitAfterOrderBy_KeepsItsComment()
    {
        var query = QueryBreakdown.Parse("SELECT id FROM t ORDER BY name, id LIMIT 3 -- first page");

        Assert.That(Written(query), Does.EndWith("ORDER BY \n     name, id\n-- first page\nLIMIT 3\n"));
    }

    [Test]
    public void Parse_KeywordsAsColumnsAndParameters_StartNoClause()
    {
        var query = QueryBreakdown.Parse("SELECT t.offset FROM t WHERE a < @limit AND b = $from LIMIT 1");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("t.offset"));
            Assert.That(query.FromClause.Clause, Is.EqualTo("t"));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("a < @limit AND b = $from"));
            Assert.That(query.FetchClause.Clause, Is.EqualTo("1"));
        });
    }

    [Test]
    public void Parse_Parameters_AreListedAsWrittenAndBareOnesByNumber()
    {
        var query = QueryBreakdown.Parse(
            "SELECT ':no', \":no\" /* @no */ FROM t WHERE a = :id AND b = @name AND c = $x AND d = ? AND e = ?7 AND f = ? AND g = :id");

        Assert.Multiple(() =>
        {
            Assert.That(Names(query), Is.EqualTo(":id,@name,$x,?4,?7,?8"));
            Assert.That(query.WhereClause.Clause, Does.Contain("d = ? AND e = ?7 AND f = ?"));
        });
    }

    [Test]
    public void Parse_BareParametersInSwappedLimit_GetTheirNumbers()
    {
        var query = QueryBreakdown.Parse("SELECT id FROM t WHERE a = ? LIMIT ?, ?");

        Assert.Multiple(() =>
        {
            Assert.That(Names(query), Is.EqualTo("?1,?2,?3"));
            Assert.That(Written(query), Does.EndWith("     a = ?\nLIMIT ?3 OFFSET ?2\n"));
        });
    }

    [Test]
    public void Parse_With_IsWrittenBack()
    {
        const string cte = "RECURSIVE n(x) AS (SELECT 1 UNION ALL SELECT x + 1 FROM n WHERE x < 5)";
        var query = QueryBreakdown.Parse($"WITH {cte} SELECT x FROM n");

        Assert.That(Written(query), Is.EqualTo(Lines("WITH ", $"     {cte}", "SELECT ", "     x", "FROM ", "     n")));
    }

    [Test]
    public void AddWithClause_IsWritten()
    {
        var query = new QueryBreakdown("id", "a");

        query.AddWithClause("a", "SELECT id FROM t");

        Assert.That(Written(query), Does.StartWith("WITH\n     a AS (\n").And.EndWith("SELECT \n     id\nFROM \n     a\n"));
    }

    [Test]
    public void Parse_Comments_AreKept()
    {
        var query = QueryBreakdown.Parse("-- people\nSELECT id /* key */ FROM users");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("id"));
            Assert.That(query.SelectClause.Comment, Is.EqualTo("/* key */"));
            Assert.That(query.Comment, Is.EqualTo("-- people"));
        });
    }

    [Test]
    public void Parse_StatementsAround_BecomeSetupAndFinish()
    {
        const string sql = "PRAGMA foreign_keys = ON; SELECT id FROM t; DROP TABLE t;";
        var query = QueryBreakdown.Parse(sql);

        Assert.Multiple(() =>
        {
            Assert.That(query.SetupClauses, Is.EqualTo(new[] { "PRAGMA foreign_keys = ON;" }));
            Assert.That(query.GetSql(), Does.Contain("PRAGMA foreign_keys = ON;"));
            Assert.That(query.FinishClauses.Cast<string>(), Is.EqualTo(new[] { "DROP TABLE t" }));
            Assert.That(query.RawSql, Is.EqualTo(sql));
        });
    }

    [TestCase("")]
    [TestCase("-- nothing")]
    [TestCase("UPDATE t SET a = 1")]
    [TestCase("SELECT 1; SELECT 2")]
    [TestCase("WITH a AS (SELECT 1) DELETE FROM t")]
    public void TryParse_NotOneSelect_SaysWhatItExpected(string sql)
    {
        var parsed = QueryBreakdown.TryParse(sql, out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(error, Does.Contain("SELECT"));
            Assert.That(QueryBreakdown.TryParse(sql, out _), Is.False);
        });
    }

    [Test]
    public void Parse_BlankOrOther_Throws()
    {
        Assert.Multiple(() =>
        {
            Assert.That(() => QueryBreakdown.Parse(" "), Throws.ArgumentNullException);
            Assert.That(() => QueryBreakdown.Parse("DELETE FROM t"), Throws.InstanceOf<FormatException>());
        });
    }

    [Test]
    public void Constructor_SetsEachClause()
    {
        var query = new QueryBreakdown("id /* key */", "users", "team = :team", "name");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("id"));
            Assert.That(query.SelectClause.Comment, Is.EqualTo("/* key */"));
            Assert.That(query.FromClause.Clause, Is.EqualTo("users"));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("team = :team"));
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("name"));
        });
    }

    [Test]
    public void AddParameter_KeepsAPrefixAndAddsAMissingOne()
    {
        var query = new QueryBreakdown();

        query.AddParameter("team", 1);
        query.AddParameter(":id", 2);
        query.AddParameter("$x", 3);
        query.AddParameter("?1", 4);

        Assert.Multiple(() =>
        {
            Assert.That(Names(query), Is.EqualTo("@team,:id,$x,?1"));
            Assert.That(query.Parameters.Keys, Is.EquivalentTo(new[] { "@team", ":id", "$x", "?1" }));
            Assert.That(query.Parameters[":id"], Is.EqualTo(2));
        });
    }

    [Test]
    public void AddParameter_BlankName_Throws()
        => Assert.That(() => new QueryBreakdown().AddParameter(" ", 1), Throws.InstanceOf<ArgumentException>());

    [Test]
    public void AddExpressions_WriteSqliteQuotingAndParameters()
    {
        var query = new QueryBreakdown();
        var id = new GenericColumnExpression("id", "users");
        var quoted = new GenericColumnExpression("a\"b", "users");

        query.AddSelectExpression(id, "-- key");
        query.AddSelectExpression(quoted);
        query.AddWhereExpression(new EqualToExpression(id, new ParameterExpression(":id")));
        query.AddGroupByExpression(id);
        query.AddHavingExpression(new EqualToExpression(id, new ParameterExpression("min")));
        query.AddOrderByExpression(id);

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("\"users\".\"id\", \"users\".\"a\"\"b\""));
            Assert.That(query.SelectClause.Comment, Is.EqualTo("-- key"));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("\"users\".\"id\" = :id"));
            Assert.That(query.GroupByClause.Clause, Is.EqualTo("\"users\".\"id\""));
            Assert.That(query.HavingClause.Clause, Is.EqualTo("\"users\".\"id\" = @min"));
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("\"users\".\"id\""));
        });
    }

    [Test]
    public void AddSelectExpression_Null_Throws()
        => Assert.That(() => new QueryBreakdown().AddSelectExpression(null!), Throws.ArgumentNullException);
}
