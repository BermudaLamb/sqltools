using SqlTools.Breakdowns.SqlServer;

namespace SqlTools.SqlServer.Tests.SqlServer;

/// <summary>OFFSET and FETCH take a whole number, or text for anything else (#236).</summary>
[TestFixture]
[Category("Unit")]
public class RowCountTests
{
    [Test]
    public void GetSql_WholeNumbers_AreThePage()
    {
        var query = Ordered();
        query.OffsetClause = 20;
        query.FetchClause = 10;

        Assert.That(OneLine(query.GetSql()), Does.Contain("OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY"));
    }

    [Test]
    public void GetSql_Text_IsStillThePage()
    {
        var query = Ordered();
        query.OffsetClause.Clause = "20";
        query.FetchClause.Clause = "10";

        Assert.That(OneLine(query.GetSql()), Does.Contain("OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY"));
    }

    [Test]
    public void OffsetAndFetch_NegativeNumber_IsRefused()
    {
        var query = Ordered();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(() => query.OffsetClause = -1, Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => query.FetchClause = -1, Throws.InstanceOf<ArgumentOutOfRangeException>());
        }
    }

    private static QueryBreakdown Ordered()
    {
        var query = new QueryBreakdown();
        query.SelectClause.Clause = "id";
        query.FromClause.Clause = "t";
        query.OrderByClause.Clause = "id";
        return query;
    }

    private static string OneLine(string sql) => string.Join(' ', sql.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
