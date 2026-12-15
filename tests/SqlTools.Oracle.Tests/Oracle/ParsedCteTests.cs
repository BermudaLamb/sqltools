using SqlTools.Breakdowns.Oracle;

namespace SqlTools.Oracle.Tests;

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
    public void Parse_CteAfterASetupStatement_KeepsBoth()
    {
        const string AfterSetup = "ALTER SESSION SET NLS_SORT = BINARY; WITH a (n) AS (SELECT 1) SELECT n FROM a WHERE n > 0";

        var query = QueryBreakdown.Parse(AfterSetup);

        Assert.Multiple(() =>
        {
            Assert.That(query.SetupClauses, Is.EqualTo(new[] { "ALTER SESSION SET NLS_SORT = BINARY;" }));
            Assert.That(query.SelectClause.Clause?.Trim(), Is.EqualTo("n"));
            Assert.That(query.WhereClause.Clause?.Trim(), Is.EqualTo("n > 0"));
            Assert.That(OneLine(query.GetSql()), Is.EqualTo(AfterSetup));
        });
    }
}
