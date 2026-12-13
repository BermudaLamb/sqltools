using System.Text.RegularExpressions;
using SqlTools.Breakdowns.SqlServer;
using SqlTools.SqlServer.Utilities;

namespace SqlTools.SqlBreakdown.Tests.SqlServer;

/// <summary>
/// <see cref="SqlServerPagingUtils"/> (#136). The temp table name holds a new GUID on each call,
/// so these tests check the parts of the SQL that do not change.
/// </summary>
[TestFixture]
public class SqlServerPagingUtilsTests
{
    private static QueryBreakdown OrdersQuery()
    {
        var query = new QueryBreakdown("ID, Name", "Orders", "Active = 1", "Name");
        query.SetupClauses.Add("SET NOCOUNT ON");
        query.FinishClauses.Add("SET NOCOUNT OFF");
        return query;
    }

    private static string[] TempTables(string sql)
        => Regex.Matches(sql, "#FINALTABLE[0-9a-f]{32}", RegexOptions.None, TimeSpan.FromSeconds(1))
            .Select(m => m.Value)
            .ToArray();

    #region GetPagingSql

    [Test]
    public void GetPagingSql_Paged_NumbersRowsAndSelectsThePage()
    {
        string sql = SqlServerPagingUtils.GetPagingSql(OrdersQuery(), 2, 10, "Name");

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Contain("SELECT Row_Number() Over (Order By Name) as ROWNUM,"));
            Assert.That(sql, Does.Contain("WHERE ROWNUM BETWEEN (2 * 10 + 1) and (10 * (2 + 1))"));
            Assert.That(sql, Does.Contain("SELECT COUNT(*) FROM #FINALTABLE"));
            Assert.That(sql, Does.Contain("drop table #FINALTABLE"));
        });
    }

    [Test]
    public void GetPagingSql_Paged_UsesOneTempTableThroughout()
    {
        string[] tables = TempTables(SqlServerPagingUtils.GetPagingSql(OrdersQuery(), 0, 25, "Name"));

        Assert.Multiple(() =>
        {
            Assert.That(tables, Has.Length.EqualTo(4));
            Assert.That(tables.Distinct().Count(), Is.EqualTo(1));
        });
    }

    [Test]
    public void GetPagingSql_SetupAndFinishClauses_AreWrittenAroundTheQuery()
    {
        string sql = SqlServerPagingUtils.GetPagingSql(OrdersQuery(), 0, 25, "Name");

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.StartWith("--create setup clauses"));
            Assert.That(sql.IndexOf("SET NOCOUNT ON", StringComparison.Ordinal), Is.LessThan(sql.IndexOf("--get the data", StringComparison.Ordinal)));
            Assert.That(sql.IndexOf("SET NOCOUNT OFF", StringComparison.Ordinal), Is.GreaterThan(sql.IndexOf("--create finish clauses", StringComparison.Ordinal)));
        });
    }

    [Test]
    public void GetPagingSql_WhereAndOrderBy_WritesBothClauses()
    {
        string sql = SqlServerPagingUtils.GetPagingSql(OrdersQuery(), -1, 0, "Name");

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Contain("WHERE "));
            Assert.That(sql, Does.Contain("ORDER BY "));
        });
    }

    [Test]
    public void GetPagingSql_NotPaged_SelectsEveryRowWithoutRowNumbers()
    {
        string sql = SqlServerPagingUtils.GetPagingSql(OrdersQuery(), -1, 10, "Name");

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Not.Contain("ROWNUM"));
            Assert.That(sql, Does.Contain("SELECT COUNT(*) FROM #FINALTABLE"));
            Assert.That(TempTables(sql), Has.Length.EqualTo(4));
        });
    }

    [Test]
    public void GetPagingSql_NoOptionalClauses_LeavesThemOut()
    {
        string sql = SqlServerPagingUtils.GetPagingSql(new QueryBreakdown("ID", "Orders"), -1, 10, "ID");

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Not.Contain("WHERE"));
            Assert.That(sql, Does.Not.Contain("GROUP BY"));
            Assert.That(sql, Does.Not.Contain("ORDER BY"));
        });
    }

    [Test]
    public void GetPagingSql_GroupBy_WritesTheGroupByClause()
    {
        var query = new QueryBreakdown("Name", "Orders");
        query.GroupByClause.Clause = "Name";

        string sql = SqlServerPagingUtils.GetPagingSql(query, -1, 10, "Name");

        Assert.That(sql, Does.Contain(" GROUP BY "));
    }

    [Test]
    public void GetPagingSql_WritesEachClausesText_NotItsTypeName()
    {
        var query = OrdersQuery();
        query.GroupByClause.Clause = "ID, Name";

        string sql = SqlServerPagingUtils.GetPagingSql(query, 0, 25, "Name");

        // #138: the clauses were interpolated as objects, so their type names were written.
        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Match(@"ID, Name INTO #FINALTABLE[0-9a-f]{32} FROM Orders"));
            Assert.That(sql, Does.Contain("WHERE Active = 1"));
            Assert.That(sql, Does.Contain("          ID, Name "));
            Assert.That(sql, Does.Contain("ORDER BY Name"));
            Assert.That(sql, Does.Not.Contain("SqlTools."));
        });
    }

    #endregion

    #region GetPagingSqlByStart

    [Test]
    public void GetPagingSqlByStart_Query_WrapsItInACteWithRowNumberAndTotalCount()
    {
        string sql = SqlServerPagingUtils.GetPagingSqlByStart(new QueryBreakdown("ID, Name", "Orders"), 11, 10, "Name");

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.StartWith(";WITH Query AS "));
            Assert.That(sql, Does.Contain("ROW_NUMBER() OVER(ORDER BY Name) AS RowNum,"));
            Assert.That(sql, Does.Contain("COUNT(*) OVER () AS TotalCount, ID, Name"));
            Assert.That(sql, Does.Contain("Orders"));
        });
    }

    [Test]
    public void GetPagingSqlByStart_StartAndLimit_SelectsThatRange()
    {
        string sql = SqlServerPagingUtils.GetPagingSqlByStart(new QueryBreakdown("ID", "Orders"), 11, 10, "ID");

        Assert.That(sql, Does.Contain("RowNum BETWEEN 11 AND (11 + 10) - 1"));
    }

    [Test]
    public void GetPagingSqlByStart_LeavesTheCallersQueryAsItWas()
    {
        var query = new QueryBreakdown("ID, Name", "Orders", "Active = 1", "Name");

        SqlServerPagingUtils.GetPagingSqlByStart(query, 11, 10, "Name");

        // #138: the clone shared its clauses with the caller's query, so the paging SELECT leaked into it.
        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("ID, Name"));
            Assert.That(query.GetSql(), Does.Not.Contain("ROW_NUMBER"));
        });
    }

    [Test]
    public void GetPagingSqlByStart_CalledTwice_WritesTheSameSql()
    {
        var query = new QueryBreakdown("ID, Name", "Orders");

        string first = SqlServerPagingUtils.GetPagingSqlByStart(query, 1, 10, "Name");
        string second = SqlServerPagingUtils.GetPagingSqlByStart(query, 1, 10, "Name");

        Assert.That(second, Is.EqualTo(first));
    }

    #endregion
}
