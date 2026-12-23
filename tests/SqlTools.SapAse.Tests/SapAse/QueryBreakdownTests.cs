using SqlTools.Breakdowns.SapAse;
using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.SapAse.Tests.SapAse;

/// <summary>
/// #183: SAP ASE's queries: T-SQL's clauses, TOP and ROWS LIMIT paging, COMPUTE, the options after ORDER BY, the old
/// outer joins, and what ASE shares with SQL Server.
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
            "SELECT region, SUM(amount) AS total FROM sales s WHERE s.year = @year GROUP BY region HAVING SUM(amount) > 0 ORDER BY region");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("region, SUM(amount) AS total"));
            Assert.That(query.FromClause.Clause, Is.EqualTo("sales s"));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("s.year = @year"));
            Assert.That(query.GroupByClause.Clause, Is.EqualTo("region"));
            Assert.That(query.HavingClause.Clause, Is.EqualTo("SUM(amount) > 0"));
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("region"));
            Assert.That(query.Parameters.Keys, Is.EqualTo(new[] { "@year" }));
            Assert.That(query.Notes, Is.Empty);
        }
    }

    [Test]
    public void Parse_Top_IsTheRowCountAndIsWrittenBack()
    {
        var query = QueryBreakdown.Parse("SELECT TOP 10 name FROM users ORDER BY created DESC");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.FetchClause.Clause, Is.EqualTo("10"));
            Assert.That(query.SelectClause.Clause, Is.EqualTo("name"));
            Assert.That(query.IsRowsLimitPaging, Is.False);
            Assert.That(Written(query), Is.EqualTo("SELECT \n     TOP 10 name\nFROM \n     users\nORDER BY \n     created DESC\n"));
        }
    }

    [Test]
    public void Parse_DistinctTop_KeepsDistinctBeforeTop()
    {
        var query = QueryBreakdown.Parse("SELECT DISTINCT TOP 5 city FROM customers");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.FetchClause.Clause, Is.EqualTo("5"));
            Assert.That(query.SelectClause.Clause, Is.EqualTo("DISTINCT city"));
            Assert.That(OneLine(Written(query)), Does.StartWith("SELECT DISTINCT TOP 5 city FROM"));
        }
    }

    [Test]
    public void GetSql_TopWithACommentOnTheColumns_GoesAfterTheComment()
    {
        var query = new QueryBreakdown("-- who\nname", "users");
        query.FetchClause = 3;

        Assert.That(Written(query), Is.EqualTo("SELECT \n     -- who\n     TOP 3 name\nFROM \n     users\n"));
    }

    [Test]
    public void GetSql_RowCountWithoutOffset_IsTop()
    {
        var query = new QueryBreakdown("id", "t");
        query.FetchClause = 5;

        Assert.That(OneLine(Written(query)), Is.EqualTo("SELECT TOP 5 id FROM t"));
    }

    [Test]
    public void GetSql_OffsetWithoutRowCount_IsRowsLimitOfEveryRow()
    {
        var query = new QueryBreakdown("id", "t", orderByClause: "id");
        query.OffsetClause = 20;

        Assert.That(OneLine(Written(query)), Does.EndWith("ORDER BY id ROWS LIMIT 2147483647 OFFSET 20"));
    }

    [TestCase("SELECT id FROM t ORDER BY id ROWS LIMIT 10", "10", "")]
    [TestCase("SELECT id FROM t ORDER BY id ROWS LIMIT 10 OFFSET 20", "10", "20")]
    [TestCase("SELECT id FROM t ORDER BY id rows limit @n offset @skip", "@n", "@skip")]
    public void Parse_RowsLimit_IsTheRowCountAndOffset(string sql, string limit, string offset)
    {
        var query = QueryBreakdown.Parse(sql);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.FetchClause.Clause, Is.EqualTo(limit));
            Assert.That(query.OffsetClause.Clause ?? string.Empty, Is.EqualTo(offset));
            Assert.That(query.IsRowsLimitPaging, Is.True);
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("id"));
            Assert.That(query.Notes, Has.Some.Contains("16.0 SP03"));
            Assert.That(OneLine(Written(query)), Does.EndWith(offset.Length == 0 ? $"ROWS LIMIT {limit}" : $"ROWS LIMIT {limit} OFFSET {offset}"));
        }
    }

    [Test]
    public void Parse_TopAndRowsLimit_IsRefused()
    {
        var isRead = QueryBreakdown.TryParse("SELECT TOP 5 id FROM t ROWS LIMIT 10", out _, out var error);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(isRead, Is.False);
            Assert.That(error, Does.Contain("TOP and ROWS LIMIT"));
        }
    }

    [Test]
    public void Parse_ComputeBy_IsAClauseOfItsOwn()
    {
        var query = QueryBreakdown.Parse("SELECT region, amount FROM sales ORDER BY region COMPUTE SUM(amount) BY region COMPUTE SUM(amount)");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.ComputeClause.Clause, Is.EqualTo("COMPUTE SUM(amount) BY region COMPUTE SUM(amount)"));
            Assert.That(query.IsUsingComputeClause, Is.True);
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("region"));
            Assert.That(Written(query), Does.EndWith("ORDER BY \n     region\nCOMPUTE SUM(amount) BY region COMPUTE SUM(amount)\n"));
        }
    }

    [TestCase("SELECT id FROM t WHERE id = 1 FOR UPDATE", "FOR UPDATE", "id = 1")]
    [TestCase("SELECT id FROM t FOR UPDATE OF name", "FOR UPDATE OF name", "")]
    [TestCase("SELECT id FROM t ORDER BY id AT ISOLATION READ UNCOMMITTED", "AT ISOLATION READ UNCOMMITTED", "")]
    [TestCase("SELECT id FROM t FOR READ ONLY", "FOR READ ONLY", "")]
    [TestCase("SELECT id FROM t FOR BROWSE", "FOR BROWSE", "")]
    [TestCase("SELECT id FROM t PLAN '(t_scan t)'", "PLAN '(t_scan t)'", "")]
    public void Parse_OptionsAfterTheClauses_AreKeptAsWritten(string sql, string options, string where)
    {
        var query = QueryBreakdown.Parse(sql);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.OptionsClause.Clause, Is.EqualTo(options));
            Assert.That(query.WhereClause.Clause ?? string.Empty, Is.EqualTo(where));
            Assert.That(OneLine(Written(query)), Does.EndWith(options));
        }
    }

    [Test]
    public void Parse_RowsLimitComputeAndOptions_AreWrittenInASEsOrder()
    {
        var query = QueryBreakdown.Parse("SELECT a FROM t ORDER BY a ROWS LIMIT 5 COMPUTE COUNT(a) AT ISOLATION 1");

        Assert.That(OneLine(Written(query)), Does.EndWith("ORDER BY a ROWS LIMIT 5 COMPUTE COUNT(a) AT ISOLATION 1"));
    }

    [TestCase("SELECT c.name, o.id FROM customers c, orders o WHERE c.id *= o.customer_id", "c.id *= o.customer_id")]
    [TestCase("SELECT c.name, o.id FROM customers c, orders o WHERE o.customer_id =* c.id AND c.active = 1", "o.customer_id =* c.id AND c.active = 1")]
    public void Parse_OldOuterJoins_AreKeptAsWrittenWithANote(string sql, string where)
    {
        var query = QueryBreakdown.Parse(sql);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.WhereClause.Clause, Is.EqualTo(where));
            Assert.That(query.Notes, Has.Count.EqualTo(1));
            Assert.That(query.Notes[0], Does.Contain("*=").And.Contain("kept as written"));
            Assert.That(OneLine(Written(query)), Does.EndWith($"WHERE {where}"));
        }
    }

    [Test]
    public void Parse_OldOuterJoinWithAnAnsiJoin_IsRefused()
    {
        var isRead = QueryBreakdown.TryParse(
            "SELECT * FROM a JOIN b ON b.id = a.id, c WHERE a.x *= c.x", out _, out var error);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(isRead, Is.False);
            Assert.That(error, Does.Contain("11041"));
        }
    }

    [Test]
    public void Parse_WhatAseSharesWithSqlServer_IsReadAsWritten()
    {
        const string Select = "ISNULL(c.nickname, c.name) + ' ' + c.surname AS full_name, CONVERT(varchar(10), c.joined, 101) AS joined, "
            + "DATEDIFF(day, c.joined, GETDATE()) AS days";
        const string Where = "c.joined > DATEADD(month, -6, GETDATE()) AND c.region = @region";
        var query = QueryBreakdown.Parse($"SELECT {Select} FROM #customers c WHERE {Where}");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo(Select));
            Assert.That(query.FromClause.Clause, Is.EqualTo("#customers c"));
            Assert.That(query.WhereClause.Clause, Is.EqualTo(Where));
            Assert.That(query.Parameters.Keys, Is.EqualTo(new[] { "@region" }));
            Assert.That(query.GetTableNames(), Is.EqualTo(new[] { "#customers" }));
        }
    }

    [Test]
    public void Parse_GlobalVariable_IsNotAParameter()
    {
        var query = QueryBreakdown.Parse("SELECT @@rowcount AS n, @@spid AS spid, @x AS x");

        Assert.That(query.Parameters.Keys, Is.EqualTo(new[] { "@x" }));
    }

    [Test]
    public void Parse_PipesJoinStrings_TooAsInAse()
    {
        var query = QueryBreakdown.Parse("SELECT first || ' ' || last AS name FROM people");

        Assert.That(query.SelectClause.Clause, Is.EqualTo("first || ' ' || last AS name"));
    }

    [Test]
    public void Parse_SelectInto_KeepsTheTempTable()
    {
        var query = QueryBreakdown.Parse("SELECT id, name INTO #recent FROM users WHERE created > @since");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(OneLine(Written(query)), Does.Contain("INTO #recent"));
            Assert.That(query.FromClause.Clause, Is.EqualTo("users"));
            Assert.That(query.Parameters.Keys, Is.EqualTo(new[] { "@since" }));
        }
    }

    [TestCase("SELECT \"order id\", [unit price] FROM \"order lines\"", "\"order id\", [unit price]", "\"order lines\"")]
    [TestCase("SELECT [from], \"where\" FROM [select] WHERE [from] = 'FROM x'", "[from], \"where\"", "[select]")]
    public void Parse_QuotedNames_AreNames(string sql, string select, string from)
    {
        var query = QueryBreakdown.Parse(sql);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo(select));
            Assert.That(query.FromClause.Clause, Is.EqualTo(from));
        }
    }

    [Test]
    public void Parse_SetupAndCleanup_WithoutSemicolons_AreTheirClauses()
    {
        var query = QueryBreakdown.Parse(
            "DECLARE @since datetime\nSET @since = DATEADD(day, -7, GETDATE())\nSELECT id FROM orders WHERE placed > @since\nDROP TABLE #work");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.SetupClauses, Is.EqualTo(new[] { "DECLARE @since datetime", "SET @since = DATEADD(day, -7, GETDATE())" }));
            Assert.That(query.FinishClauses, Is.EqualTo(new[] { "DROP TABLE #work" }));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("placed > @since"));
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

    [Test]
    public void Parse_UnionAll_TheOtherQueriesAreTheSetOperation()
    {
        var query = QueryBreakdown.Parse("SELECT a FROM t UNION ALL SELECT b FROM u ORDER BY 1 COMPUTE COUNT(a)");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.FromClause.Clause, Is.EqualTo("t"));
            Assert.That(query.SetOperationClause.Clause, Does.Contain("UNION ALL").And.Contain("u"));
            Assert.That(query.ComputeClause.Clause, Is.EqualTo("COMPUTE COUNT(a)"));
        }
    }

    [Test]
    public void Clone_CopiesComputeOptionsAndNotes()
    {
        var query = QueryBreakdown.Parse("SELECT a FROM t, u WHERE t.id *= u.id ORDER BY a COMPUTE COUNT(a) FOR READ ONLY");
        var clone = (QueryBreakdown)query.Clone();
        clone.ComputeClause.Clause = "COMPUTE SUM(a)";
        clone.OptionsClause.Clause = "AT ISOLATION 0";

        using (Assert.EnterMultipleScope())
        {
            Assert.That(clone, Is.TypeOf<QueryBreakdown>());
            Assert.That(clone.Notes, Is.EqualTo(query.Notes).And.Count.EqualTo(1));
            Assert.That(query.ComputeClause.Clause, Is.EqualTo("COMPUTE COUNT(a)"));
            Assert.That(query.OptionsClause.Clause, Is.EqualTo("FOR READ ONLY"));
        }
    }

    [Test]
    public void GetSql_CteAddedInCode_IsRefused()
    {
        var query = QueryBreakdown.Parse("SELECT id FROM c");
        query.AddWithClause("c", QueryBreakdown.Parse("SELECT id FROM t"));

        Assert.That(() => query.GetSql(), Throws.InstanceOf<NotSupportedException>().With.Message.Contains("common table expressions"));
    }

    [TestCase("'it''s  x'")]
    [TestCase("[a  b]")]
    [TestCase("\"my  column\"")]
    [TestCase("'C:\\'")]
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
    public void Parse_QueryAsBaseType_IsAseQuery()
    {
        SqlBreakdownBase query = QueryBreakdown.Parse("SELECT 1");

        Assert.That(query, Is.TypeOf<QueryBreakdown>());
    }
}
