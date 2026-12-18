using SqlTools.Breakdowns.BigQuery;

namespace SqlTools.BigQuery.Tests;

/// <summary>
/// #181: BigQuery's SELECT: its clauses, names, strings, comments and parameters, read and written back.
/// </summary>
[TestFixture]
public class QueryBreakdownTests
{
    private static string Written(QueryBreakdown query) => query.GetSql(includeSetupFinish: false).ReplaceLineEndings("\n");

    private static string OneLine(string sql) => string.Join(' ', sql.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string Names(QueryBreakdown query) => string.Join(',', query.ParameterList.Select(parameter => parameter.Name));

    [Test]
    public void Parse_AllClauses_ReadsAndWritesEach()
    {
        var query = QueryBreakdown.Parse(
            "SELECT team, SUM(x)  OVER w AS n FROM t WHERE a > 1 GROUP  BY ALL HAVING COUNT(*) > 2 "
            + "QUALIFY ROW_NUMBER() OVER w = 1 WINDOW w AS (PARTITION BY team ORDER BY x) ORDER\nBY n DESC LIMIT 10 OFFSET 5;");

        Assert.Multiple(() =>
        {
            Assert.That(query.GroupByClause.Clause, Is.EqualTo("ALL"));
            Assert.That(query.QualifyClause.Clause, Is.EqualTo("ROW_NUMBER() OVER w = 1"));
            Assert.That(query.WindowClause.Clause, Is.EqualTo("w AS (PARTITION BY team ORDER BY x)"));
            Assert.That(query.FetchClause.Clause, Is.EqualTo("10"));
            Assert.That(query.OffsetClause.Clause, Is.EqualTo("5"));
            Assert.That(Written(query), Is.EqualTo(
                "SELECT \n     team, SUM(x) OVER w AS n\nFROM \n     t\nWHERE \n     a > 1\nGROUP BY \n     ALL\nHAVING \n     COUNT(*) > 2\n"
                + "QUALIFY \n     ROW_NUMBER() OVER w = 1\nWINDOW \n     w AS (PARTITION BY team ORDER BY x)\nORDER BY \n     n DESC\nLIMIT 10 OFFSET 5\n"));
        });
    }

    // One query per form: its SELECT, FROM and WHERE clauses must hold what's written, and nothing may change.
    [TestCase("*", "`my-project.sales.orders`", "`from` = 1")]
    [TestCase("*", "my-project.sales.orders AS o", "o.select > 1")]
    [TestCase("*", "data-set.where.from", "a = 1")]
    [TestCase("*", "data-set", "a = 1")]
    [TestCase("* EXCEPT (a, b) REPLACE (c + 1 AS c)", "t", "a = 1")]
    [TestCase("AS STRUCT 1 AS a, 2 AS b", "t", "a = 1")]
    [TestCase("AS VALUE STRUCT(1 AS a)", "t", "a = 1")]
    [TestCase("DISTINCT a IS NOT DISTINCT FROM b AS same", "t", "a = 1")]
    [TestCase("WITH DIFFERENTIAL_PRIVACY OPTIONS(epsilon = 1) COUNT(*)", "t", "a = 1")]
    [TestCase("item, offset", "t, UNNEST(t.items) AS item WITH OFFSET AS offset", "offset < 3")]
    [TestCase("items[OFFSET(0)], EXTRACT(YEAR FROM d)", "t FOR SYSTEM_TIME AS OF TIMESTAMP_SUB(CURRENT_TIMESTAMP(), INTERVAL 1 HOUR)", "a = 1")]
    [TestCase("a", "t TABLESAMPLE SYSTEM (10 PERCENT)", "a = 1")]
    [TestCase("a", "t PIVOT(SUM(n) FOR q IN ('Q1', 'Q2'))", "a = 1")]
    [TestCase("a", "`p.d.events_*`", "_TABLE_SUFFIX BETWEEN '1' AND '2'")]
    [TestCase("SAFE_CAST(a AS INT64), IFNULL(b, 0), DATE_ADD(d, INTERVAL 1 DAY)", "t", "a = 1")]
    [TestCase("'it\\'s FROM', \"it's # -- FROM\"", "t", "a = '/* WHERE'")]
    [TestCase("'''it's \"FROM\"''', \"\"\"a \"\" WHERE\"\"\"", "t", "a = 1")]
    [TestCase("r'\\' FROM', b'\\x00 FROM', rb\"\\\" FROM\", BR'''it's'''", "t", "a = 1")]
    [TestCase("`a\\`b FROM`", "t", "a = 1")]
    [TestCase("CASE WHEN a THEN 1 ELSE 2 END-t.x", "t", "a = 1")]
    [TestCase("a", "t", "a = 1 /* never closed FROM")]
    public void Parse_GoogleSqlForms_StayInTheirClauses(string select, string from, string where)
    {
        var sql = $"SELECT {select} FROM {from} WHERE {where}";

        var query = QueryBreakdown.Parse(sql);

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo(select));
            Assert.That(query.FromClause.Clause, Is.EqualTo(from));
            Assert.That(query.WhereClause.Clause, Is.EqualTo(where));
            Assert.That(query.ParameterList, Is.Empty);
            Assert.That(OneLine(Written(query)), Is.EqualTo(sql));
        });
    }

    [TestCase("SELECT a, b, FROM t")]
    [TestCase("SELECT a, b, -- last\nFROM t")]
    public void Parse_CommaAtTheEndOfTheList_IsLeftOut(string sql)
        => Assert.That(QueryBreakdown.Parse(sql).SelectClause.Clause, Is.EqualTo("a, b"));

    [Test]
    public void Parse_Comments_GoToTheirClauses()
    {
        var query = QueryBreakdown.Parse(
            "# report\n-- by team\nSELECT a, -- first\n  b /* second */\nFROM t # the table\nWHERE a = '#no' -- filter\nLIMIT 5 -- few");

        Assert.Multiple(() =>
        {
            Assert.That(query.Comment, Is.EqualTo("# report\n-- by team"));
            Assert.That(query.SelectClause.Comment, Is.EqualTo("-- first\n/* second */"));
            Assert.That(query.SelectClause.Clause, Is.EqualTo("a,\n  b"));
            Assert.That(query.FromClause.Comment, Is.EqualTo("# the table"));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("a = '#no'"));
            Assert.That(Written(query), Does.EndWith("WHERE \n     -- filter\n     a = '#no'\nLIMIT 5 -- few\n"));
            Assert.That(Written(QueryBreakdown.Parse(Written(query))), Is.EqualTo(Written(query)));
        });
    }

    [Test]
    public void GetSql_StringOverSeveralLines_KeepsItsValue()
    {
        const string text = "'''one\n  two  \n\nthree'''";

        var query = QueryBreakdown.Parse($"SELECT\n  {text} AS a,\n  b\nFROM t");

        Assert.That(Written(query), Is.EqualTo($"SELECT \n     {text} AS a,\n     b\nFROM \n     t\n"));
    }

    [Test]
    public void Parse_NamedParameters_AreListedOnce()
    {
        var query = QueryBreakdown.Parse(
            "WITH c AS (SELECT @first) SELECT '@no', @@session_id, @from.name, a@b FROM t -- @no\nWHERE a = @first AND @@script.job_id = r'@no' LIMIT @limit OFFSET @offset");

        Assert.Multiple(() =>
        {
            Assert.That(Names(query), Is.EqualTo("@first,@from,@b,@limit,@offset"));
            Assert.That(query.Parameters.Keys, Is.EqualTo(new[] { "@first", "@from", "@b", "@limit", "@offset" }));
            Assert.That(query.FetchClause.Clause, Is.EqualTo("@limit"));
            Assert.That(query.OffsetClause.Clause, Is.EqualTo("@offset"));
        });
    }

    [Test]
    public void Parse_PositionalParameters_AreListedAsOftenAsTheyCome()
    {
        var query = QueryBreakdown.Parse("SELECT '?' FROM t WHERE a = ? AND b = ? LIMIT ?");

        Assert.Multiple(() =>
        {
            Assert.That(Names(query), Is.EqualTo("?,?,?"));
            Assert.That(query.Parameters.Keys, Is.EqualTo(new[] { "?" }));
        });
    }

    // #219: what comes after the operator isn't the first query's.
    [TestCase("UNION ALL SELECT b FROM u WHERE b > 1 GROUP BY b")]
    [TestCase("UNION DISTINCT (SELECT b FROM u ORDER BY b LIMIT 1) UNION ALL SELECT c FROM v WHERE c = 1")]
    [TestCase("INTERSECT DISTINCT SELECT b FROM u")]
    [TestCase("EXCEPT DISTINCT SELECT * EXCEPT (x) FROM u")]
    [TestCase("FULL OUTER UNION ALL BY NAME SELECT b FROM u")]
    [TestCase("INNER UNION ALL CORRESPONDING SELECT b FROM u")]
    public void Parse_SetOperation_HasItsOwnClause(string operation)
    {
        var query = QueryBreakdown.Parse($"SELECT * EXCEPT (x) FROM t GROUP BY a {operation} ORDER BY a LIMIT 3");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("* EXCEPT (x)"));
            Assert.That(query.FromClause.Clause, Is.EqualTo("t"));
            Assert.That(query.IsUsingWhereClause, Is.False);
            Assert.That(query.GroupByClause.Clause, Is.EqualTo("a"));
            Assert.That(query.SetOperationClause.Clause, Is.EqualTo(operation));
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("a"));
            Assert.That(Written(query), Does.EndWith($"     a\n{operation}\nORDER BY \n     a\nLIMIT 3\n"));
        });
    }

    // #218: the query starts at its WITH, not at the SELECT in the CTE.
    [Test]
    public void Parse_WithAfterDeclareAndSet_IsReadWhole()
    {
        const string sql = "DECLARE d INT64 DEFAULT 1; SET d = 2; WITH RECURSIVE a AS (SELECT 1 AS n UNION ALL SELECT n + 1 FROM a WHERE n < 3), "
            + "b AS (SELECT n FROM a) SELECT n FROM b WHERE n > d";

        var query = QueryBreakdown.Parse(sql);

        Assert.Multiple(() =>
        {
            Assert.That(query.SetupClauses, Is.EqualTo(new[] { "DECLARE d INT64 DEFAULT 1;", "SET d = 2;" }));
            Assert.That(query.GetWithClauseValue(), Does.StartWith("RECURSIVE a AS (").And.EndsWith("b AS (SELECT n FROM a)"));
            Assert.That(query.SelectClause.Clause, Is.EqualTo("n"));
            Assert.That(query.FromClause.Clause, Is.EqualTo("b"));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("n > d"));
            Assert.That(OneLine(query.GetSql()), Is.EqualTo(sql));
            Assert.That(query.RawSql, Is.EqualTo(sql));
        });
    }

    [Test]
    public void Parse_CommentBeforeWith_IsKept()
        => Assert.That(
            Written(QueryBreakdown.Parse("-- top\nWITH a AS (SELECT 1 AS n) -- main\nSELECT n FROM a")),
            Is.EqualTo("-- top\nWITH \n     a AS (SELECT 1 AS n) -- main\nSELECT \n     n\nFROM \n     a\n"));

    [Test]
    public void Parse_CreateAsSelectAndDrop_AreSetupAndFinish()
    {
        var query = QueryBreakdown.Parse("CREATE TABLE d.t PARTITION BY day OPTIONS(x = 1) AS SELECT day FROM s; DROP TABLE s;");

        Assert.Multiple(() =>
        {
            Assert.That(query.SetupClauses, Is.EqualTo(new[] { "CREATE TABLE d.t PARTITION BY day OPTIONS(x = 1) AS" }));
            Assert.That(query.FromClause.Clause, Is.EqualTo("s"));
            Assert.That(query.FinishClauses.Cast<string>(), Is.EqualTo(new[] { "DROP TABLE s" }));
        });
    }

    [TestCase("FROM t |> WHERE a > 1 |> SELECT a")]
    [TestCase("SELECT a FROM t |> WHERE a > 1")]
    [TestCase("WITH c AS (SELECT 1 AS a) FROM c |> SELECT a")]
    [TestCase("(SELECT 1) UNION ALL SELECT 2")]
    [TestCase("WITH c AS (SELECT 1 AS a) (SELECT a FROM c) UNION ALL SELECT 2")]
    [TestCase("SELECT a WHERE b = 1 FROM t")]
    [TestCase("SELECT FROM t")]
    [TestCase("CREATE TABLE t (a INT64)")]
    [TestCase("SELECT 1; SELECT 2")]
    [TestCase("DROP TABLE t")]
    [TestCase("UPDATE t SET a = 1 WHERE TRUE")]
    [TestCase("-- only a comment")]
    [TestCase(" ")]
    public void TryParse_WhatItCannotRead_IsRefused(string sql)
    {
        Assert.Multiple(() =>
        {
            Assert.That(QueryBreakdown.TryParse(sql, out _), Is.False);
            Assert.That(() => QueryBreakdown.Parse(sql), Throws.InstanceOf<Exception>());
        });
    }

    [Test]
    public void Parse_PipesInASubquery_AreKept()
        => Assert.That(
            QueryBreakdown.Parse("SELECT a FROM (FROM t |> SELECT a) WHERE a > 1").FromClause.Clause,
            Is.EqualTo("(FROM t |> SELECT a)"));

    [Test]
    public void Clone_CopiesTheOwnClauses()
    {
        var query = QueryBreakdown.Parse("SELECT a FROM t QUALIFY x = 1 WINDOW w AS () UNION ALL SELECT 1");

        var clone = (QueryBreakdown)query.Clone();
        clone.QualifyClause.Clause = "x = 2";
        clone.WindowClause.Clause = string.Empty;
        clone.SetOperationClause.Clause = string.Empty;

        Assert.Multiple(() =>
        {
            Assert.That(Written(query), Does.Contain("x = 1").And.Contain("w AS ()").And.Contain("UNION ALL SELECT 1"));
            Assert.That(Written(clone), Is.EqualTo("SELECT \n     a\nFROM \n     t\nQUALIFY \n     x = 2\n"));
        });
    }
}
