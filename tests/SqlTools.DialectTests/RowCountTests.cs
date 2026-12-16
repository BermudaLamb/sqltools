using SqlTools.Breakdowns.SqlServer;

namespace SqlTools.DialectTests;

/// <summary>OFFSET and FETCH take a whole number, or text for anything else (#236).</summary>
/// <typeparam name="TDialect">The dialect tested.</typeparam>
public abstract class RowCountTests<TDialect> : DialectFixture<TDialect>
    where TDialect : Dialect, new()
{
    [Test]
    public void GetSql_WholeNumbers_AreThePage()
    {
        var query = Ordered();
        query.OffsetClause = 20;
        query.FetchClause = 10;

        Assert.That(OneLine(query.GetSql()), Does.Contain(Dialect.TenRowsAfterTwenty));
    }

    [Test]
    public void GetSql_Text_IsStillThePage()
    {
        var query = Ordered();
        query.OffsetClause.Clause = "20";
        query.FetchClause.Clause = "10";

        Assert.That(OneLine(query.GetSql()), Does.Contain(Dialect.TenRowsAfterTwenty));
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
        var query = SelectIdFromT();
        query.OrderByClause = "id";
        return query;
    }
}
