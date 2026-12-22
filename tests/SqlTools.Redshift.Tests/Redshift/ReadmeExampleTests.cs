using SqlTools.Breakdowns.Redshift;

namespace SqlTools.Redshift.Tests.Redshift;

/// <summary>
/// #182: the examples in the package's README and in docs/SqlUtilities.Redshift.md do what they say.
/// </summary>
[TestFixture]
public class ReadmeExampleTests
{
    [Test]
    public void Query_Example_IsReadAsDocumented()
    {
        var query = QueryBreakdown.Parse(
            "SELECT TOP 10 region, APPROXIMATE COUNT(DISTINCT user_id) AS users, "
            + "LISTAGG(name, ', ') WITHIN GROUP (ORDER BY name) AS names "
            + "FROM events e WHERE e.payload.device[0].os = 'ios' AND sold > DATEADD(day, -7, GETDATE()) GROUP BY region");

        Assert.Multiple(() =>
        {
            Assert.That(query.FetchClause.Clause, Is.EqualTo("10"));
            Assert.That(query.IsTopPaging, Is.True);
            Assert.That(query.GetSql().TrimStart(), Does.StartWith("SELECT TOP 10"));
            Assert.That(query.WhereClause.Clause, Does.Contain("e.payload.device[0].os"));
            Assert.That(query.GroupByClause.Clause, Is.EqualTo("region"));
        });
    }

    [Test]
    public void Dml_Examples_AreReadAsDocumented()
    {
        var insert = InsertBreakdown.Parse("INSERT INTO sales.orders (id, note) VALUES (1, 'it''s'), ($1, NULL)");
        var delete = DeleteBreakdown.Parse("DELETE FROM events USING old_users u WHERE events.user_id = u.id");
        InsertBreakdown.TryParse("INSERT INTO t (a) VALUES (1) RETURNING a", out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(insert.ValuesClause.Clause, Is.EqualTo("1, 'it''s'"));
            Assert.That(insert.AdditionalRows[0], Is.EqualTo("$1, NULL"));
            Assert.That(delete.FromClause.Clause, Is.EqualTo("events"));
            Assert.That(delete.UsingClause.Clause, Is.EqualTo("old_users u"));
            Assert.That(error, Is.EqualTo("Redshift has no RETURNING clause: query the rows after the statement instead."));
        });
    }

    [Test]
    public void CopyAndUnload_Examples_AreReadAsDocumented()
    {
        var copy = CopyBreakdown.Parse(
            "COPY sales.orders (id, amount) FROM 's3://bucket/orders/' "
            + "IAM_ROLE 'arn:aws:iam::123456789012:role/Loader' FORMAT AS CSV IGNOREHEADER 1 REGION 'us-east-1'");
        var unload = UnloadBreakdown.Parse(
            "UNLOAD ('SELECT * FROM users WHERE name <> ''bob''') TO 's3://bucket/users_' "
            + "IAM_ROLE default FORMAT AS PARQUET PARTITION BY (region)");

        Assert.Multiple(() =>
        {
            Assert.That(copy.SourceLocation, Is.EqualTo("s3://bucket/orders/"));
            Assert.That(copy.Options.Select(option => option.Clause), Is.EqualTo(new[] { "FORMAT AS CSV", "IGNOREHEADER 1", "REGION 'us-east-1'" }));
            Assert.That(unload.Query.Clause, Is.EqualTo("SELECT * FROM users WHERE name <> 'bob'"));
            Assert.That(unload.GetQueryBreakdown().FromClause.Clause, Is.EqualTo("users"));
            Assert.That(unload.Authorization.Clause, Is.EqualTo("IAM_ROLE default"));
        });
    }

    [Test]
    public void Script_Example_IsReadAsDocumented()
    {
        var script = new QueryBreakdownCollection();
        script.ParseScript("BEGIN; COPY t FROM 's3://b/t/' IAM_ROLE default CSV; DELETE FROM t WHERE bad; END; SELECT COUNT(*) FROM t;");

        Assert.That(script.Breakdowns.Select(breakdown => breakdown.GetType()), Is.EqualTo(new[]
        {
            typeof(TransactionBreakdown), typeof(CopyBreakdown), typeof(DeleteBreakdown), typeof(TransactionBreakdown), typeof(QueryBreakdown),
        }));
    }
}
