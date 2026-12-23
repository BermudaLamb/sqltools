using SqlTools.Breakdowns.LinqToSql;

namespace SqlTools.LinqToSql.Tests;

/// <summary>#182: a query converted to and from Amazon Redshift, which is built on PostgreSQL 8.</summary>
[TestFixture]
public class RedshiftDialectConverterTests
{
    private static SqlConversion ToRedshift(string sql, SqlDialect from) => SqlDialectConverter.Convert(sql, from, SqlDialect.Redshift);

    private static SqlConversion FromRedshift(string sql, SqlDialect to) => SqlDialectConverter.Convert(sql, SqlDialect.Redshift, to);

    [Test]
    public void Converts_SQL_Server_to_Redshift()
    {
        var result = ToRedshift(
            "SELECT TOP (10) [Name], ISNULL(Nick, 'x') + ' y' AS Label, GETDATE() FROM dbo.Customers WHERE Joined >= @since ORDER BY [Name]",
            SqlDialect.SqlServer);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(
                "SELECT \"Name\", NVL(Nick, 'x') || ' y' AS Label, GETDATE() FROM public.Customers WHERE Joined >= :since ORDER BY \"Name\" LIMIT 10"));
            Assert.That(result.Converted, Is.EqualTo(new[]
            {
                "TOP (10) → LIMIT 10",
                "[names] → \"names\"",
                "ISNULL() → NVL()",
                "+ → || to join text",
                "dbo → public",
                "@since → :since",
            }));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [Test]
    public void Converts_Redshift_to_SQL_Server()
    {
        var result = FromRedshift(
            "SELECT TOP 10 \"Name\", NVL(nick, 'it\\'s'), LEN(a), DATEADD(day, 7, d) FROM orders WHERE id = $1 ORDER BY \"Name\"",
            SqlDialect.SqlServer);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(
                "SELECT TOP 10 [Name], ISNULL(nick, 'it''s'), LEN(a), DATEADD(day, 7, d) FROM orders WHERE id = @p1 ORDER BY [Name]"));
            Assert.That(result.Converted, Is.EqualTo(new[]
            {
                "\\ escapes in text → the characters they stand for, as Redshift reads them",
                "\"names\" → [names]",
                "NVL() → ISNULL()",
                "$1 → @p1",
            }));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    // ---- To Redshift ----

