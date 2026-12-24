using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.SqlBreakdown.Tests.Utilities;

/// <summary>
/// <see cref="SqlFormatter"/>: SQL laid out the same way, however it was written (#91).
/// </summary>
[TestFixture]
public class SqlFormatterTests
{
    private static string Lines(params string[] lines) => string.Join("\n", lines);

    private static string Format(string sql) => SqlFormatter.Format(sql).ReplaceLineEndings("\n");

    [Test]
    public void Lays_out_a_one_line_query_one_item_per_line()
    {
        var sql = "SELECT c.CustomerId,c.Name,COUNT(o.OrderId) AS OrderCount,SUM(o.Total) AS Revenue "
                  + "FROM dbo.Customers c INNER JOIN dbo.Orders o ON o.CustomerId = c.CustomerId "
                  + "WHERE o.OrderDate >= @since and o.Status = 'open' GROUP BY c.CustomerId, c.Name "
                  + "HAVING SUM(o.Total) > 1000 ORDER BY Revenue DESC";

        Assert.That(Format(sql), Is.EqualTo(Lines(
            "SELECT",
            "    c.CustomerId,",
            "    c.Name,",
            "    COUNT(o.OrderId) AS OrderCount,",
            "    SUM(o.Total) AS Revenue",
            "FROM",
            "    dbo.Customers c",
            "    INNER JOIN dbo.Orders o ON o.CustomerId = c.CustomerId",
            "WHERE",
            "    o.OrderDate >= @since",
            "    AND o.Status = 'open'",
            "GROUP BY",
            "    c.CustomerId,",
            "    c.Name",
            "HAVING",
            "    SUM(o.Total) > 1000",
            "ORDER BY",
            "    Revenue DESC")));
    }

    [Test]
    public void Indents_a_CTE_and_a_subquery_inside_their_parentheses()
    {
        var sql = "with recent as (select CustomerId, max(OrderDate) as LastOrder from Orders group by CustomerId) "
                  + "select c.Name from Customers c where c.Id in (select CustomerId from recent where LastOrder > :since)";

        Assert.That(Format(sql), Is.EqualTo(Lines(
            "WITH",
            "    recent AS (",
            "        SELECT",
            "            CustomerId,",
            "            max(OrderDate) AS LastOrder",
            "        FROM",
            "            Orders",
            "        GROUP BY",
            "            CustomerId",
            "    )",
            "SELECT",
            "    c.Name",
            "FROM",
            "    Customers c",
            "WHERE",
            "    c.Id IN (",
            "        SELECT",
            "            CustomerId",
            "        FROM",
            "            recent",
            "        WHERE",
            "            LastOrder > :since",
            "    )")));
    }

    [Test]
    public void Keeps_CASE_BETWEEN_windows_and_function_calls_on_one_line()
    {
        var sql = "SELECT CASE WHEN a > 1 AND b < 2 THEN 'x' ELSE 'y' END AS k, "
                  + "ROW_NUMBER() OVER (PARTITION BY g ORDER BY d DESC) AS rn, EXTRACT(YEAR FROM d) AS y "
                  + "FROM t WHERE d BETWEEN @a AND @b AND x IS NOT NULL";

        Assert.That(Format(sql), Is.EqualTo(Lines(
            "SELECT",
            "    CASE WHEN a > 1 AND b < 2 THEN 'x' ELSE 'y' END AS k,",
            "    ROW_NUMBER() OVER (PARTITION BY g ORDER BY d DESC) AS rn,",
            "    EXTRACT(YEAR FROM d) AS y",
            "FROM",
            "    t",
            "WHERE",
            "    d BETWEEN @a AND @b",
            "    AND x IS NOT NULL")));
    }

    [Test]
    public void Keeps_DISTINCT_and_TOP_on_the_SELECT_line()
    {
        Assert.That(Format("select distinct top (5) o.Id, o.Total from dbo.Orders o"), Is.EqualTo(Lines(
            "SELECT DISTINCT TOP (5)",
            "    o.Id,",
            "    o.Total",
            "FROM",
            "    dbo.Orders o")));
    }

