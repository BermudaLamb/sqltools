using SqlTools.Breakdowns.PostgreSql;

namespace SqlTools.SqlBreakdown.Tests.PostgreSql;

/// <summary>
/// #211: a paging parameter can be named after its keyword.
/// </summary>
[TestFixture]
public class PagingParameterTests
{
    [TestCase(":limit", ":offset")]
    [TestCase("@limit", "@offset")]
    [TestCase("$1", "$2")]
    public void Parse_ReadsPagingParameters(string limit, string offset)
    {
        var query = QueryBreakdown.Parse($"SELECT id FROM t ORDER BY id LIMIT {limit} OFFSET {offset}");

        Assert.Multiple(() =>
        {
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("id"));
            Assert.That(query.FetchClause.Clause, Is.EqualTo(limit));
            Assert.That(query.OffsetClause.Clause, Is.EqualTo(offset));
        });
    }
}
