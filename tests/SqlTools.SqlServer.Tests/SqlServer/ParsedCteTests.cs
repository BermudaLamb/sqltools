using SqlTools.Breakdowns.SqlServer;

namespace SqlTools.SqlBreakdown.Tests.SqlServer;

/// <summary>
/// #206: a parsed CTE is kept as text, and is written back with the query.
/// </summary>
[TestFixture]
public class ParsedCteTests
{
    private const string Sql = "WITH r AS (SELECT id FROM orders WHERE x = 1), s AS (SELECT id FROM r) SELECT id FROM s WHERE id > 5";

    // The SQL on one line, so the dialects' indents don't matter.
    private static string OneLine(string sql) => string.Join(' ', sql.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    [Test]
    public void GetSql_WritesTheParsedCtes()
    {
        var query = QueryBreakdown.Parse(Sql);

        Assert.That(OneLine(query.GetSql()), Is.EqualTo(Sql));
    }

    [Test]
    public void GetSql_WritesCtesAddedInCodeAfterTheParsedOnes()
    {
        var query = QueryBreakdown.Parse("WITH r AS (SELECT id FROM orders) SELECT id FROM r");
        query.AddWithClause("s", new QueryBreakdown("id", "customers"));

        Assert.That(OneLine(query.GetSql()), Is.EqualTo(
            "WITH r AS (SELECT id FROM orders), s AS ( SELECT id FROM customers ) SELECT id FROM r"));
    }

    [Test]
    public void Clone_KeepsTheParsedCtes()
    {
        var query = QueryBreakdown.Parse(Sql);

        Assert.That(((QueryBreakdown)query.Clone()).GetSql(), Is.EqualTo(query.GetSql()));
    }
}
