using SqlTools.Breakdowns.SqlServer;

namespace SqlTools.SqlBreakdown.Tests.SqlServer;

/// <summary>
/// #219: the other queries of a UNION, INTERSECT or EXCEPT are a clause of their own, so their clauses aren't taken
/// for the first query's.
/// </summary>
[TestFixture]
public class SetOperationTests
{
    private static string Lines(string sql) => sql.ReplaceLineEndings("\n");

    [Test]
    public void Parse_WhereAfterAUnion_IsTheSecondQuerys()
    {
        var query = QueryBreakdown.Parse("SELECT a FROM t UNION SELECT b FROM u WHERE b > 1");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("a"));
            Assert.That(query.FromClause.Clause, Is.EqualTo("t"));
            Assert.That(query.IsUsingWhereClause, Is.False);
            Assert.That(query.SetOperationClause.Clause, Is.EqualTo("UNION SELECT b FROM u WHERE b > 1"));
            Assert.That(query.IsUsingSetOperationClause, Is.True);
            Assert.That(Lines(query.GetSql(includeSetupFinish: false)), Does.EndWith("FROM \n     t\nUNION SELECT b FROM u WHERE b > 1\n"));
        });
    }

    [TestCase("UNION")]
    [TestCase("UNION ALL")]
    [TestCase("INTERSECT")]
    [TestCase("EXCEPT")]
    public void Parse_GroupByBeforeASetOperation_IsRead(string operation)
    {
        // It failed with "length ('-38') must be a non-negative value".
        var query = QueryBreakdown.Parse($"SELECT a FROM t GROUP BY a {operation} SELECT b FROM u WHERE b > 1");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("a"));
            Assert.That(query.FromClause.Clause, Is.EqualTo("t"));
            Assert.That(query.IsUsingWhereClause, Is.False);
            Assert.That(query.GroupByClause.Clause, Is.EqualTo("a"));
            Assert.That(query.SetOperationClause.Clause, Is.EqualTo($"{operation} SELECT b FROM u WHERE b > 1"));
            Assert.That(Lines(query.GetSql(includeSetupFinish: false)), Does.EndWith($"GROUP BY \n     a\n{operation} SELECT b FROM u WHERE b > 1\n"));
        });
    }

    [Test]
    public void Parse_SeveralSetOperations_AreOneClause_AndOrderByAndPagingAreTheWholeQuerys()
    {
        var query = QueryBreakdown.Parse(
            "SELECT a FROM t WHERE a > 0 EXCEPT SELECT b FROM u WHERE b > 1 INTERSECT SELECT c FROM v GROUP BY c HAVING COUNT(*) > 1 ORDER BY a OFFSET 5 ROWS FETCH NEXT 10 ROWS ONLY");

        Assert.Multiple(() =>
        {
            Assert.That(query.WhereClause.Clause, Is.EqualTo("a > 0"));
            Assert.That(query.IsUsingGroupByClause, Is.False);
            Assert.That(query.IsUsingHavingClause, Is.False);
            Assert.That(query.SetOperationClause.Clause, Is.EqualTo("EXCEPT SELECT b FROM u WHERE b > 1 INTERSECT SELECT c FROM v GROUP BY c HAVING COUNT(*) > 1"));
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("a"));
            Assert.That(query.OffsetClause.Clause, Is.EqualTo("5"));
            Assert.That(query.FetchClause.Clause, Is.EqualTo("10"));
            Assert.That(Lines(query.GetSql(includeSetupFinish: false)), Does.EndWith(
                "HAVING COUNT(*) > 1\nORDER BY \n     a\nOFFSET 5 ROWS FETCH NEXT 10 ROWS ONLY\n"));
        });
    }

    [TestCase("SELECT a FROM t WHERE a IN (SELECT x FROM y UNION SELECT z FROM w)")]
    [TestCase("WITH c AS (SELECT 1 AS a UNION SELECT 2) SELECT a FROM t WHERE a IN (SELECT a FROM c)")]
    public void Parse_UnionInBrackets_IsNoSetOperation(string sql)
    {
        var query = QueryBreakdown.Parse(sql);

        Assert.Multiple(() =>
        {
            Assert.That(query.FromClause.Clause, Is.EqualTo("t"));
            Assert.That(query.WhereClause.Clause, Does.StartWith("a IN (SELECT"));
            Assert.That(query.IsUsingSetOperationClause, Is.False);
        });
    }

    [Test]
    public void Parse_CommentInTheOtherQuery_IsWrittenAboveIt()
    {
        var query = QueryBreakdown.Parse("SELECT a FROM t\nUNION -- the others\nSELECT b FROM u");

        Assert.Multiple(() =>
        {
            Assert.That(query.SetOperationClause.Clause, Does.StartWith("UNION").And.EndWith("SELECT b FROM u").And.Not.Contain("--"));
            Assert.That(query.SetOperationClause.Comment, Is.EqualTo("-- the others"));
            Assert.That(Lines(query.GetSql(includeSetupFinish: false)), Does.Contain("     t\n-- the others\nUNION"));
        });
    }

    [Test]
    public void GetClauses_AndApplyClauses_CarryTheSetOperation()
    {
        var query = QueryBreakdown.Parse("SELECT a FROM t UNION SELECT b FROM u");
        var copy = new QueryBreakdown();

        copy.ApplyClauses(query.GetClauses());

        Assert.That(copy.SetOperationClause.Clause, Is.EqualTo("UNION SELECT b FROM u"));
    }
}
