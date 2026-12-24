using SqlTools.Breakdowns.SqlAnywhere;
using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.SqlAnywhere.Tests.SqlAnywhere;

/// <summary>
/// #184: SQL Anywhere's queries: T-SQL's clauses, TOP n START AT m, FIRST and LIMIT, the options after ORDER BY, CTEs
/// and window functions, the joins and functions it has, and the parameters of each dialect.
/// </summary>
[TestFixture]
public class QueryBreakdownTests
{
    private static string Written(QueryBreakdown query) => query.GetSql(includeSetupFinish: false).ReplaceLineEndings("\n");

    private static string OneLine(string sql) => string.Join(' ', sql.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    [Test]
    public void Parse_Clauses_AreEachInTheirPlace()
    {
        var query = QueryBreakdown.Parse(
            "SELECT region, SUM(amount) AS total FROM sales s WHERE s.year = :year GROUP BY region HAVING SUM(amount) > 0 ORDER BY region");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("region, SUM(amount) AS total"));
            Assert.That(query.FromClause.Clause, Is.EqualTo("sales s"));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("s.year = :year"));
            Assert.That(query.GroupByClause.Clause, Is.EqualTo("region"));
            Assert.That(query.HavingClause.Clause, Is.EqualTo("SUM(amount) > 0"));
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("region"));
            Assert.That(query.Parameters.Keys, Is.EqualTo(new[] { ":year" }));
            Assert.That(query.Syntax, Is.EqualTo(SqlAnywhereSyntax.Watcom));
            Assert.That(query.Notes, Is.Empty);
        }
    }

    [Test]
    public void Parse_TopStartAt_IsTheRowCountAndTheRowsSkipped()
    {
        var query = QueryBreakdown.Parse("SELECT TOP 10 START AT 21 name FROM users ORDER BY created DESC");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.FetchClause.Clause, Is.EqualTo("10"));
            Assert.That(query.OffsetClause.Clause, Is.EqualTo("20"));
            Assert.That(query.SelectClause.Clause, Is.EqualTo("name"));
            Assert.That(query.RowLimit, Is.EqualTo(SqlAnywhereRowLimit.Top));
            Assert.That(Written(query), Is.EqualTo("SELECT \n     TOP 10 START AT 21 name\nFROM \n     users\nORDER BY \n     created DESC\n"));
        }
    }

    [Test]
    public void Parse_DistinctTop_KeepsDistinctBeforeTop()
    {
        var query = QueryBreakdown.Parse("SELECT DISTINCT TOP 5 city FROM customers");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.FetchClause.Clause, Is.EqualTo("5"));
            Assert.That(query.IsUsingOffsetClause, Is.False);
            Assert.That(query.SelectClause.Clause, Is.EqualTo("DISTINCT city"));
            Assert.That(OneLine(Written(query)), Does.StartWith("SELECT DISTINCT TOP 5 city FROM"));
        }
    }

    [Test]
    public void Parse_TopAllStartAt_IsAnOffsetAlone()
    {
        var query = QueryBreakdown.Parse("SELECT TOP ALL START AT 3 id FROM t ORDER BY id");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.IsUsingFetchClause, Is.False);
            Assert.That(query.OffsetClause.Clause, Is.EqualTo("2"));
            Assert.That(OneLine(Written(query)), Is.EqualTo("SELECT TOP ALL START AT 3 id FROM t ORDER BY id"));
        }
    }

    [TestCase("SELECT TOP ? START AT ? id FROM t", "?", "TOP ? START AT ?")]
    [TestCase("SELECT TOP :n START AT :first id FROM t", ":n", "TOP :n START AT :first")]
    public void Parse_TopStartAtVariables_AreWrittenBackAsTheyWere(string sql, string count, string written)
    {
        var query = QueryBreakdown.Parse(sql);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.FetchClause.Clause, Is.EqualTo(count));
            Assert.That(query.OffsetClause.Clause, Does.EndWith(" - 1"));
            Assert.That(OneLine(Written(query)), Is.EqualTo($"SELECT {written} id FROM t"));
        }
    }

    [Test]
    public void Parse_StartAtZero_IsRefused()
    {
        var isRead = QueryBreakdown.TryParse("SELECT TOP 5 START AT 0 id FROM t", out _, out var error);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(isRead, Is.False);
            Assert.That(error, Does.Contain("counts rows from 1"));
        }
    }

    [Test]
    public void Parse_First_IsOneRowAndIsWrittenBack()
    {
        var query = QueryBreakdown.Parse("SELECT FIRST name FROM users ORDER BY created");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.FetchClause.Clause, Is.EqualTo("1"));
            Assert.That(query.RowLimit, Is.EqualTo(SqlAnywhereRowLimit.First));
            Assert.That(query.SelectClause.Clause, Is.EqualTo("name"));
            Assert.That(OneLine(Written(query)), Is.EqualTo("SELECT FIRST name FROM users ORDER BY created"));
        }
    }

    [TestCase("SELECT first, last FROM people", "first, last")]
    [TestCase("SELECT first || ' ' || last AS name FROM people", "first || ' ' || last AS name")]
    [TestCase("SELECT first FROM people", "first")]
    public void Parse_AColumnNamedFirst_IsNotARowLimit(string sql, string select)
    {
        var query = QueryBreakdown.Parse(sql);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo(select));
            Assert.That(query.IsUsingFetchClause, Is.False);
        }
    }

    [TestCase("SELECT id FROM t ORDER BY id LIMIT 10", "10", "", "LIMIT 10")]
    [TestCase("SELECT id FROM t ORDER BY id LIMIT 10 OFFSET 20", "10", "20", "LIMIT 10 OFFSET 20")]
    [TestCase("SELECT id FROM t ORDER BY id LIMIT 20, 10", "10", "20", "LIMIT 10 OFFSET 20")]
    [TestCase("SELECT id FROM t ORDER BY id limit :n offset :skip", ":n", ":skip", "LIMIT :n OFFSET :skip")]
    public void Parse_Limit_IsTheRowCountAndOffset(string sql, string limit, string offset, string written)
    {
        var query = QueryBreakdown.Parse(sql);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.FetchClause.Clause, Is.EqualTo(limit));
            Assert.That(query.OffsetClause.Clause ?? string.Empty, Is.EqualTo(offset));
            Assert.That(query.RowLimit, Is.EqualTo(SqlAnywhereRowLimit.Limit));
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("id"));
            Assert.That(query.Notes, Has.Some.Contains("reserved_keywords"));
            Assert.That(OneLine(Written(query)), Is.EqualTo($"SELECT id FROM t ORDER BY id {written}"));
        }
    }

    [Test]
    public void Parse_LimitWithHostVariables_TheyAreParameters()
    {
        var query = QueryBreakdown.Parse("SELECT id FROM t WHERE a = :a ORDER BY id LIMIT :n OFFSET :skip");

        Assert.That(query.Parameters.Keys, Is.EqualTo(new[] { ":a", ":n", ":skip" }));
    }

    [TestCase("SELECT TOP 5 id FROM t ORDER BY id LIMIT 10")]
    [TestCase("SELECT FIRST id FROM t ORDER BY id LIMIT 10")]
    public void Parse_TopAndLimit_IsRefused(string sql)
    {
        var isRead = QueryBreakdown.TryParse(sql, out _, out var error);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(isRead, Is.False);
            Assert.That(error, Does.Contain("both TOP or FIRST and LIMIT"));
        }
    }

    [Test]
    public void GetSql_RowCountWithoutOffset_IsTop()
    {
        var query = new QueryBreakdown("id", "t");
        query.FetchClause = 5;

        Assert.That(OneLine(Written(query)), Is.EqualTo("SELECT TOP 5 id FROM t"));
    }

    [Test]
    public void GetSql_OffsetWithoutRowCount_IsTopAllStartAt()
    {
        var query = new QueryBreakdown("id", "t", orderByClause: "id");
        query.OffsetClause = 20;

        Assert.That(OneLine(Written(query)), Is.EqualTo("SELECT TOP ALL START AT 21 id FROM t ORDER BY id"));
    }

    [Test]
    public void GetSql_LimitRowLimit_IsWrittenAfterOrderBy()
    {
        var query = new QueryBreakdown("id", "t", orderByClause: "id") { RowLimit = SqlAnywhereRowLimit.Limit };
        query.FetchClause = 5;
        query.OffsetClause = 20;

        Assert.That(OneLine(Written(query)), Is.EqualTo("SELECT id FROM t ORDER BY id LIMIT 5 OFFSET 20"));
    }

    [Test]
    public void GetSql_OffsetThatIsNotANumber_IsWrittenWithLimit()
    {
        var query = new QueryBreakdown("id", "t", orderByClause: "id");
        query.FetchClause = 10;
        query.OffsetClause.Clause = ":skip";

        Assert.That(OneLine(Written(query)), Is.EqualTo("SELECT id FROM t ORDER BY id LIMIT 10 OFFSET :skip"));
    }

    [Test]
    public void GetSql_FirstWithACountOtherThanOne_IsTop()
    {
        var query = new QueryBreakdown("id", "t") { RowLimit = SqlAnywhereRowLimit.First };
        query.FetchClause = 3;

        Assert.That(OneLine(Written(query)), Is.EqualTo("SELECT TOP 3 id FROM t"));
    }

    [Test]
    public void GetSql_TopWithACommentOnTheColumns_GoesAfterTheComment()
    {
        var query = new QueryBreakdown("-- who\nname", "users");
        query.FetchClause = 3;

        Assert.That(Written(query), Is.EqualTo("SELECT \n     -- who\n     TOP 3 name\nFROM \n     users\n"));
    }

    [TestCase("SELECT id FROM t WHERE id = 1 FOR UPDATE", "FOR UPDATE", "id = 1")]
    [TestCase("SELECT id FROM t FOR READ ONLY", "FOR READ ONLY", "")]
    [TestCase("SELECT id, name FROM t FOR XML AUTO", "FOR XML AUTO", "")]
    [TestCase("SELECT id FROM t ORDER BY id OPTION (FORCE OPTIMIZATION)", "OPTION (FORCE OPTIMIZATION)", "")]
    public void Parse_OptionsAfterTheClauses_AreKeptAsWritten(string sql, string options, string where)
    {
        var query = QueryBreakdown.Parse(sql);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.OptionsClause.Clause, Is.EqualTo(options));
            Assert.That(query.IsUsingOptionsClause, Is.True);
            Assert.That(query.WhereClause.Clause ?? string.Empty, Is.EqualTo(where));
            Assert.That(OneLine(Written(query)), Does.EndWith(options));
        }
    }

    [Test]
    public void Parse_LimitAndOptions_AreWrittenInOrder()
    {
        var query = QueryBreakdown.Parse("SELECT a FROM t ORDER BY a LIMIT 5 FOR READ ONLY");

        Assert.That(OneLine(Written(query)), Is.EqualTo("SELECT a FROM t ORDER BY a LIMIT 5 FOR READ ONLY"));
    }

    [Test]
    public void Parse_CteAndWindowFunction_AreRead()
    {
        var query = QueryBreakdown.Parse(
            "WITH totals AS (SELECT region, SUM(amount) AS total FROM sales GROUP BY region) "
            + "SELECT region, total, RANK() OVER (ORDER BY total DESC) AS place FROM totals");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.WithClauses.Select(cte => cte.TableName), Is.EqualTo(new[] { "totals" }));
            Assert.That(query.SelectClause.Clause, Is.EqualTo("region, total, RANK() OVER (ORDER BY total DESC) AS place"));
            Assert.That(query.FromClause.Clause, Is.EqualTo("totals"));
            Assert.That(query.IsUsingOrderByClause, Is.False);
        }
    }

    [Test]
    public void Parse_CteWithTop_TopIsWrittenInTheMainQuery()
    {
        const string Sql = "WITH c AS (SELECT id FROM t) SELECT TOP 3 id FROM c ORDER BY id";
        var query = QueryBreakdown.Parse(Sql);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.FetchClause.Clause, Is.EqualTo("3"));
            Assert.That(OneLine(Written(query)), Is.EqualTo(Sql));
        }
    }

    [TestCase("orders o KEY JOIN customers c")]
    [TestCase("orders NATURAL JOIN customers")]
    [TestCase("customers c CROSS APPLY (SELECT TOP 1 total FROM orders o WHERE o.cid = c.id) o")]
    [TestCase("a FULL OUTER JOIN b ON b.id = a.id")]
    [TestCase("a CROSS JOIN b")]
    public void Parse_Joins_AreKeptAsWritten(string from)
    {
        var query = QueryBreakdown.Parse($"SELECT * FROM {from}");

        Assert.That(query.FromClause.Clause, Is.EqualTo(from));
    }

    [Test]
    public void Parse_WhatBothDialectsHave_IsReadAsWritten()
    {
        const string Select = "ISNULL(nickname, name) + ' ' + surname AS full_name, IFNULL(region, 'none', region) AS region, "
            + "first_name || ' ' || last_name AS name, NOW() AS read_at, CURRENT TIMESTAMP AS stamp";
        const string Where = "joined < CURRENT TIMESTAMP AND \"order id\" > 0 AND [unit price] > 1";
        foreach (var syntax in new[] { SqlAnywhereSyntax.Watcom, SqlAnywhereSyntax.TransactSql })
        {
            var query = QueryBreakdown.Parse($"SELECT {Select} FROM customers WHERE {Where}", syntax);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(query.SelectClause.Clause, Is.EqualTo(Select));
                Assert.That(query.FromClause.Clause, Is.EqualTo("customers"));
                Assert.That(query.WhereClause.Clause, Is.EqualTo(Where));
                Assert.That(query.Syntax, Is.EqualTo(syntax));
            }
        }
    }

    [TestCase(SqlAnywhereSyntax.Watcom, new[] { "?", ":b" })]
    [TestCase(SqlAnywhereSyntax.TransactSql, new[] { "?", "@c" })]
    public void Parse_Parameters_AreTheDialects(SqlAnywhereSyntax syntax, string[] parameters)
    {
        var query = QueryBreakdown.Parse("SELECT id, @@rowcount AS n FROM t WHERE a = ? AND b = :b AND c = @c AND d = '10:30'", syntax);

        Assert.That(query.Parameters.Keys, Is.EqualTo(parameters));
    }

    [Test]
    public void Parse_HostVariableNamedLikeAKeyword_StartsNoClause()
    {
        var query = QueryBreakdown.Parse("SELECT id FROM t WHERE a = :from ORDER BY id");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.FromClause.Clause, Is.EqualTo("t"));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("a = :from"));
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("id"));
        }
    }

    [TestCase(SqlAnywhereSyntax.Watcom, ":since")]
    [TestCase(SqlAnywhereSyntax.TransactSql, "@since")]
    public void AddParameter_IsNamedAsTheDialectWritesIt(SqlAnywhereSyntax syntax, string key)
    {
        var query = new QueryBreakdown("id", "t") { Syntax = syntax };
        query.AddParameter("since", 1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.Parameters.Keys, Is.EqualTo(new[] { key }));
            Assert.That(query.GetParameterValue("since"), Is.EqualTo(1));
        }
    }

    [Test]
    public void Parse_WatcomSetupAndCleanup_EndWithSemicolons()
    {
        var query = QueryBreakdown.Parse(
            "DECLARE since TIMESTAMP;\nSET since = DATEADD(day, -7, NOW());\nSELECT id FROM orders WHERE placed > since;\nDROP TABLE work;");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.SetupClauses, Is.EqualTo(new[] { "DECLARE since TIMESTAMP;", "SET since = DATEADD(day, -7, NOW());" }));
            Assert.That(query.FinishClauses, Is.EqualTo(new[] { "DROP TABLE work" }));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("placed > since"));
            Assert.That(QueryBreakdown.Parse(query.GetSql()).SetupClauses, Has.Count.EqualTo(2));
        }
    }

    [Test]
    public void Parse_TransactSqlSetupAndCleanup_WithoutSemicolons_AreTheirClauses()
    {
        var query = QueryBreakdown.Parse(
            "DECLARE @since datetime\nSET @since = DATEADD(day, -7, GETDATE())\nSELECT id FROM orders WHERE placed > @since\nDROP TABLE #work",
            SqlAnywhereSyntax.TransactSql);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.SetupClauses, Is.EqualTo(new[] { "DECLARE @since datetime", "SET @since = DATEADD(day, -7, GETDATE())" }));
            Assert.That(query.FinishClauses, Is.EqualTo(new[] { "DROP TABLE #work" }));
            Assert.That(query.Parameters.Keys, Is.EqualTo(new[] { "@since" }));
        }
    }

    [Test]
    public void Parse_CommentAboveTheQuery_IsItsComment()
    {
        var query = QueryBreakdown.Parse("-- the open orders\nSELECT id FROM orders WHERE closed IS NULL");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.Comment, Is.EqualTo("-- the open orders"));
            Assert.That(query.GetSql(), Does.Contain("-- the open orders"));
        }
    }

    [TestCase("UNION ALL")]
    [TestCase("INTERSECT")]
    [TestCase("EXCEPT")]
    public void Parse_SetOperations_TheOtherQueriesAreTheSetOperation(string operation)
    {
        var query = QueryBreakdown.Parse($"SELECT a FROM t {operation} SELECT b FROM u ORDER BY 1");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.FromClause.Clause, Is.EqualTo("t"));
            Assert.That(query.SetOperationClause.Clause, Does.StartWith(operation).And.Contain("u"));
        }
    }

    [Test]
    public void Clone_CopiesTheDialectRowLimitOptionsAndNotes()
    {
        var query = QueryBreakdown.Parse("SELECT a FROM t ORDER BY a LIMIT 5 FOR READ ONLY", SqlAnywhereSyntax.TransactSql);
        var clone = (QueryBreakdown)query.Clone();
        clone.OptionsClause.Clause = "FOR UPDATE";

        using (Assert.EnterMultipleScope())
        {
            Assert.That(clone, Is.TypeOf<QueryBreakdown>());
            Assert.That(clone.Syntax, Is.EqualTo(SqlAnywhereSyntax.TransactSql));
            Assert.That(clone.RowLimit, Is.EqualTo(SqlAnywhereRowLimit.Limit));
            Assert.That(clone.Notes, Is.EqualTo(query.Notes).And.Count.EqualTo(1));
            Assert.That(query.OptionsClause.Clause, Is.EqualTo("FOR READ ONLY"));
        }
    }

    [TestCase("'it''s  x'")]
    [TestCase("[a  b]")]
    [TestCase("\"my  column\"")]
    public void GetFormattedSql_StringsAndQuotedNames_AreKeptAsWritten(string text)
    {
        var query = new QueryBreakdown("id", "t");
        query.WhereClause = $"a = {text} and b = 1";

        Assert.That(query.GetFormattedSql().Split('\n', StringSplitOptions.TrimEntries), Does.Contain($"a = {text}").And.Contain("AND b = 1"));
    }

    [Test]
    public void Parse_NotASelect_IsNotRead()
    {
        var isRead = QueryBreakdown.TryParse("UPDATE t SET a = 1", out var query, out var error);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(isRead, Is.False);
            Assert.That(query, Is.Not.Null);
            Assert.That(error, Is.Not.Empty);
        }
    }

    [Test]
    public void Parse_Empty_Throws()
    {
        Assert.That(() => QueryBreakdown.Parse(" "), Throws.ArgumentNullException);
    }

    [Test]
    public void Parse_RawSql_IsTheStatementAsGiven()
    {
        const string Sql = "SELECT TOP 1 id FROM t ";

        Assert.That(QueryBreakdown.Parse(Sql).RawSql, Is.EqualTo(Sql.Trim()));
    }

    [Test]
    public void Parse_DerivedTable_IsInTheFromClause()
    {
        var query = QueryBreakdown.Parse("SELECT x.id FROM (SELECT TOP 3 id FROM t ORDER BY id) x");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.FromClause.Clause, Is.EqualTo("(SELECT TOP 3 id FROM t ORDER BY id) x"));
            Assert.That(query.IsUsingFetchClause, Is.False);
        }
    }

    [Test]
    public void Parse_QueryAsBaseType_IsSqlAnywheresQuery()
    {
        SqlBreakdownBase query = QueryBreakdown.Parse("SELECT 1");

        Assert.That(query, Is.TypeOf<QueryBreakdown>());
    }
}
