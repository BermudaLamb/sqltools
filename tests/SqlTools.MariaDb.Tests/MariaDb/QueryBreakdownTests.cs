using SqlTools.Breakdowns.MariaDb;

namespace SqlTools.MariaDb.Tests;

/// <summary>
/// #179: MariaDB SELECT breakdowns: what MariaDB has and MySQL doesn't.
/// </summary>
[TestFixture]
public class QueryBreakdownTests
{
    private static string Sql(QueryBreakdown query) => query.GetSql(includeSetupFinish: false).ReplaceLineEndings("\n");

    [Test]
    public void Parse_OffsetFetch_IsThePaging_AndIsWrittenBack()
    {
        var query = QueryBreakdown.Parse("SELECT id FROM t ORDER BY id OFFSET 5 ROWS FETCH NEXT 10 ROWS ONLY;");

        Assert.Multiple(() =>
        {
            Assert.That(query.FromClause.Clause, Is.EqualTo("t"));
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("id"));
            Assert.That(query.OffsetClause.Clause, Is.EqualTo("5"));
            Assert.That(query.FetchClause.Clause, Is.EqualTo("10"));
            Assert.That(query.IsOffsetFetchPaging, Is.True);
            Assert.That(query.IsWithTies, Is.False);
            Assert.That(Sql(query), Is.EqualTo("SELECT \n     id\nFROM \n     t\nORDER BY \n     id\nOFFSET 5 ROWS FETCH FIRST 10 ROWS ONLY\n"));
        });
    }

    [Test]
    public void Parse_WithTies_IsKept()
    {
        var query = QueryBreakdown.Parse("SELECT id FROM t ORDER BY id FETCH FIRST 3 ROWS WITH TIES");

        Assert.Multiple(() =>
        {
            Assert.That(query.IsWithTies, Is.True);
            Assert.That(query.IsUsingOffsetClause, Is.False);
            Assert.That(Sql(query), Does.EndWith("ORDER BY \n     id\nFETCH FIRST 3 ROWS WITH TIES\n"));
        });
    }

    [TestCase("OFFSET 5 ROWS", "5", "", "OFFSET 5 ROWS")]
    [TestCase("OFFSET n ROWS", "n", "", "OFFSET n ROWS")]
    [TestCase("FETCH FIRST ROW ONLY", "", "1", "FETCH FIRST 1 ROWS ONLY")]
    [TestCase("offset ? row fetch next ? row only", "?", "?", "OFFSET ? ROWS FETCH FIRST ? ROWS ONLY")]
    public void Parse_PartsOfOffsetFetch_WithoutOrderBy(string paging, string offset, string fetch, string written)
    {
        var query = QueryBreakdown.Parse($"SELECT id FROM t {paging}");

        Assert.Multiple(() =>
        {
            Assert.That(query.FromClause.Clause, Is.EqualTo("t"));
            Assert.That(query.OffsetClause.Clause, Is.EqualTo(offset));
            Assert.That(query.FetchClause.Clause, Is.EqualTo(fetch));
            Assert.That(Sql(query), Does.EndWith($"FROM \n     t\n{written}\n"));
        });
    }

    [Test]
    public void Parse_CommentInOffsetFetch_GoesToTheOffset()
    {
        var query = QueryBreakdown.Parse("SELECT id FROM t OFFSET 2 ROWS -- skip\nFETCH FIRST 1 ROW ONLY");

        Assert.Multiple(() =>
        {
            Assert.That(query.OffsetClause.Comment, Is.EqualTo("-- skip"));
            Assert.That(Sql(query), Does.EndWith("-- skip\nOFFSET 2 ROWS FETCH FIRST 1 ROWS ONLY\n"));
        });
    }

    [Test]
    public void Parse_ColumnNamedOffset_IsNotPaging()
    {
        var query = QueryBreakdown.Parse("SELECT id FROM t ORDER BY offset, id");

        Assert.Multiple(() =>
        {
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("offset, id"));
            Assert.That(query.IsOffsetFetchPaging, Is.False);
        });
    }

    [Test]
    public void Parse_FetchMariaDbDoesNotHave_StaysInTheText()
    {
        var query = QueryBreakdown.Parse("SELECT id FROM t FETCH FIRST 2 ROWS");

        Assert.Multiple(() =>
        {
            Assert.That(query.IsOffsetFetchPaging, Is.False);
            Assert.That(query.FromClause.Clause, Does.StartWith("t").And.EndWith("FETCH FIRST 2 ROWS"));
        });
    }

    [Test]
    public void Parse_Limit_IsWrittenAsLimit() =>
        Assert.That(Sql(QueryBreakdown.Parse("SELECT id FROM t LIMIT 5, 10")), Is.EqualTo("SELECT \n     id\nFROM \n     t\nLIMIT 10 OFFSET 5\n"));

    [Test]
    public void Parse_RowsExamined_IsApartFromTheLimit()
    {
        var query = QueryBreakdown.Parse("SELECT id FROM t WHERE a = 1 LIMIT 5, 10 ROWS EXAMINED 1000");
        var again = QueryBreakdown.Parse(query.GetSql());

        Assert.Multiple(() =>
        {
            Assert.That(query.OffsetClause.Clause, Is.EqualTo("5"));
            Assert.That(query.FetchClause.Clause, Is.EqualTo("10"));
            Assert.That(query.RowsExaminedClause.Clause, Is.EqualTo("1000"));
            Assert.That(Sql(query), Does.EndWith("WHERE \n     a = 1\nLIMIT 10 OFFSET 5\nROWS EXAMINED 1000\n"));
            Assert.That(Sql(again), Is.EqualTo(Sql(query)));
        });
    }

    [Test]
    public void Parse_RowsExaminedAlone()
    {
        var query = QueryBreakdown.Parse("SELECT id FROM t LIMIT ROWS EXAMINED 1000");

        Assert.Multiple(() =>
        {
            Assert.That(query.IsUsingFetchClause, Is.False);
            Assert.That(query.RowsExaminedClause.Clause, Is.EqualTo("1000"));
            Assert.That(Sql(query), Does.EndWith("FROM \n     t\nLIMIT ROWS EXAMINED 1000\n"));
        });
    }

    [TestCase("FOR UPDATE")]
    [TestCase("FOR UPDATE SKIP LOCKED")]
    [TestCase("LOCK IN SHARE MODE WAIT 5")]
    public void Parse_Lock_IsApartFromTheOthers(string clause)
    {
        var query = QueryBreakdown.Parse($"SELECT id FROM t WHERE a = 1 {clause}");
        var paged = QueryBreakdown.Parse($"SELECT id FROM t LIMIT 1 {clause}");

        Assert.Multiple(() =>
        {
            Assert.That(query.WhereClause.Clause, Is.EqualTo("a = 1"));
            Assert.That(query.LockClause.Clause, Is.EqualTo(clause));
            Assert.That(paged.FetchClause.Clause, Is.EqualTo("1"));
            Assert.That(Sql(paged), Does.EndWith($"LIMIT 1\n{clause}\n"));
        });
    }

    [Test]
    public void Parse_SetOperations_AreApartFromTheFirstQuery_AndOrderByIsTheWholeQuerys()
    {
        var query = QueryBreakdown.Parse(
            "SELECT a FROM t WHERE a > 1 INTERSECT ALL SELECT b FROM s WHERE b < 9 EXCEPT SELECT c FROM u GROUP BY c ORDER BY a LIMIT 3");

        Assert.Multiple(() =>
        {
            Assert.That(query.WhereClause.Clause, Is.EqualTo("a > 1"));
            Assert.That(query.SetOperationClause.Clause, Is.EqualTo("INTERSECT ALL SELECT b FROM s WHERE b < 9 EXCEPT SELECT c FROM u GROUP BY c"));
            Assert.That(query.IsUsingGroupByClause, Is.False);
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("a"));
            Assert.That(Sql(query), Is.EqualTo(
                "SELECT \n     a\nFROM \n     t\nWHERE \n     a > 1\n"
                + "INTERSECT ALL SELECT b FROM s WHERE b < 9 EXCEPT SELECT c FROM u GROUP BY c\nORDER BY \n     a\nLIMIT 3\n"));
        });
    }

    [Test]
    public void Parse_SetOperationWithABracketedQuery_KeepsItsOrderByInIt()
    {
        var query = QueryBreakdown.Parse("SELECT a FROM t UNION (SELECT b FROM s ORDER BY b LIMIT 1)");

        Assert.Multiple(() =>
        {
            Assert.That(query.SetOperationClause.Clause, Is.EqualTo("UNION (SELECT b FROM s ORDER BY b LIMIT 1)"));
            Assert.That(query.IsUsingOrderByClause, Is.False);
            Assert.That(query.IsUsingFetchClause, Is.False);
        });
    }

    [Test]
    public void TryParse_QueryThatStartsWithABracket_Fails()
    {
        var parsed = QueryBreakdown.TryParse("(SELECT 1) UNION SELECT 2", out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(error, Is.EqualTo("A query that starts with a bracket isn't read."));
        });
    }

    [Test]
    public void Parse_Parameters_AreListedInOrder_InEveryPart()
    {
        var query = QueryBreakdown.Parse("SELECT a FROM t WHERE x = ? UNION SELECT b FROM s WHERE y = @y OFFSET ? ROWS");

        Assert.That(query.ParameterList.Select(p => p.Name), Is.EqualTo(new[] { "?", "@y", "?" }));
    }

    [TestCase("AS OF TIMESTAMP '2024-01-01'")]
    [TestCase("BETWEEN '2023-01-01' AND '2024-01-01'")]
    [TestCase("FROM '2023-01-01' TO '2024-01-01'")]
    [TestCase("ALL")]
    public void Parse_ForSystemTime_StaysWithItsTable(string period)
    {
        var query = QueryBreakdown.Parse($"SELECT * FROM t FOR SYSTEM_TIME {period} WHERE id = 1 FOR UPDATE");

        Assert.Multiple(() =>
        {
            Assert.That(query.FromClause.Clause, Is.EqualTo($"t FOR SYSTEM_TIME {period}"));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("id = 1"));
            Assert.That(query.LockClause.Clause, Is.EqualTo("FOR UPDATE"));
        });
    }

    [Test]
    public void Parse_Sequences_StayInTheSelect()
    {
        var query = QueryBreakdown.Parse("SELECT NEXT VALUE FOR s, NEXTVAL(s), LASTVAL(s)");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("NEXT VALUE FOR s, NEXTVAL(s), LASTVAL(s)"));
            Assert.That(query.LockClause.Clause, Is.Empty);
        });
    }

    [Test]
    public void Parse_MariaDbComment_IsCode()
    {
        var query = QueryBreakdown.Parse("SELECT /*M!100100 SQL_NO_CACHE */ id /* key */ FROM t");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("/*M!100100 SQL_NO_CACHE */ id"));
            Assert.That(query.SelectClause.Comment, Is.EqualTo("/* key */"));
        });
    }

    [Test]
    public void Parse_StringWithAnEscapedQuote_KeepsItsSpaces() =>
        Assert.That(QueryBreakdown.Parse("SELECT 'it\\'s  two' FROM t").SelectClause.Clause, Is.EqualTo("'it\\'s  two'"));

    [Test]
    public void Parse_SetStatement_IsASetupClause_WhenAWithFollowsToo()
    {
        var query = QueryBreakdown.Parse("# quick\nSET STATEMENT max_statement_time = 1 FOR WITH a AS (SELECT 1 AS n) SELECT n FROM a");

        Assert.Multiple(() =>
        {
            Assert.That(query.SetupClauses, Is.EqualTo(new[] { "# quick\nSET STATEMENT max_statement_time = 1 FOR" }));
            Assert.That(query.GetWithClauseValue(), Is.EqualTo("a AS (SELECT 1 AS n)"));
            Assert.That(query.SelectClause.Clause, Is.EqualTo("n"));
        });
    }

    [Test]
    public void Parse_AnotherSet_IsASetupClause() =>
        Assert.That(QueryBreakdown.Parse("SET @a = 1; SELECT @a").SetupClauses, Is.EqualTo(new[] { "SET @a = 1;" }));

    [Test]
    public void TryParse_StoredProgram_IsNotItsSelect()
    {
        var parsed = QueryBreakdown.TryParse("CREATE OR REPLACE PROCEDURE p() BEGIN SELECT 1; END", out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(error, Is.EqualTo("SQL statement must start with WITH or SELECT."));
        });
    }

    [Test]
    public void GetSql_BuiltInCode_WritesTiesAndTheLockWithItsComment()
    {
        var query = new QueryBreakdown("a", "t", "b = 1", "a") { IsWithTies = true };
        query.FetchClause.Clause = "2";
        query.LockClause.Clause = "FOR UPDATE";
        query.LockClause.Comment = "-- hold";

        Assert.That(Sql(query), Is.EqualTo(
            "SELECT \n     a\nFROM \n     t\nWHERE \n     b = 1\nORDER BY \n     a\nFETCH FIRST 2 ROWS WITH TIES\n-- hold\nFOR UPDATE\n"));
    }

    [Test]
    public void GetSql_OffsetFetchWithoutCounts_WritesNoPaging() =>
        Assert.That(Sql(new QueryBreakdown("a", "t") { IsOffsetFetchPaging = true }), Is.EqualTo("SELECT \n     a\nFROM \n     t\n"));

    [Test]
    public void Clone_HasItsOwnClauses()
    {
        var query = QueryBreakdown.Parse("SELECT a FROM t EXCEPT SELECT b FROM s LIMIT 1 ROWS EXAMINED 9 FOR UPDATE");

        var clone = (QueryBreakdown)query.Clone();
        var before = clone.GetSql();
        query.SetOperationClause.Clause = "UNION SELECT 1";
        query.RowsExaminedClause.Clause = "8";
        query.LockClause.Clause = string.Empty;

        Assert.Multiple(() =>
        {
            Assert.That(clone.GetSql(), Is.EqualTo(before));
            Assert.That(clone.LockClause.Clause, Is.EqualTo("FOR UPDATE"));
        });
    }

    [Test]
    public void Parse_Blank_Throws() => Assert.That(() => QueryBreakdown.Parse(" "), Throws.ArgumentNullException);

    [Test]
    public void TryParse_TwoArguments_Parses() => Assert.That(QueryBreakdown.TryParse("SELECT 1", out _), Is.True);
}
