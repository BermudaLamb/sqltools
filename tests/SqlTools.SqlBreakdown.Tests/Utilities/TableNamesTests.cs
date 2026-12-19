using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.SqlBreakdown.Tests.Utilities;

/// <summary>The tables in a FROM clause (#253).</summary>
[TestFixture]
[Category("Unit")]
public class TableNamesTests
{
    [TestCase(null, "")]
    [TestCase("  ", "")]
    [TestCase("Customers", "Customers")]
    [TestCase("Customers c, Orders AS o", "Customers|Orders")]
    [TestCase("Customers, , Orders", "Customers|Orders")]
    [TestCase("dbo.Customers c JOIN dbo.Orders o ON o.CustomerId = c.Id", "dbo.Customers|dbo.Orders")]
    [TestCase("a LEFT OUTER JOIN b ON a.x = b.x, c CROSS JOIN d", "a|b|c|d")]
    [TestCase("a JOIN b ON a.x IN (1, 2) AND f(a.y, b.y) = 1", "a|b")]
    [TestCase("a STRAIGHT_JOIN b USING (x, y)", "a|b")]
    public void Lists_the_comma_list_and_the_joins(string? from, string tables) => AssertTables(from, tables);

    [TestCase("Employees e JOIN Employees m ON m.Id = e.ManagerId", "Employees")]
    [TestCase("Employees e JOIN employees m ON m.Id = e.ManagerId", "Employees")]
    [TestCase("[dbo].[Orders] o JOIN dbo.Orders p ON p.Id = o.Id", "[dbo].[Orders]")]
    public void Counts_a_table_joined_to_itself_once(string from, string tables) => AssertTables(from, tables);

    [TestCase("[my, table] t JOIN \"JOIN x\" j ON 1 = 1", "[my, table]|\"JOIN x\"")]
    [TestCase("a -- JOIN b\nJOIN c /* , d */ ON a.x = ', e JOIN f'", "a|c")]
    public void Leaves_out_what_is_in_quotes_and_comments(string from, string tables) => AssertTables(from, tables);

    [TestCase("(SELECT x FROM a JOIN b ON 1 = 1 WHERE a.y IN (SELECT y FROM c) ORDER BY x, y) t JOIN d ON 1 = 1", "a|b|c|d")]
    [TestCase("(SELECT 1 AS x UNION ALL SELECT x FROM a) t, b", "a|b")]
    [TestCase("(WITH r AS (SELECT x FROM a) SELECT x FROM r) t", "a|r")]
    [TestCase("(a JOIN b ON 1 = 1) JOIN c ON 1 = 1", "a|b|c")]
    [TestCase("(VALUES (1, 2), (3, 4)) v (x, y) JOIN a ON 1 = 1", "a")]
    [TestCase("a JOIN LATERAL (SELECT EXTRACT(YEAR FROM z) FROM b WHERE b.x IS DISTINCT FROM q) t ON true", "a|b")]
    [TestCase("a CROSS APPLY dbo.Split(a.x, ',') s", "a|dbo.Split")]
    public void Lists_the_tables_of_subqueries_and_nested_joins(string from, string tables) => AssertTables(from, tables);

    [TestCase("a WITH (NOLOCK, INDEX(1)), b", "a|b")]
    [TestCase("a FOR SYSTEM_TIME AS OF '2026-01-01', b", "a|b")]
    [TestCase("a USE INDEX FOR JOIN (i, j) JOIN b ON 1 = 1", "a|b")]
    [TestCase("a FOR JSON PATH, ROOT('x')", "a")]
    [TestCase("a FOR UPDATE OF x, y", "a")]
    [TestCase("a UNION SELECT x FROM b", "a")]
    [TestCase("@rows r JOIN #temp t ON 1 = 1", "@rows|#temp")]
    public void Leaves_out_hints_and_what_comes_after_the_tables(string from, string tables) => AssertTables(from, tables);

    [TestCase("`my-project.d.a` JOIN my-project.d.b ON 1 = 1 # , c", "`my-project.d.a`|my-project.d.b")]
    [TestCase("my-project.d.a, d.b JOIN c ON a.x-c.y = 1", "my-project.d.a|d.b|c")]
    public void Reads_GoogleSQL(string from, string tables)
        => AssertTables(from, tables, SqlTextRules.GoogleSql | SqlTextRules.HashComments | SqlTextRules.BackslashEscapes);

    private static void AssertTables(string? from, string tables, SqlTextRules rules = SqlTextRules.None)
        => Assert.That(string.Join('|', SqlUtils.TableNames(from, rules)), Is.EqualTo(tables));
}