    [Test]
    public void Keeps_SQL_Anywheres_START_AT_on_the_SELECT_line()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Format("select top 10 start at 21 o.Id from Orders o"), Is.EqualTo(Lines(
                "SELECT TOP 10 START AT 21",
                "    o.Id",
                "FROM",
                "    Orders o")));
            Assert.That(Format("SELECT TOP :n START AT :s o.Id FROM Orders o"), Is.EqualTo(Lines(
                "SELECT TOP :n START AT :s",
                "    o.Id",
                "FROM",
                "    Orders o")));
        });
    }

    [Test]
    public void Writes_SQL_Anywheres_KEY_JOIN_as_one_join()
    {
        Assert.That(Format("SELECT c.Name FROM Customers c KEY JOIN Orders o WHERE o.Total > 10"), Is.EqualTo(Lines(
            "SELECT",
            "    c.Name",
            "FROM",
            "    Customers c",
            "    KEY JOIN Orders o",
            "WHERE",
            "    o.Total > 10")));
    }

    [Test]
    public void Keeps_a_column_named_key_or_start_as_a_name()
    {
        Assert.That(Format("SELECT t.key, start FROM t"), Is.EqualTo(Lines(
            "SELECT",
            "    t.key,",
            "    start",
            "FROM",
            "    t")));
    }

    [Test]
    public void Writes_paging_on_lines_of_its_own()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Format("SELECT id FROM t ORDER BY id OFFSET 10 ROWS FETCH NEXT 5 ROWS ONLY"), Is.EqualTo(Lines(
                "SELECT",
                "    id",
                "FROM",
                "    t",
                "ORDER BY",
                "    id",
                "OFFSET 10 ROWS",
                "FETCH NEXT 5 ROWS ONLY")));
            Assert.That(Format("SELECT id FROM t ORDER BY id LIMIT 10 OFFSET 20"), Is.EqualTo(Lines(
                "SELECT",
                "    id",
                "FROM",
                "    t",
                "ORDER BY",
                "    id",
                "LIMIT 10",
                "OFFSET 20")));
            Assert.That(Format("SELECT Name FROM Customers LIMIT 10"), Is.EqualTo(Lines(
                "SELECT",
                "    Name",
                "FROM",
                "    Customers",
                "LIMIT 10")));
        });
    }

    [Test]
    public void Keeps_names_literals_comments_and_operators_as_written()
    {
        var sql = "select [Order Id], \"Name\", 'it''s -- not a comment', N'x' from dbo.[Orders] o -- trailing\n"
                  + "where o.[Status] = 'a' /* keep */ and o.Total::numeric > -1";

        Assert.That(Format(sql), Is.EqualTo(Lines(
            "SELECT",
            "    [Order Id],",
            "    \"Name\",",
            "    'it''s -- not a comment',",
            "    N'x'",
            "FROM",
            "    dbo.[Orders] o -- trailing",
            "WHERE",
            "    o.[Status] = 'a' /* keep */",
            "    AND o.Total::numeric > -1")));
    }

    [Test]
    public void Keeps_paths_unary_minus_and_function_calls_tight()
    {
        Assert.That(Format("SELECT src:customer.name, DATEADD(day, -30, GETDATE()) FROM t"), Is.EqualTo(Lines(
            "SELECT",
            "    src:customer.name,",
            "    DATEADD(day, -30, GETDATE())",
            "FROM",
            "    t")));
    }

    [Test]
    public void Upper_cases_keywords_but_not_names_after_a_dot()
    {
        Assert.That(Format("select o.order, o.desc from orders o"), Is.EqualTo(Lines(
            "SELECT",
            "    o.order,",
            "    o.desc",
            "FROM",
            "    orders o")));
    }

    [Test]
    public void Formatting_twice_changes_nothing()
    {
        var once = Format("with r as (select a, b from t where x = 1 or y = 2) select * from r left join s on s.a = r.a order by a");

        Assert.That(Format(once), Is.EqualTo(once));
    }

    [Test]
    public void Lays_out_MySQL_by_its_own_comments_strings_and_operators()
    {
        // #214: read as the other dialects', # isn't a comment, so the next item would join it.
        var sql = "select a--1, b <=> ?, @n:=@n && 1, c << 2, c >> 1, 'it\\'s, (ok)', \"say \\\"hi\\\"\", N'x\\'y' # note, and more\n"
                  + "from t where a = 1 -- done\n# last";

        Assert.That(SqlFormatter.FormatMySql(sql).ReplaceLineEndings("\n"), Is.EqualTo(Lines(
            "SELECT",
            "    a - -1,",
            "    b <=> ?,",
            "    @n := @n && 1,",
            "    c << 2,",
            "    c >> 1,",
            "    'it\\'s, (ok)',",
            "    \"say \\\"hi\\\"\",",
            "    N'x\\'y' # note, and more",
            "FROM",
            "    t",
            "WHERE",
            "    a = 1 -- done",
            "    # last")));
    }

    [Test]
    public void Lays_out_SQLite_by_its_own_parameters_names_and_operators()
    {
        // #225: read as the other dialects', ?1 becomes ? 1, $a becomes $ a, and == becomes = =.
        var sql = "select ?1, ?, :b, $a, a<<2, a>>1, 1_000.5, 0x1F, 7, x'0F', [c]], `d e`, \"f\", j->>'$.k', 'a\\' from t "
                  + "where a==$a and b is not distinct from @b -- done\nlimit -1 offset ?12";

        Assert.That(SqlFormatter.FormatSqlite(sql).ReplaceLineEndings("\n"), Is.EqualTo(Lines(
            "SELECT",
            "    ?1,",
            "    ?,",
            "    :b,",
            "    $a,",
            "    a << 2,",
            "    a >> 1,",
            "    1_000.5,",
            "    0x1F,",
            "    7,",
            "    x'0F',",
            "    [c]],",
            "    `d e`,",
            "    \"f\",",
            "    j ->> '$.k',",
            "    'a\\'",
            "FROM",
            "    t",
            "WHERE",
            "    a == $a",
            "    AND b IS NOT DISTINCT FROM @b -- done",
            "LIMIT -1",
            "OFFSET ?12")));
    }

    [TestCase("select [a", "SELECT\n    [a")]
    [TestCase("select $", "SELECT\n    $")]
    [TestCase("select 1_", "SELECT\n    1 _")]
    public void Keeps_unfinished_SQLite_as_written(string sql, string expected) =>
        Assert.That(SqlFormatter.FormatSqlite(sql).ReplaceLineEndings("\n"), Is.EqualTo(expected));

    [Test]
    public void Blank_SQL_is_empty()
    {
        Assert.Multiple(() =>
        {
            Assert.That(SqlFormatter.Format(null), Is.Empty);
            Assert.That(SqlFormatter.Format("  \n "), Is.Empty);
            Assert.That(SqlFormatter.FormatMySql(null), Is.Empty);
            Assert.That(SqlFormatter.FormatSqlite(" "), Is.Empty);
        });
    }
}
