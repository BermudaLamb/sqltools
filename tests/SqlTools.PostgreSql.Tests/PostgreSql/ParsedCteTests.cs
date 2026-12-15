using SqlTools.Breakdowns.PostgreSql;

namespace SqlTools.SqlBreakdown.Tests.PostgreSql;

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
    public void GetSql_KeepsRecursive()
    {
        const string Recursive = "WITH RECURSIVE n AS (SELECT 1 AS i UNION ALL SELECT i + 1 FROM n WHERE i < 9) SELECT i FROM n";

        Assert.That(OneLine(QueryBreakdown.Parse(Recursive).GetSql()), Is.EqualTo(Recursive));
    }

    [Test]
    public void Parse_CteAfterASetupStatement_KeepsBoth()
    {
        const string AfterSetup = "SET search_path = x; WITH a (n) AS (SELECT 1) SELECT n FROM a WHERE n > 0";

        var query = QueryBreakdown.Parse(AfterSetup);

        Assert.Multiple(() =>
        {
            Assert.That(query.SetupClauses, Is.EqualTo(new[] { "SET search_path = x;" }));
            Assert.That(query.SelectClause.Clause?.Trim(), Is.EqualTo("n"));
            Assert.That(query.WhereClause.Clause?.Trim(), Is.EqualTo("n > 0"));
            Assert.That(OneLine(query.GetSql()), Is.EqualTo(AfterSetup));
        });
    }
}
