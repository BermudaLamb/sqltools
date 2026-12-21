using SqlTools.Breakdowns.LinqToSql;

namespace SqlTools.LinqToSql.Tests;

/// <summary>#181: a query converted to and from BigQuery's GoogleSQL.</summary>
[TestFixture]
public class BigQueryDialectConverterTests
{
    private const string AllRows = "9223372036854775807";

    private static SqlConversion ToBigQuery(string sql, SqlDialect from) => SqlDialectConverter.Convert(sql, from, SqlDialect.BigQuery);

    private static SqlConversion FromBigQuery(string sql, SqlDialect to) => SqlDialectConverter.Convert(sql, SqlDialect.BigQuery, to);

    [Test]
    public void Converts_SQL_Server_to_BigQuery()
    {
        var result = ToBigQuery(
            "SELECT TOP (10) [Name], ISNULL(Nick, 'x') + ' y' AS Label FROM Customers WHERE Joined >= @since ORDER BY [Name]",
            SqlDialect.SqlServer);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(
                "SELECT `Name`, COALESCE(Nick, 'x') || ' y' AS Label FROM Customers WHERE Joined >= @since ORDER BY `Name` LIMIT 10"));
            Assert.That(result.Converted, Is.EqualTo(new[]
            {
                "TOP (10) → LIMIT 10",
                "[names] → `names`",
                "ISNULL() → COALESCE()",
                "+ → || to join text",
            }));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [Test]
    public void Converts_BigQuery_to_SQL_Server()
    {
        var result = FromBigQuery(
            "SELECT t.`id`, IFNULL(t.nick, \"none\") FROM `my-project.sales.orders` t WHERE t.id = @id ORDER BY t.id LIMIT 10 OFFSET 5",
            SqlDialect.SqlServer);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(
                "SELECT t.[id], ISNULL(t.nick, 'none') FROM [my-project].[sales].[orders] t WHERE t.id = @id ORDER BY t.id OFFSET 5 ROWS FETCH NEXT 10 ROWS ONLY"));
            Assert.That(result.Converted, Is.EqualTo(new[]
            {
                "\"text\" → 'text'",
                "`project.dataset.table` → `project`.`dataset`.`table`",
                "`names` → [names]",
                "IFNULL() → ISNULL()",
                "LIMIT 10 OFFSET 5 → OFFSET 5 ROWS FETCH NEXT 10 ROWS ONLY",
            }));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    // ---- To BigQuery ----

