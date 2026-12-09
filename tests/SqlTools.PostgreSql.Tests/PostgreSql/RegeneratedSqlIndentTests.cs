using SqlTools.Breakdowns.PostgreSql;

namespace SqlTools.SqlBreakdown.Tests.PostgreSql;

/// <summary>
/// GetSql() indents every line of a multi-line clause under its keyword, not just the first (#61).
/// </summary>
[TestFixture]
public class RegeneratedSqlIndentTests
{
    private const string Indent = "     ";

    private const string Sql = """
        SELECT c.CustomerId,
               c.Name,
               COUNT(o.OrderId) AS OrderCount,
               SUM(o.Total) AS Revenue
        FROM dbo.Customers c
        INNER JOIN dbo.Orders o ON o.CustomerId = c.CustomerId
        GROUP BY c.CustomerId, c.Name
        ORDER BY Revenue DESC
        """;

    private static string[] LinesUnder(string sql, string keyword, string nextKeyword)
    {
        var lines = sql.Replace("\r\n", "\n").Split('\n');
        var start = Array.FindIndex(lines, l => l.TrimEnd() == keyword) + 1;
        var end = Array.FindIndex(lines, start, l => l.TrimEnd() == nextKeyword);
        return lines[start..end];
    }

    [Test]
    public void EverySelectColumn_IsIndented()
    {
        var sql = QueryBreakdown.Parse(Sql).GetSql();

        Assert.That(
            LinesUnder(sql, "SELECT", "FROM"),
            Is.EqualTo(new[]
            {
                $"{Indent}c.CustomerId,",
                $"{Indent}c.Name,",
                $"{Indent}COUNT(o.OrderId) AS OrderCount,",
                $"{Indent}SUM(o.Total) AS Revenue",
            }),
            sql);
    }

    [Test]
    public void TheJoinLine_IsIndentedUnderFrom()
    {
        var sql = QueryBreakdown.Parse(Sql).GetSql();

        Assert.That(
            LinesUnder(sql, "FROM", "GROUP BY"),
            Is.EqualTo(new[]
            {
                $"{Indent}dbo.Customers c",
                $"{Indent}INNER JOIN dbo.Orders o ON o.CustomerId = c.CustomerId",
            }),
            sql);
    }
}
