using SqlTools.Breakdowns.SqlServer;
using SqlTools.Extensions;

namespace SqlTools.SqlBreakdown.Tests.SqlServer;

/// <summary>
/// #190, #191: OFFSET and FETCH are their own clauses, holding only their row counts, not part of ORDER BY.
/// </summary>
[TestFixture]
public class PagingClauseTests
{
    [Test]
    public void Parse_SplitsOffsetAndFetchOffOrderBy()
    {
        var query = QueryBreakdown.Parse("SELECT o.Id FROM Orders o ORDER BY o.OrderDate DESC OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY");

        Assert.Multiple(() =>
        {
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("o.OrderDate DESC"));
            Assert.That(query.OffsetClause.Clause, Is.EqualTo("20"));
            Assert.That(query.FetchClause.Clause, Is.EqualTo("10"));
            Assert.That(query.IsUsingOffsetClause, Is.True);
            Assert.That(query.IsUsingFetchClause, Is.True);
        });
    }

    [TestCase("SELECT Id FROM T ORDER BY Id OFFSET 1 ROW FETCH FIRST 1 ROW ONLY", "1", "1")]
    [TestCase("SELECT Id FROM T ORDER BY Id OFFSET @skip ROWS FETCH NEXT @take ROWS ONLY", "@skip", "@take")]
    [TestCase("SELECT Id FROM T ORDER BY Id OFFSET (@page - 1) * @size ROWS FETCH NEXT @size ROWS ONLY", "(@page - 1) * @size", "@size")]
    [TestCase("SELECT Id FROM T ORDER BY Id OFFSET 5 ROWS", "5", null)]
    [TestCase("select Id from T order by Id offset 5 rows fetch next 3 rows only", "5", "3")]
    public void Parse_ReadsEachForm(string sql, string offset, string? fetch)
    {
        var query = QueryBreakdown.Parse(sql);

        Assert.Multiple(() =>
        {
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("Id"));
            Assert.That(query.OffsetClause.Clause, Is.EqualTo(offset));
            Assert.That(query.IsUsingFetchClause ? query.FetchClause.Clause : null, Is.EqualTo(fetch));
        });
    }

    [TestCase("SELECT Id FROM T ORDER BY Offset DESC")]
    [TestCase("SELECT Id FROM T ORDER BY Name, Offset")]
    [TestCase("SELECT Id FROM T ORDER BY [Offset]")]
    [TestCase("SELECT Id, ROW_NUMBER() OVER (ORDER BY Id OFFSET 1 ROWS) AS N FROM T ORDER BY Id")]
    public void Parse_LeavesOrderByWholeWhenThereIsNoPaging(string sql)
    {
        var query = QueryBreakdown.Parse(sql);

        Assert.Multiple(() =>
        {
            Assert.That(query.IsUsingOffsetClause, Is.False);
            Assert.That(query.IsUsingFetchClause, Is.False);
        });
    }

    [Test]
    public void GetSql_WritesThePagingAfterOrderBy()
    {
        var sql = "SELECT o.Id FROM Orders o ORDER BY o.OrderDate DESC OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY";
        var written = QueryBreakdown.Parse(sql).GetSql();
        var read = QueryBreakdown.Parse(written);

        Assert.Multiple(() =>
        {
            Assert.That(written.ReplaceLineEndings("\n"), Does.Contain("o.OrderDate DESC\nOFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY"));
            Assert.That(read.OrderByClause.Clause, Is.EqualTo("o.OrderDate DESC"));
            Assert.That(read.OffsetClause.Clause, Is.EqualTo("20"));
            Assert.That(read.FetchClause.Clause, Is.EqualTo("10"));
        });
    }

    [Test]
    public void GetSql_WritesOffsetZeroWhenThereIsOnlyAFetch()
    {
        // SQL Server's FETCH needs an OFFSET before it.
        var query = new QueryBreakdown("Id", "T").OrderBy("Id").Fetch("10");

        Assert.That(query.GetSql(), Does.Contain("OFFSET 0 ROWS FETCH NEXT 10 ROWS ONLY"));
    }

    [Test]
    public void GetSql_WritesAnOrderByWhenThePagingHasNone()
    {
        // SQL Server's OFFSET needs an ORDER BY.
        var query = new QueryBreakdown("Id", "T").Offset("5");

        Assert.That(query.GetSql().ReplaceLineEndings("\n"), Does.Contain("ORDER BY \n     (SELECT NULL)\nOFFSET 5 ROWS"));
    }

    [Test]
    public void GetSql_WritesNoPagingWhenThereIsNone()
    {
        var sql = QueryBreakdown.Parse("SELECT Id FROM T ORDER BY Id").GetSql();

        Assert.That(sql, Does.Not.Contain("OFFSET").And.Not.Contain("FETCH"));
    }

    [Test]
    public void Clone_CopiesThePagingWithoutSharingIt()
    {
        var query = QueryBreakdown.Parse("SELECT Id FROM T ORDER BY Id OFFSET 5 ROWS FETCH NEXT 3 ROWS ONLY");
        var clone = (QueryBreakdown)query.Clone();
        clone.OffsetClause.Clause = "50";

        Assert.Multiple(() =>
        {
            Assert.That(clone.FetchClause.Clause, Is.EqualTo("3"));
            Assert.That(query.OffsetClause.Clause, Is.EqualTo("5"));
        });
    }

    [Test]
    public void GetClauses_IncludesThePaging()
    {
        var clauses = QueryBreakdown.Parse("SELECT Id FROM T ORDER BY Id OFFSET 5 ROWS FETCH NEXT 3 ROWS ONLY").GetClauses();

        Assert.Multiple(() =>
        {
            Assert.That(clauses.OffsetClause?.Clause, Is.EqualTo("5"));
            Assert.That(clauses.FetchClause?.Clause, Is.EqualTo("3"));
        });
    }
}