    // Paging.
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t ORDER BY a OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY", "SELECT a FROM t ORDER BY a LIMIT 10 OFFSET 20")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t ORDER BY a OFFSET @skip ROWS FETCH NEXT @take ROWS ONLY", "SELECT a FROM t ORDER BY a LIMIT :take OFFSET :skip")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t FETCH FIRST 5 ROWS ONLY", "SELECT a FROM t LIMIT 5")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t OFFSET 20 LIMIT 10", "SELECT a FROM t LIMIT 10 OFFSET 20")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t LIMIT $1 OFFSET $2", "SELECT a FROM t LIMIT $1 OFFSET $2")]
    [TestCase(SqlDialect.MySql, "SELECT a FROM t WHERE b = ? LIMIT 10, 5", "SELECT a FROM t WHERE b = $1 LIMIT 5 OFFSET 10")]
    // Names, parameters, booleans, ILIKE and :: casts, as PostgreSQL's.
    [TestCase(SqlDialect.PostgreSql, "SELECT \"Full Name\", a::int FROM t WHERE b ILIKE 'x%' AND c = TRUE AND d = $1", "SELECT \"Full Name\", a::int FROM t WHERE b ILIKE 'x%' AND c = TRUE AND d = $1")]
    [TestCase(SqlDialect.BigQuery, "SELECT `a` FROM t WHERE b = @b", "SELECT \"a\" FROM t WHERE b = :b")]
    [TestCase(SqlDialect.Oracle, "SELECT SYSDATE, SYSTIMESTAMP FROM DUAL", "SELECT SYSDATE, GETDATE()")]
    // Text: a backslash is an escape in Redshift.
    [TestCase(SqlDialect.SqlServer, @"SELECT 'C:\temp', 'it''s' FROM t", @"SELECT 'C:\\temp', 'it''s' FROM t")]
    [TestCase(SqlDialect.PostgreSql, @"SELECT E'a\tb' FROM t", @"SELECT E'a\tb' FROM t")]
    [TestCase(SqlDialect.MySql, @"SELECT 'it\'s', 'C:\\temp' FROM t", @"SELECT 'it''s', 'C:\\temp' FROM t")]
    [TestCase(SqlDialect.Snowflake, @"SELECT 'C:\\temp' FROM t", @"SELECT 'C:\\temp' FROM t")]
    [TestCase(SqlDialect.BigQuery, @"SELECT 'a\nb', 'it\'s' FROM t", "SELECT 'a\nb', 'it''s' FROM t")]
    // Functions Redshift shares with SQL Server, and its current time.
    [TestCase(SqlDialect.SqlServer, "SELECT LEN(a), DATEADD(month, 1, d), DATEDIFF(day, d, e), CHARINDEX('x', a), CONVERT(VARCHAR(10), a) FROM t",
        "SELECT LEN(a), DATEADD(month, 1, d), DATEDIFF(day, d, e), CHARINDEX('x', a), CONVERT(VARCHAR(10), a) FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT DATEPART(year, d), EOMONTH(d), IIF(a = 1, 'x', 'y') FROM t",
        "SELECT DATE_PART(year, d), LAST_DAY(d), CASE WHEN a = 1 THEN 'x' ELSE 'y' END FROM t")]
    [TestCase(SqlDialect.Snowflake, "SELECT IFF(a = 1, 'x', 'y'), NVL(a, 0), LISTAGG(b, ',') WITHIN GROUP (ORDER BY b) FROM t",
        "SELECT CASE WHEN a = 1 THEN 'x' ELSE 'y' END, NVL(a, 0), LISTAGG(b, ',') WITHIN GROUP (ORDER BY b) FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT STRING_AGG(a, ',') WITHIN GROUP (ORDER BY a) FROM t", "SELECT LISTAGG(a, ',') WITHIN GROUP (ORDER BY a) FROM t")]
    [TestCase(SqlDialect.MySql, "SELECT IFNULL(a, 0) FROM t", "SELECT NVL(a, 0) FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT CAST(a AS TEXT), b::bytea FROM t", "SELECT CAST(a AS VARCHAR(MAX)), b::VARBYTE FROM t")]
    [TestCase(SqlDialect.BigQuery, "SELECT CAST(a AS STRING), CAST(b AS INT64) FROM t", "SELECT CAST(a AS VARCHAR(MAX)), CAST(b AS BIGINT) FROM t")]
    [TestCase(SqlDialect.BigQuery, "SELECT DATE_SUB(d, INTERVAL 30 DAY) FROM t", "SELECT DATEADD(day, -30, d) FROM t")]
    [TestCase(SqlDialect.Sqlite, "SELECT GROUP_CONCAT(a, ';'), CAST(b AS BLOB) FROM t", "SELECT LISTAGG(a, ';'), CAST(b AS VARBYTE) FROM t")]
    // QUALIFY, which Redshift has, and a recursive CTE, which needs RECURSIVE and its column list.
    [TestCase(SqlDialect.Snowflake, "SELECT a FROM t QUALIFY ROW_NUMBER() OVER (ORDER BY a) = 1", "SELECT a FROM t QUALIFY ROW_NUMBER() OVER (ORDER BY a) = 1")]
    [TestCase(SqlDialect.SqlServer, "WITH n AS (SELECT 1 AS x UNION ALL SELECT x + 1 FROM n WHERE x < 5) SELECT x FROM n",
        "WITH RECURSIVE n (x) AS (SELECT 1 AS x UNION ALL SELECT x + 1 FROM n WHERE x < 5) SELECT x FROM n")]
    public void Converts_to_Redshift(SqlDialect from, string sql, string expected)
    {
        var result = ToRedshift(sql, from);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(expected));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [TestCase(SqlDialect.SqlServer, "SELECT GETUTCDATE() FROM t", "SELECT GETDATE() FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT NOW(), CURRENT_TIMESTAMP FROM t", "SELECT GETDATE(), GETDATE() FROM t")]
    [TestCase(SqlDialect.BigQuery, "SELECT CURRENT_TIMESTAMP(), CURRENT_DATE() FROM t", "SELECT GETDATE(), CURRENT_DATE FROM t")]
    [TestCase(SqlDialect.Sqlite, "SELECT datetime('now'), CURRENT_TIMESTAMP FROM t", "SELECT GETDATE(), GETDATE() FROM t")]
    public void Converts_the_current_time_to_GETDATE_and_says_its_time_zone(SqlDialect from, string sql, string expected)
    {
        var result = ToRedshift(sql, from);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(expected));
            Assert.That(result.KeptAsWritten, Is.All.EqualTo("Redshift's GETDATE() is in the session's time zone, which is UTC unless it's set."));
        });
    }

    [Test]
    public void Doubles_the_backslashes_of_standard_text_and_says_so()
    {
        var result = ToRedshift(@"SELECT 'C:\temp' FROM t", SqlDialect.PostgreSql);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(@"SELECT 'C:\\temp' FROM t"));
            Assert.That(result.Converted, Is.EqualTo(new[] { "\\ in text → \\\\, as Redshift reads \\ as an escape" }));
        });
    }

    [TestCase(SqlDialect.PostgreSql, "INSERT INTO t (a) VALUES (1) ON CONFLICT (a) DO NOTHING", "ON CONFLICT has no Redshift form, so it is kept as written. Redshift would use MERGE.")]
    [TestCase(SqlDialect.PostgreSql, "INSERT INTO t (a) VALUES (1) RETURNING a", "RETURNING has no Redshift form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT DISTINCT ON (a) a, b FROM t ORDER BY a, b", "DISTINCT ON has no Redshift form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT SUM(a) OVER (ORDER BY b RANGE BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW) FROM t", "A RANGE window frame has no Redshift form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT STRING_AGG(a, ',' ORDER BY a) FROM t", "STRING_AGG(a, ',' ORDER BY a) has no direct Redshift form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT ARRAY_AGG(a), GENERATE_SERIES(1, 5) FROM t", "ARRAY_AGG(a) has no direct Redshift form")]
    [TestCase(SqlDialect.SqlServer, "SELECT TRY_CONVERT(INT, a) FROM t", "TRY_CONVERT(INT, a) has no direct Redshift form")]
    [TestCase(SqlDialect.SqlServer, "SELECT CONVERT(VARCHAR(10), d, 120) FROM t", "CONVERT(VARCHAR(10), d, 120) has no direct Redshift form")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t ORDER BY a OFFSET (@page - 1) * 10 ROWS FETCH NEXT 10 ROWS ONLY",
        "OFFSET (@page - 1) * 10 ROWS FETCH NEXT 10 ROWS ONLY is kept as written: Redshift's LIMIT and OFFSET take a number or a parameter")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t ORDER BY a FETCH FIRST 5 ROWS WITH TIES", "FETCH FIRST 5 ROWS WITH TIES is kept as written: Redshift has no WITH TIES in its paging.")]
    [TestCase(SqlDialect.BigQuery, "SELECT SUM(a) OVER w FROM t WINDOW w AS (ORDER BY b)", "WINDOW has no direct Redshift form")]
    public void Keeps_what_has_no_Redshift_form_and_says_why(SqlDialect from, string sql, string why)
    {
        var result = ToRedshift(sql, from);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(sql));
            Assert.That(result.KeptAsWritten, Has.Some.StartsWith(why));
        });
    }

    // ---- From Redshift ----

    // Paging: TOP is SQL Server's, and LIMIT the others'.
    [TestCase(SqlDialect.PostgreSql, "SELECT TOP 5 a FROM t ORDER BY a", "SELECT a FROM t ORDER BY a LIMIT 5")]
    [TestCase(SqlDialect.Oracle, "SELECT TOP 5 a FROM t ORDER BY a", "SELECT a FROM t ORDER BY a FETCH FIRST 5 ROWS ONLY")]
    [TestCase(SqlDialect.MySql, "SELECT TOP 5 a FROM t", "SELECT a FROM t LIMIT 5")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t ORDER BY a LIMIT 10 OFFSET 20", "SELECT a FROM t ORDER BY a OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t LIMIT $1 OFFSET $2", "SELECT a FROM t LIMIT $1 OFFSET $2")]
    // Text: Redshift's escapes read, or kept for a dialect that reads them too.
    [TestCase(SqlDialect.PostgreSql, @"SELECT 'it\'s', 'C:\\temp' FROM t", @"SELECT 'it''s', 'C:\temp' FROM t")]
    [TestCase(SqlDialect.MySql, @"SELECT 'it\'s', 'C:\\temp' FROM t", @"SELECT 'it''s', 'C:\\temp' FROM t")]
    [TestCase(SqlDialect.Snowflake, @"SELECT 'it\'s', 'C:\\temp' FROM t", @"SELECT 'it''s', 'C:\\temp' FROM t")]
    [TestCase(SqlDialect.BigQuery, @"SELECT 'it\'s' FROM t", @"SELECT 'it\'s' FROM t")]
    // Functions.
    [TestCase(SqlDialect.PostgreSql, "SELECT GETDATE(), NVL(a, 0), LEN(a), DATEADD(day, 7, d) FROM t", "SELECT NOW(), COALESCE(a, 0), LENGTH(a), (d + INTERVAL '7 day') FROM t")]
    [TestCase(SqlDialect.Snowflake, "SELECT GETDATE(), NVL(a, 0), LISTAGG(b, ',') WITHIN GROUP (ORDER BY b) FROM t", "SELECT CURRENT_TIMESTAMP(), NVL(a, 0), LISTAGG(b, ',') WITHIN GROUP (ORDER BY b) FROM t")]
    [TestCase(SqlDialect.MySql, "SELECT GETDATE(), NVL(a, 0), DATEADD(day, 7, d) FROM t", "SELECT NOW(), IFNULL(a, 0), DATE_ADD(d, INTERVAL 7 DAY) FROM t")]
    [TestCase(SqlDialect.Oracle, "SELECT SYSDATE, NVL(a, 0) FROM t", "SELECT SYSDATE, NVL(a, 0) FROM t")]
    // Recursive CTEs.
    [TestCase(SqlDialect.SqlServer, "WITH RECURSIVE n (x) AS (SELECT 1 UNION ALL SELECT x + 1 FROM n WHERE x < 5) SELECT x FROM n",
        "WITH n (x) AS (SELECT 1 UNION ALL SELECT x + 1 FROM n WHERE x < 5) SELECT x FROM n")]
    public void Converts_from_Redshift(SqlDialect to, string sql, string expected)
    {
        var result = FromRedshift(sql, to);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(expected));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [TestCase(SqlDialect.PostgreSql, "SELECT APPROXIMATE COUNT(DISTINCT a) FROM t", "APPROXIMATE COUNT is Redshift's estimate, which PostgreSQL has no form for")]
    [TestCase(SqlDialect.PostgreSql, "SELECT LISTAGG(b, ',') WITHIN GROUP (ORDER BY b) FROM t", "LISTAGG(b, ',') has no direct PostgreSQL form")]
    [TestCase(SqlDialect.SqlServer, "SELECT CONVERT_TIMEZONE('UTC', 'EST', d) FROM t", "CONVERT_TIMEZONE('UTC', 'EST', d) has no direct SQL Server form")]
    [TestCase(SqlDialect.SqlServer, "SELECT c.orders[0].id FROM customers c", "[0] is kept as written, but it's a subscript of a SUPER value in Redshift")]
    [TestCase(SqlDialect.PostgreSql, "SELECT DATEDIFF(day, d, e) FROM t", "DATEDIFF(day, d, e) has no direct PostgreSQL form")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t QUALIFY ROW_NUMBER() OVER (ORDER BY a) = 1", "QUALIFY has no SQL Server form")]
    public void Keeps_what_only_Redshift_has_and_says_why(SqlDialect to, string sql, string why)
    {
        var result = FromRedshift(sql, to);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(sql));
            Assert.That(result.KeptAsWritten, Has.Some.StartsWith(why));
        });
    }

    [Test]
    public void Converts_between_Redshift_and_PostgreSQL_only_where_they_differ()
    {
        const string Sql = "SELECT a, b::int FROM t WHERE c ILIKE 'x%' AND d = $1 ORDER BY a LIMIT 10";

        Assert.Multiple(() =>
        {
            Assert.That(ToRedshift(Sql, SqlDialect.PostgreSql).Sql, Is.EqualTo(Sql));
            Assert.That(FromRedshift(Sql, SqlDialect.PostgreSql).Sql, Is.EqualTo(Sql));
            Assert.That(ToRedshift(Sql, SqlDialect.PostgreSql).Converted, Is.Empty);
            Assert.That(FromRedshift(Sql, SqlDialect.PostgreSql).Converted, Is.Empty);
        });
    }
}