    // Paging.
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t ORDER BY a OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY", "SELECT a FROM t ORDER BY a LIMIT 10 OFFSET 20")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t ORDER BY a OFFSET 20 ROWS", "SELECT a FROM t ORDER BY a LIMIT " + AllRows + " OFFSET 20")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t FETCH FIRST 5 ROWS ONLY", "SELECT a FROM t LIMIT 5")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t OFFSET 20 LIMIT 10", "SELECT a FROM t LIMIT 10 OFFSET 20")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t LIMIT ALL", "SELECT a FROM t")]
    // Names and parameters.
    [TestCase(SqlDialect.PostgreSql, "SELECT \"Full Name\" FROM t WHERE a = :name", "SELECT `Full Name` FROM t WHERE a = @name")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t WHERE a = $1 LIMIT $2", "SELECT a FROM t WHERE a = ? LIMIT ?")]
    [TestCase(SqlDialect.MySql, "SELECT `a` FROM t WHERE b = 'it\\'s' AND c = ? LIMIT 5", "SELECT `a` FROM t WHERE b = 'it\\'s' AND c = ? LIMIT 5")]
    // Text.
    [TestCase(SqlDialect.PostgreSql, "SELECT 'a\nb' FROM t", "SELECT 'a\\nb' FROM t")]
    [TestCase(SqlDialect.Snowflake, @"SELECT 'C:\\temp' FROM t", @"SELECT 'C:\\temp' FROM t")]
    // Functions.
    [TestCase(SqlDialect.SqlServer, "SELECT ISNULL(a, 0), LEN(a), GETDATE() FROM t", "SELECT COALESCE(a, 0), LENGTH(a), CURRENT_TIMESTAMP() FROM t")]
    [TestCase(SqlDialect.Snowflake, "SELECT IFF(a = 1, 'x', 'y'), NVL(a, 0) FROM t", "SELECT IF(a = 1, 'x', 'y'), IFNULL(a, 0) FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT CHARINDEX('x', a) FROM t", "SELECT STRPOS(a, 'x') FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT TRY_CAST(a AS VARCHAR(50)), CAST(b AS BIT) FROM t", "SELECT SAFE_CAST(a AS STRING), CAST(b AS BOOL) FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a || b FROM t", "SELECT a || b FROM t")]
    // Set operations, which need ALL or DISTINCT.
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t UNION SELECT a FROM u", "SELECT a FROM t UNION DISTINCT SELECT a FROM u")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t UNION (SELECT a FROM u)", "SELECT a FROM t UNION DISTINCT (SELECT a FROM u)")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t UNION ALL SELECT a FROM u", "SELECT a FROM t UNION ALL SELECT a FROM u")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t MINUS SELECT a FROM u", "SELECT a FROM t EXCEPT DISTINCT SELECT a FROM u")]
    [TestCase(SqlDialect.Snowflake, "SELECT * EXCLUDE (a) FROM t QUALIFY b = 1", "SELECT * EXCEPT (a) FROM t QUALIFY b = 1")]
    public void Converts_to_BigQuery(SqlDialect from, string sql, string expected)
    {
        var result = ToBigQuery(sql, from);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(expected));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [Test]
    public void Escapes_text_as_BigQuery_reads_it()
    {
        var result = ToBigQuery(@"SELECT 'it''s', N'x', 'C:\temp' FROM t", SqlDialect.SqlServer);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(@"SELECT 'it\'s', 'x', 'C:\\temp' FROM t"));
            Assert.That(result.Converted, Is.EqualTo(new[]
            {
                "'' in text → \\'",
                "N'text' → 'text'",
                "\\ in text → \\\\, as BigQuery reads \\ as an escape",
            }));
        });
    }

    [Test]
    public void Converts_parameters_in_order_to_BigQuerys_placeholders()
    {
        var result = ToBigQuery("SELECT a FROM t WHERE a = $1 AND b = $2 LIMIT $3", SqlDialect.PostgreSql);
        var mixed = ToBigQuery("SELECT a FROM t OFFSET $1 LIMIT $2", SqlDialect.PostgreSql);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo("SELECT a FROM t WHERE a = ? AND b = ? LIMIT ?"));
            Assert.That(result.Converted, Is.EqualTo(new[] { "$1 → ?", "$2 → ?", "$3 → ?" }));
            Assert.That(mixed.Sql, Is.EqualTo("SELECT a FROM t LIMIT $2 OFFSET $1"));
            Assert.That(mixed.KeptAsWritten, Is.EqualTo(new[]
            {
                "BigQuery's ? takes its values in order, once each, and these aren't, so they are kept as written: $2, $1.",
            }));
        });
    }

    [TestCase("SELECT DATEADD(day, -30, d) FROM t", "SELECT DATE_ADD(d, INTERVAL -30 DAY) FROM t", "DATEADD(day, n, x) → DATE_ADD(x, INTERVAL n DAY)",
        "BigQuery's DATE_ADD takes a DATE. For a DATETIME or a TIMESTAMP it would be DATETIME_ADD or TIMESTAMP_ADD.")]
    [TestCase("SELECT DATEADD(hour, 2, d) FROM t", "SELECT TIMESTAMP_ADD(d, INTERVAL 2 HOUR) FROM t", "DATEADD(hour, n, x) → TIMESTAMP_ADD(x, INTERVAL n HOUR)",
        "BigQuery's TIMESTAMP_ADD takes a TIMESTAMP. For a DATETIME it would be DATETIME_ADD.")]
    public void Converts_DATEADD_and_says_what_type_it_takes(string sql, string expected, string converted, string note)
    {
        var result = ToBigQuery(sql, SqlDialect.SqlServer);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(expected));
            Assert.That(result.Converted, Is.EqualTo(new[] { converted }));
            Assert.That(result.KeptAsWritten, Is.EqualTo(new[] { note }));
        });
    }

    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t WHERE a ILIKE 'x%'", "ILIKE has no BigQuery form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a::int FROM t", "A :: cast has no BigQuery form")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM #Orders", "#Orders is kept as written, but # starts a comment in BigQuery.")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM dbo.t", "dbo. is kept as written, but it's a dataset's name in BigQuery")]
    [TestCase(SqlDialect.SqlServer, "SELECT DATEADD(day, @n, a) FROM t", "DATEADD(day, @n, a) has no direct BigQuery form, so it is kept as written. BigQuery would add an INTERVAL.")]
    [TestCase(SqlDialect.SqlServer, "SELECT DATEDIFF(day, a, b) FROM t", "DATEDIFF(day, a, b) has no direct BigQuery form")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t ORDER BY a OFFSET (@page - 1) * 10 ROWS FETCH NEXT 10 ROWS ONLY",
        "OFFSET (@page - 1) * 10 ROWS FETCH NEXT 10 ROWS ONLY is kept as written: BigQuery's LIMIT and OFFSET take a number or a parameter")]
    public void Keeps_what_has_no_BigQuery_form_and_says_why(SqlDialect from, string sql, string why)
    {
        var result = ToBigQuery(sql, from);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(sql));
            Assert.That(result.KeptAsWritten.Single(), Does.StartWith(why));
        });
    }

    // ---- From BigQuery ----

    // Parameters.
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t WHERE a = ? AND b = ? LIMIT 5", "SELECT a FROM t WHERE a = $1 AND b = $2 LIMIT 5")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t WHERE a = ? LIMIT 5", "SELECT a FROM t WHERE a = :1 FETCH FIRST 5 ROWS ONLY")]
    [TestCase(SqlDialect.MySql, "SELECT a FROM t WHERE a = ? LIMIT 5", "SELECT a FROM t WHERE a = ? LIMIT 5")]
    [TestCase(SqlDialect.Snowflake, "SELECT a FROM t WHERE a = ? LIMIT 5", "SELECT a FROM t WHERE a = ? LIMIT 5")]
    // Text, names and comments.
    [TestCase(SqlDialect.SqlServer, @"SELECT a FROM t WHERE b = 'it\'s' OR c = r'C:\temp'", @"SELECT a FROM t WHERE b = 'it''s' OR c = 'C:\temp'")]
    [TestCase(SqlDialect.PostgreSql, "SELECT \"a\\tb\" FROM t", "SELECT 'a\tb' FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT `a b` FROM t", "SELECT \"a b\" FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a # note\nFROM t", "SELECT a -- note\nFROM t")]
    // The current time, which is UTC.
    [TestCase(SqlDialect.SqlServer, "SELECT CURRENT_TIMESTAMP(), CURRENT_DATE() FROM t", "SELECT GETUTCDATE(), CAST(GETUTCDATE() AS DATE) FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT CURRENT_TIMESTAMP(), CURRENT_DATE() FROM t", "SELECT NOW(), CAST(NOW() AT TIME ZONE 'UTC' AS DATE) FROM t")]
    [TestCase(SqlDialect.MySql, "SELECT CURRENT_TIMESTAMP(), CURRENT_DATE() FROM t", "SELECT UTC_TIMESTAMP(), UTC_DATE() FROM t")]
    [TestCase(SqlDialect.Oracle, "SELECT CURRENT_TIMESTAMP(), CURRENT_DATE() FROM t", "SELECT SYSTIMESTAMP, TRUNC(SYS_EXTRACT_UTC(SYSTIMESTAMP)) FROM t")]
    [TestCase(SqlDialect.Snowflake, "SELECT CURRENT_TIMESTAMP(), CURRENT_DATE() FROM t", "SELECT CURRENT_TIMESTAMP(), CURRENT_DATE() FROM t")]
    // Functions.
    [TestCase(SqlDialect.SqlServer, "SELECT IF(a = 1, 'x', 'y'), STRPOS(a, 'x') FROM t", "SELECT IIF(a = 1, 'x', 'y'), CHARINDEX('x', a) FROM t")]
    [TestCase(SqlDialect.MySql, "SELECT IF(a = 1, 'x', 'y'), STRPOS(a, 'x'), DATE_SUB(d, INTERVAL 2 HOUR) FROM t", "SELECT IF(a = 1, 'x', 'y'), INSTR(a, 'x'), DATE_SUB(d, INTERVAL 2 HOUR) FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT DATE_ADD(d, INTERVAL 3 DAY), DATE_SUB(d, INTERVAL 1 MONTH) FROM t", "SELECT (d + INTERVAL '3 day'), (d - INTERVAL '1 month') FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT DATE_SUB(d, INTERVAL 30 DAY), TIMESTAMP_ADD(e, INTERVAL 2 HOUR) FROM t", "SELECT DATEADD(day, -30, d), DATEADD(hour, 2, e) FROM t")]
    [TestCase(SqlDialect.Snowflake, "SELECT SAFE_CAST(a AS INT64), CAST(b AS FLOAT64) FROM t", "SELECT TRY_CAST(a AS BIGINT), CAST(b AS FLOAT) FROM t")]
    [TestCase(SqlDialect.Snowflake, "SELECT * EXCEPT (a) FROM t", "SELECT * EXCLUDE (a) FROM t")]
    // Set operations and paging.
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t UNION DISTINCT SELECT a FROM u", "SELECT a FROM t UNION SELECT a FROM u")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t LIMIT 5", "SELECT TOP (5) a FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t LIMIT " + AllRows + " OFFSET 10", "SELECT a FROM t OFFSET 10")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t LIMIT " + AllRows + " OFFSET 10", "SELECT a FROM t OFFSET 10 ROWS")]
    public void Converts_from_BigQuery(SqlDialect to, string sql, string expected)
    {
        var result = FromBigQuery(sql, to);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(expected));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [Test]
    public void Says_what_it_changed_in_BigQuerys_own_text()
    {
        var text = FromBigQuery("SELECT r'a\\b', '''x''', 'it\\'s' # note\nFROM `p.d.t` WHERE a = ?", SqlDialect.PostgreSql);
        var same = FromBigQuery("SELECT a FROM t WHERE a = ?", SqlDialect.MySql);

        Assert.Multiple(() =>
        {
            Assert.That(text.Sql, Is.EqualTo("SELECT 'a\\b', 'x', 'it''s' -- note\nFROM \"p\".\"d\".\"t\" WHERE a = $1"));
            Assert.That(text.Converted, Is.EqualTo(new[]
            {
                "r'text' → 'text'",
                "'''text''' → 'text'",
                "\\ escapes in text → the characters they stand for",
                "# comments → -- comments",
                "`project.dataset.table` → `project`.`dataset`.`table`",
                "? → $1",
                "`names` → \"names\"",
            }));
            Assert.That(same.Converted, Is.Empty);
        });
    }

    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t QUALIFY ROW_NUMBER() OVER (PARTITION BY b ORDER BY c) = 1", "QUALIFY has no PostgreSQL form")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t QUALIFY ROW_NUMBER() OVER (PARTITION BY b ORDER BY c) = 1", "QUALIFY has no SQL Server form")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t QUALIFY ROW_NUMBER() OVER (PARTITION BY b ORDER BY c) = 1", "QUALIFY has no Oracle form")]
    [TestCase(SqlDialect.MySql, "SELECT a FROM t QUALIFY ROW_NUMBER() OVER (PARTITION BY b ORDER BY c) = 1", "QUALIFY has no direct MySQL form")]
    [TestCase(SqlDialect.Oracle, "SELECT DATE_ADD(d, INTERVAL 1 DAY) FROM t", "DATE_ADD(d, INTERVAL 1 DAY) has no direct Oracle form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT SAFE_CAST(a AS INT64) FROM t", "SAFE_CAST(a AS INT64) has no direct PostgreSQL form")]
    [TestCase(SqlDialect.SqlServer, "SELECT SAFE.LOG(a) FROM t", "SAFE. gives NULL where the function would fail in BigQuery")]
    [TestCase(SqlDialect.PostgreSql, "SELECT * EXCEPT (a) FROM t", "* EXCEPT (…) has no direct PostgreSQL form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t FOR SYSTEM_TIME AS OF b", "FOR SYSTEM_TIME AS OF is kept as written, but PostgreSQL has no direct form for it.")]
    [TestCase(SqlDialect.Snowflake, "SELECT SUM(a) OVER w FROM t WINDOW w AS (ORDER BY b)", "WINDOW has no direct Snowflake form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT b'abc' FROM t", "b'…' is kept as written, but it's bytes in BigQuery, which PostgreSQL writes another way.")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM proj.sales.orders", "proj.sales.orders is kept as written, but a PostgreSQL table has no project")]
    public void Keeps_what_only_BigQuery_has_and_says_why(SqlDialect to, string sql, string why)
    {
        var result = FromBigQuery(sql, to);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(sql));
            Assert.That(result.KeptAsWritten.Single(), Does.StartWith(why));
        });
    }
}
