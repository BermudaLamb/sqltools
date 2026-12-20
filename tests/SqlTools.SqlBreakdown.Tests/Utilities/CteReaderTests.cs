using SqlTools.Breakdowns.SqlServer;

namespace SqlTools.SqlBreakdown.Tests.Utilities;

/// <summary>The CTEs read from a query's WITH text, in the forms that only some dialects have (#226).</summary>
[TestFixture]
[Category("Unit")]
public class CteReaderTests
{
    [TestCase("RECURSIVE a AS (SELECT 1)", "a")]
    [TestCase("recursive AS (SELECT 1), b AS (SELECT 2)", "recursive|b")]
    [TestCase("a AS NOT MATERIALIZED (SELECT 1), b AS MATERIALIZED (SELECT 2)", "a|b")]
    [TestCase("\"my, cte\" AS (SELECT 1), [b (] AS (SELECT 2)", "\"my, cte\"|[b (]")]
    [TestCase("a AS (SELECT 1) SEARCH DEPTH FIRST BY x, y SET o, b AS (SELECT 2)", "a|b")]
    [TestCase("-- first, AS (\na /* it's */ AS (SELECT 1) -- , c AS (\n, b AS (SELECT 2)", "a|b")]
    [TestCase("a AS (DELETE FROM t RETURNING id)", "a")]
    [TestCase("a AS", "")]
    [TestCase("", "")]
    public void WithClauses_ListsTheNames(string with, string names)
        => Assert.That(string.Join('|', Ctes(with).Select(cte => cte.TableName)), Is.EqualTo(names));

    [TestCase("a AS (SELECT 1 UNION SELECT n FROM \"a\")", true)]
    [TestCase("a AS (SELECT 1 UNION ALL SELECT t.n FROM t, a)", true)]
    [TestCase("a AS (SELECT 1 UNION ALL SELECT t.n FROM t JOIN A x ON x.n = t.n)", true)]
    [TestCase("a AS (SELECT a FROM b UNION ALL SELECT a FROM c)", false)]
    [TestCase("a AS (SELECT 1 UNION ALL SELECT n FROM s.a)", false)]
    [TestCase("a AS (SELECT 1 UNION ALL SELECT 'FROM a' FROM b -- FROM a\n)", false)]
    [TestCase("RECURSIVE a AS (SELECT n FROM b)", false)]
    public void WithClauses_RecursiveOnlyWhenItReadsItself(string with, bool expected)
        => Assert.That(Ctes(with).Single().IsRecursive, Is.EqualTo(expected));

    [Test]
    public void WithClauses_CteThatIsNoSelect_HasNoQuery()
    {
        var cte = Ctes("a AS (DELETE FROM t RETURNING id)").Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(cte.Query, Is.Null);
            Assert.That(cte.Clause, Is.EqualTo("DELETE FROM t RETURNING id"));
        }
    }

    private static IReadOnlyList<SqlTools.SqlBreakdown.Classes.IWithClause> Ctes(string with)
    {
        var query = new QueryBreakdown();
        query.SetWithClauseValue(with);
        return query.WithClauses;
    }
}
