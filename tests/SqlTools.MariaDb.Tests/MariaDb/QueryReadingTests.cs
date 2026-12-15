using SqlTools.Breakdowns.MariaDb;

namespace SqlTools.MariaDb.Tests;

/// <summary>
/// #220: paging parameters, quoted text and keywords that aren't clauses.
/// </summary>
[TestFixture]
public class QueryReadingTests
{
    // The SQL on one line, so the indents don't matter.
    private static string OneLine(string sql) => string.Join(' ', sql.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    [TestCase("SELECT id FROM t LIMIT ?, ?", "LIMIT ?, ?")]
    [TestCase("SELECT id FROM t LIMIT ? /* skip */, ?", "/* skip */ LIMIT ?, ?")]
    [TestCase("SELECT id FROM t LIMIT ? OFFSET ?", "LIMIT ? OFFSET ?")]
    [TestCase("SELECT id FROM t LIMIT 5, ?", "LIMIT ? OFFSET 5")]
    public void GetSql_KeepsTheOrderOfPagingParameters(string sql, string expected)
        => Assert.That(OneLine(QueryBreakdown.Parse(sql).GetSql()), Is.EqualTo($"SELECT id FROM t {expected}"));

    [TestCase("'it\\'s   a  b'")]
    [TestCase("\"it\\\"s   a  b\"")]
    [TestCase("`a   b`")]
    public void Parse_KeepsSpacesInQuotes(string text)
        => Assert.That(QueryBreakdown.Parse($"SELECT   {text}   FROM t").SelectClause.Clause?.Trim(), Is.EqualTo(text));

    [Test]
    public void Parse_AColumnNamedOffset_IsNotPaging()
    {
        var query = QueryBreakdown.Parse("SELECT offset FROM t ORDER BY offset LIMIT 5");

        Assert.Multiple(() =>
        {
            Assert.That(query.OrderByClause.Clause?.Trim(), Is.EqualTo("offset"));
            Assert.That(query.FetchClause.Clause, Is.EqualTo("5"));
            Assert.That(query.IsUsingOffsetClause, Is.False);
        });
    }

    [Test]
    public void Parse_IndexHintForOrderBy_StaysWithItsTable()
    {
        var query = QueryBreakdown.Parse("SELECT id FROM t USE INDEX FOR ORDER BY (i) WHERE a = 1 ORDER BY b");

        Assert.Multiple(() =>
        {
            Assert.That(query.FromClause.Clause?.Trim(), Is.EqualTo("t USE INDEX FOR ORDER BY (i)"));
            Assert.That(query.WhereClause.Clause?.Trim(), Is.EqualTo("a = 1"));
            Assert.That(query.OrderByClause.Clause?.Trim(), Is.EqualTo("b"));
        });
    }

    [Test]
    public void TryParse_StartsWithABracket_IsNotReadWithoutItsFirstPart()
    {
        var parsed = QueryBreakdown.TryParse("(SELECT a FROM t) UNION SELECT b FROM s", out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(error, Is.EqualTo("A query that starts with a bracket isn't read."));
        });
    }
}
