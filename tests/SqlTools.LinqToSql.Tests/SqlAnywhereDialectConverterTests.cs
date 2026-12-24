using SqlTools.Breakdowns.LinqToSql;
using SqlTools.Breakdowns.SqlAnywhere;

namespace SqlTools.LinqToSql.Tests;

/// <summary>#184: a query converted to and from SAP SQL Anywhere, in Watcom SQL and Transact-SQL.</summary>
[TestFixture]
public class SqlAnywhereDialectConverterTests
{
    private const string LimitNote =
        "LIMIT is a keyword only when the database's reserved_keywords option has it, which SQL Anywhere 12 doesn't by default: TOP n START AT m runs without it.";

    private static SqlConversion ToSqlAnywhere(string sql, SqlDialect from) => SqlDialectConverter.Convert(sql, from, SqlDialect.SqlAnywhere);

    private static SqlConversion ToTransactSql(string sql, SqlDialect from) =>
        SqlDialectConverter.Convert(sql, from, SqlDialect.SqlAnywhere, SqlAnywhereSyntax.TransactSql);

    private static SqlConversion FromSqlAnywhere(string sql, SqlDialect to) => SqlDialectConverter.Convert(sql, SqlDialect.SqlAnywhere, to);

    [Test]
    public void Converts_SQL_Server_to_SQL_Anywhere()
    {
        var result = ToSqlAnywhere(
            "SELECT [Name], ISNULL(Nick, 'x') + ' y' AS Label, LEN(Name), GETDATE() FROM dbo.Customers WHERE Joined >= @since ORDER BY [Name] OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY",
            SqlDialect.SqlServer);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(
                "SELECT TOP 10 START AT 21 [Name], ISNULL(Nick, 'x') + ' y' AS Label, LENGTH(Name), GETDATE() FROM dbo.Customers WHERE Joined >= :since ORDER BY [Name]"));
            Assert.That(result.Converted, Is.EqualTo(new[]
            {
                "LEN() → LENGTH()",
                "@since → :since",
                "OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY → TOP 10 START AT 21",
            }));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [Test]
    public void Converts_SQL_Anywhere_to_SQL_Server()
    {
        var result = FromSqlAnywhere(
            "SELECT TOP 10 START AT 21 c.id, \"Full Name\", c.a || c.b, IFNULL(c.nick, '-'), CURRENT TIMESTAMP FROM customers c WHERE c.region = :region ORDER BY c.id",
            SqlDialect.SqlServer);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(
                "SELECT c.id, [Full Name], c.a + c.b, ISNULL(c.nick, '-'), CURRENT_TIMESTAMP FROM customers c WHERE c.region = @region ORDER BY c.id OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY"));
            Assert.That(result.Converted, Is.EqualTo(new[]
            {
                "\"names\" → [names]",
                "|| → + to join text",
                "IFNULL() → ISNULL()",
                ":region → @region",
                "TOP 10 START AT 21 → OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY",
                "CURRENT TIMESTAMP → CURRENT_TIMESTAMP",
            }));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [Test]
    public void Converts_SQL_Anywhere_to_PostgreSQL()
    {
        var result = FromSqlAnywhere(
            "SELECT FIRST name, IF score > 50 THEN 'pass' ELSE 'fail' ENDIF AS grade FROM results WHERE taken < CURRENT DATE AND id = ? ORDER BY score DESC",
            SqlDialect.PostgreSql);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(
                "SELECT name, CASE WHEN score > 50 THEN 'pass' ELSE 'fail' END AS grade FROM results WHERE taken < CURRENT_DATE AND id = $1 ORDER BY score DESC LIMIT 1"));
            Assert.That(result.Converted, Is.EqualTo(new[]
            {
                "? → $1",
                "IF … THEN … ELSE … ENDIF → CASE WHEN … THEN … ELSE … END",
                "FIRST → LIMIT 1",
                "CURRENT DATE → CURRENT_DATE",
            }));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [Test]
    public void Converts_between_SQL_Anywhere_and_SQL_Server_only_where_they_differ()
    {
        const string Sql = "SELECT TOP 10 a, ISNULL(b, 0), CONVERT(VARCHAR(10), d, 101) FROM dbo.t WHERE c = @c AND d > DATEADD(day, -7, GETDATE()) ORDER BY a";

        Assert.Multiple(() =>
        {
            Assert.That(ToTransactSql(Sql, SqlDialect.SqlServer).Sql, Is.EqualTo(Sql));
            Assert.That(ToTransactSql(Sql, SqlDialect.SqlServer).Converted, Is.Empty);
            Assert.That(ToTransactSql(Sql, SqlDialect.SqlServer).KeptAsWritten, Is.Empty);
            Assert.That(FromSqlAnywhere(Sql, SqlDialect.SqlServer).Sql, Is.EqualTo(Sql));
            Assert.That(FromSqlAnywhere(Sql, SqlDialect.SqlServer).Converted, Is.Empty);
            Assert.That(FromSqlAnywhere(Sql, SqlDialect.SqlServer).KeptAsWritten, Is.Empty);
        });
    }

    // ---- To SQL Anywhere ----

    // Paging: TOP n, and TOP n START AT m, which counts rows from 1.
    [TestCase(SqlDialect.SqlServer, "SELECT TOP (5) a FROM t ORDER BY a", "SELECT TOP 5 a FROM t ORDER BY a")]
    [TestCase(SqlDialect.SqlServer, "SELECT DISTINCT TOP (5) a FROM t", "SELECT DISTINCT TOP 5 a FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT TOP (@n) a FROM t", "SELECT TOP :n a FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t ORDER BY a LIMIT 5", "SELECT TOP 5 a FROM t ORDER BY a")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t ORDER BY a LIMIT 5 OFFSET 10", "SELECT TOP 5 START AT 11 a FROM t ORDER BY a")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t ORDER BY a OFFSET 10", "SELECT TOP ALL START AT 11 a FROM t ORDER BY a")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t FETCH FIRST 5 ROWS ONLY", "SELECT TOP 5 a FROM t")]
    [TestCase(SqlDialect.MySql, "SELECT a FROM t LIMIT 10, 5", "SELECT TOP 5 START AT 11 a FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t LIMIT ALL", "SELECT a FROM t")]
    [TestCase(SqlDialect.SapAse, "SELECT a FROM t ORDER BY a ROWS LIMIT 5 OFFSET 10", "SELECT TOP 5 START AT 11 a FROM t ORDER BY a")]
    [TestCase(SqlDialect.PostgreSql, "SELECT * FROM (SELECT a FROM t ORDER BY a LIMIT 3) x", "SELECT * FROM (SELECT TOP 3 a FROM t ORDER BY a) x")]
    // Names: "names" and [names] as they are, backticks as "names", public. dropped.
    [TestCase(SqlDialect.PostgreSql, "SELECT \"Full Name\" FROM public.t", "SELECT \"Full Name\" FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT [Full Name] FROM dbo.t", "SELECT [Full Name] FROM dbo.t")]
    [TestCase(SqlDialect.MySql, "SELECT `a` FROM t", "SELECT \"a\" FROM t")]
    // Parameters: Watcom SQL's :name and ?.
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t WHERE b = $1 AND c = $2", "SELECT a FROM t WHERE b = ? AND c = ?")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t WHERE b = $2 AND c = $1", "SELECT a FROM t WHERE b = :p2 AND c = :p1")]
    [TestCase(SqlDialect.MySql, "SELECT a FROM t WHERE b = ?", "SELECT a FROM t WHERE b = ?")]
    [TestCase(SqlDialect.Sqlite, "SELECT a FROM t WHERE b = ?", "SELECT a FROM t WHERE b = ?")]
    [TestCase(SqlDialect.BigQuery, "SELECT a FROM t WHERE b = @b", "SELECT a FROM t WHERE b = :b")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t WHERE b = :b", "SELECT a FROM t WHERE b = :b")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t WHERE b = :1", "SELECT a FROM t WHERE b = ?")]
    // Booleans as 1 and 0.
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t WHERE b = TRUE", "SELECT a FROM t WHERE b = 1")]
    // Text: || and + stay as they are.
    [TestCase(SqlDialect.PostgreSql, "SELECT a || ' ' || b FROM t", "SELECT a || ' ' || b FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT a + ' ' + b FROM t", "SELECT a + ' ' + b FROM t")]
    [TestCase(SqlDialect.MySql, @"SELECT 'it\'s' FROM t", "SELECT 'it''s' FROM t")]
    // Functions: ISNULL for NVL and IFNULL, CURRENT TIMESTAMP for the current time, LENGTH, LIST, YMD and CASE.
    [TestCase(SqlDialect.Oracle, "SELECT NVL(a, 0), SYSDATE FROM DUAL", "SELECT ISNULL(a, 0), CURRENT TIMESTAMP")]
    [TestCase(SqlDialect.PostgreSql, "SELECT NOW(), CURRENT_TIMESTAMP, CURRENT_DATE FROM t", "SELECT NOW(), CURRENT TIMESTAMP, CURRENT DATE FROM t")]
    [TestCase(SqlDialect.Snowflake, "SELECT IFF(a > 1, 'x', 'y'), CURRENT_TIMESTAMP() FROM t", "SELECT CASE WHEN a > 1 THEN 'x' ELSE 'y' END, CURRENT TIMESTAMP FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT IIF(a > 1, 'x', 'y'), SYSDATETIME(), GETUTCDATE() FROM t", "SELECT CASE WHEN a > 1 THEN 'x' ELSE 'y' END, CURRENT TIMESTAMP, CURRENT UTC TIMESTAMP FROM t")]
    [TestCase(SqlDialect.MySql, "SELECT IF(a > 1, 'x', 'y'), NOW() FROM t", "SELECT CASE WHEN a > 1 THEN 'x' ELSE 'y' END, NOW() FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT LENGTH(a), CHAR_LENGTH(b) FROM t", "SELECT LENGTH(a), CHAR_LENGTH(b) FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT STRING_AGG(a, ', ' ORDER BY a) FROM t", "SELECT LIST(a, ', ' ORDER BY a) FROM t")]
    [TestCase(SqlDialect.Snowflake, "SELECT LISTAGG(a, ', ') FROM t", "SELECT LIST(a, ', ') FROM t")]
    [TestCase(SqlDialect.MySql, "SELECT GROUP_CONCAT(a) FROM t", "SELECT LIST(a) FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT DATEFROMPARTS(2024, 1, 31) FROM t", "SELECT YMD(2024, 1, 31) FROM t")]
    // What SQL Anywhere has as SQL Server does: CTEs, window functions, INTERSECT, FULL JOIN and APPLY.
    [TestCase(SqlDialect.SqlServer, "WITH c AS (SELECT a FROM t) SELECT a, ROW_NUMBER() OVER (ORDER BY a) FROM c FULL JOIN u ON c.a = u.a CROSS APPLY f(c.a) x", "WITH c AS (SELECT a FROM t) SELECT a, ROW_NUMBER() OVER (ORDER BY a) FROM c FULL JOIN u ON c.a = u.a CROSS APPLY f(c.a) x")]
    [TestCase(SqlDialect.SqlServer, "WITH r AS (SELECT 1 AS n UNION ALL SELECT n + 1 FROM r WHERE n < 5) SELECT n FROM r", "WITH RECURSIVE r AS (SELECT 1 AS n UNION ALL SELECT n + 1 FROM r WHERE n < 5) SELECT n FROM r")]
    public void Converts_to_SQL_Anywhere(SqlDialect from, string sql, string expected)
    {
        var result = ToSqlAnywhere(sql, from);

        Assert.That(result.Sql, Is.EqualTo(expected), string.Join(" | ", result.KeptAsWritten));
    }

    [Test]
    public void To_Transact_SQL_writes_SQL_Servers_names_and_parameters()
    {
        var result = ToTransactSql("SELECT \"Full Name\" FROM t WHERE b = $1 AND c = :c ORDER BY a LIMIT 5 OFFSET 10", SqlDialect.PostgreSql);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo("SELECT TOP 5 START AT 11 [Full Name] FROM t WHERE b = @p1 AND c = @c ORDER BY a"));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [Test]
    public void To_SQL_Anywhere_pages_with_LIMIT_when_the_offset_is_a_variable()
    {
        var result = ToSqlAnywhere("SELECT a FROM t ORDER BY a OFFSET @skip ROWS FETCH NEXT @take ROWS ONLY", SqlDialect.SqlServer);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo("SELECT a FROM t ORDER BY a LIMIT :take OFFSET :skip"));
            Assert.That(result.KeptAsWritten, Is.EqualTo(new[] { LimitNote }));
        });
    }

    // What SQL Anywhere has no form for is kept as written, with why, naming SQL Anywhere.
    [TestCase(SqlDialect.SqlServer, "SELECT TOP (10) PERCENT a FROM t", "TOP (10) PERCENT has no SQL Anywhere form")]
    [TestCase(SqlDialect.SqlServer, "SELECT TOP (5) WITH TIES a FROM t ORDER BY a", "TOP (5) WITH TIES has no SQL Anywhere form")]
    [TestCase(SqlDialect.SqlServer, "SELECT TOP (@n + 1) a FROM t", "TOP (@n + 1) is kept as written: SQL Anywhere's TOP and START AT take a number or a variable")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t ORDER BY a LIMIT 5 OFFSET (:page - 1) * 5", "SQL Anywhere's TOP and START AT take a number or a variable")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t ORDER BY a FETCH FIRST 5 ROWS WITH TIES", "SQL Anywhere has no WITH TIES in its paging")]
    [TestCase(SqlDialect.SqlServer, "SELECT TRY_CONVERT(INT, a) FROM t", "TRY_CONVERT(INT, a) has no SQL Anywhere form")]
    [TestCase(SqlDialect.SqlServer, "SELECT CONCAT(a, b) FROM t", "CONCAT(a, b) has no SQL Anywhere form")]
    [TestCase(SqlDialect.SqlServer, "SELECT STRING_AGG(a, ',') WITHIN GROUP (ORDER BY a) FROM t", "SQL Anywhere would use LIST(value, separator ORDER BY …)")]
    [TestCase(SqlDialect.SqlServer, "INSERT INTO t (a) OUTPUT INSERTED.id VALUES (1)", "OUTPUT has no SQL Anywhere form")]
    [TestCase(SqlDialect.PostgreSql, "INSERT INTO t (a) VALUES (1) ON CONFLICT DO NOTHING", "ON CONFLICT has no SQL Anywhere form")]
    [TestCase(SqlDialect.PostgreSql, "INSERT INTO t (a) VALUES (1) RETURNING id", "RETURNING has no SQL Anywhere form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT DISTINCT ON (a) a, b FROM t", "DISTINCT ON has no SQL Anywhere form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t WHERE b ILIKE 'x%'", "ILIKE has no SQL Anywhere form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a::int FROM t", "A :: cast has no SQL Anywhere form")]
    [TestCase(SqlDialect.Sqlite, "SELECT a FROM t WHERE a IS b", "IS compares two values, NULLs included, and has no direct SQL Anywhere form")]
    [TestCase(SqlDialect.MySql, "SELECT a FROM t WHERE a <=> b", "<=> compares two values, NULLs included, and has no direct SQL Anywhere form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT DATE_TRUNC('day', a) FROM t", "has no direct SQL Anywhere form")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t FOR XML PATH('r')", "FOR XML PATH has no SQL Anywhere form")]
    public void To_SQL_Anywhere_keeps_what_it_has_no_form_for(SqlDialect from, string sql, string note)
    {
        var result = ToSqlAnywhere(sql, from);

        Assert.Multiple(() =>
        {
            Assert.That(result.KeptAsWritten, Has.Some.Contains(note));
            Assert.That(result.KeptAsWritten, Has.None.Contains("SQL Server form"));
        });
    }

    // ---- From SQL Anywhere ----

    // Paging: TOP n START AT m, FIRST, TOP n and LIMIT as each dialect's.
    [TestCase(SqlDialect.PostgreSql, "SELECT TOP 10 START AT 21 a FROM t ORDER BY a", "SELECT a FROM t ORDER BY a LIMIT 10 OFFSET 20")]
    [TestCase(SqlDialect.MySql, "SELECT TOP 10 START AT 21 a FROM t ORDER BY a", "SELECT a FROM t ORDER BY a LIMIT 10 OFFSET 20")]
    [TestCase(SqlDialect.Oracle, "SELECT TOP 10 START AT 21 a FROM t ORDER BY a", "SELECT a FROM t ORDER BY a OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY")]
    [TestCase(SqlDialect.SapAse, "SELECT TOP 10 START AT 21 a FROM t ORDER BY a", "SELECT a FROM t ORDER BY a ROWS LIMIT 10 OFFSET 20")]
    [TestCase(SqlDialect.SqlServer, "SELECT TOP 10 START AT 21 a FROM t", "SELECT a FROM t ORDER BY (SELECT NULL) OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY")]
    [TestCase(SqlDialect.PostgreSql, "SELECT TOP ALL START AT 6 a FROM t ORDER BY a", "SELECT a FROM t ORDER BY a OFFSET 5")]
    [TestCase(SqlDialect.PostgreSql, "SELECT TOP 5 a FROM t ORDER BY a", "SELECT a FROM t ORDER BY a LIMIT 5")]
    [TestCase(SqlDialect.SqlServer, "SELECT FIRST a FROM t ORDER BY a", "SELECT TOP 1 a FROM t ORDER BY a")]
    [TestCase(SqlDialect.Sqlite, "SELECT DISTINCT FIRST a FROM t ORDER BY a", "SELECT DISTINCT a FROM t ORDER BY a LIMIT 1")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t ORDER BY a LIMIT 10 OFFSET 20", "SELECT a FROM t ORDER BY a OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY")]
    [TestCase(SqlDialect.PostgreSql, "SELECT TOP 10 START AT 21 a FROM t ORDER BY a FOR READ ONLY", "SELECT a FROM t ORDER BY a LIMIT 10 OFFSET 20 FOR READ ONLY")]
    [TestCase(SqlDialect.PostgreSql, "SELECT * FROM (SELECT TOP 3 START AT 2 a FROM t ORDER BY a) x", "SELECT * FROM (SELECT a FROM t ORDER BY a LIMIT 3 OFFSET 1) x")]
    // Parameters: ?, :name and @name.
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t WHERE b = ? AND c = ?", "SELECT a FROM t WHERE b = @p1 AND c = @p2")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t WHERE b = ?", "SELECT a FROM t WHERE b = :1")]
    [TestCase(SqlDialect.MySql, "SELECT a FROM t WHERE b = ? AND c = :c", "SELECT a FROM t WHERE b = ? AND c = @c")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t WHERE b = @b", "SELECT a FROM t WHERE b = :b")]
    // Special values, IF expressions, ISNULL and LIST.
    [TestCase(SqlDialect.PostgreSql, "SELECT CURRENT TIMESTAMP, CURRENT TIME, CURRENT USER FROM t", "SELECT CURRENT_TIMESTAMP, CURRENT_TIME, CURRENT_USER FROM t")]
    [TestCase(SqlDialect.SapAse, "SELECT CURRENT TIMESTAMP FROM t", "SELECT GETDATE() FROM t")]
    [TestCase(SqlDialect.MySql, "SELECT IF a IS NULL THEN 0 ENDIF FROM t", "SELECT CASE WHEN a IS NULL THEN 0 END FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT ISNULL(a, b, 0) FROM t", "SELECT COALESCE(a, b, 0) FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT ISNULL(a, b, 0) FROM t", "SELECT COALESCE(a, b, 0) FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT LIST(name) FROM t", "SELECT STRING_AGG(name, ',') FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT LIST(name, '; ') FROM t", "SELECT STRING_AGG(name, '; ') FROM t")]
    [TestCase(SqlDialect.Redshift, "SELECT LIST(name, '; ') FROM t", "SELECT LISTAGG(name, '; ') FROM t")]
    [TestCase(SqlDialect.MySql, "SELECT LIST(name) FROM t", "SELECT GROUP_CONCAT(name) FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT LENGTH(a) FROM t", "SELECT LEN(a) FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a + ' ' + b FROM t", "SELECT a || ' ' || b FROM t")]
    [TestCase(SqlDialect.PostgreSql, "WITH RECURSIVE r AS (SELECT 1 AS n UNION ALL SELECT n + 1 FROM r WHERE n < 5) SELECT n FROM r", "WITH RECURSIVE r AS (SELECT 1 AS n UNION ALL SELECT n + 1 FROM r WHERE n < 5) SELECT n FROM r")]
    [TestCase(SqlDialect.SqlServer, "WITH RECURSIVE r AS (SELECT 1 AS n UNION ALL SELECT n + 1 FROM r WHERE n < 5) SELECT n FROM r", "WITH r AS (SELECT 1 AS n UNION ALL SELECT n + 1 FROM r WHERE n < 5) SELECT n FROM r")]
    public void Converts_from_SQL_Anywhere(SqlDialect to, string sql, string expected)
    {
        var result = FromSqlAnywhere(sql, to);

        Assert.That(result.Sql, Is.EqualTo(expected), string.Join(" | ", result.KeptAsWritten));
    }

    [Test]
    public void From_SQL_Anywhere_names_TOP_START_AT_in_the_notes()
    {
        var mySql = FromSqlAnywhere("SELECT TOP 10 START AT 21 a FROM t ORDER BY a", SqlDialect.MySql);
        var first = FromSqlAnywhere("SELECT FIRST a FROM t", SqlDialect.SqlServer);

        Assert.Multiple(() =>
        {
            Assert.That(mySql.Converted, Is.EqualTo(new[] { "TOP 10 START AT 21 → LIMIT 10 OFFSET 20" }));
            Assert.That(first.Converted, Is.EqualTo(new[] { "FIRST → TOP 1" }));
        });
    }

    // What the others have no form for is kept as written, with why, naming the target.
    [TestCase(SqlDialect.SqlServer, "SELECT c.name, o.total FROM customers c KEY JOIN orders o", "KEY JOIN joins on the foreign key between the tables, which SQL Server has no form for")]
    [TestCase(SqlDialect.PostgreSql, "SELECT c.name, o.total FROM customers c KEY JOIN orders o", "which PostgreSQL has no form for")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t NATURAL JOIN u", "NATURAL JOIN has no SQL Server form")]
    [TestCase(SqlDialect.BigQuery, "SELECT a FROM t NATURAL JOIN u", "NATURAL JOIN has no BigQuery form")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t ORDER BY a FOR READ ONLY", "FOR READ ONLY has no SQL Server form in a query")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t FOR UPDATE", "FOR UPDATE has no SQL Server form in a query")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t FOR XML AUTO", "FOR XML has no PostgreSQL form")]
    [TestCase(SqlDialect.MySql, "SELECT a FROM t FOR JSON AUTO", "FOR JSON has no MySQL form")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t OPTION (FORCE ORDER)", "OPTION (…) sets SQL Anywhere's options for the query, which SQL Server has no form for")]
    [TestCase(SqlDialect.PostgreSql, "SELECT LIST(DISTINCT name) FROM t", "is SQL Anywhere's LIST")]
    [TestCase(SqlDialect.SapAse, "SELECT LIST(name) FROM t", "SAP ASE has no form for it as written")]
    [TestCase(SqlDialect.SqlServer, "SELECT IFNULL(a, 'null', 'set') FROM t", "SQL Anywhere's IFNULL(a, b, c)")]
    [TestCase(SqlDialect.PostgreSql, "SELECT DATEFORMAT(d, 'yyyy-mm-dd'), TODAY() FROM t", "DATEFORMAT(d, 'yyyy-mm-dd') has no direct PostgreSQL form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT CURRENT UTC TIMESTAMP FROM t", "CURRENT UTC TIMESTAMP is SQL Anywhere's time in UTC")]
    [TestCase(SqlDialect.PostgreSql, "SELECT TOP 10 START AT :s a FROM t", "TOP 10 START AT :s is kept as written")]
    [TestCase(SqlDialect.PostgreSql, "SELECT TOP 5 START AT 2 a FROM t UNION SELECT b FROM u", "its SELECT is one of a UNION")]
    public void From_SQL_Anywhere_keeps_what_the_others_have_no_form_for(SqlDialect to, string sql, string note)
    {
        var result = FromSqlAnywhere(sql, to);

        Assert.That(result.KeptAsWritten, Has.Some.Contains(note));
    }

    [Test]
    public void From_SQL_Anywhere_FOR_UPDATE_stays_where_the_target_has_it()
    {
        Assert.Multiple(() =>
        {
            Assert.That(FromSqlAnywhere("SELECT a FROM t FOR UPDATE", SqlDialect.PostgreSql).KeptAsWritten, Is.Empty);
            Assert.That(FromSqlAnywhere("SELECT a FROM t FOR XML AUTO", SqlDialect.SqlServer).KeptAsWritten, Is.Empty);
            Assert.That(FromSqlAnywhere("SELECT a FROM t NATURAL JOIN u", SqlDialect.PostgreSql).KeptAsWritten, Is.Empty);
        });
    }

    [Test]
    public void Statement_IF_is_left_as_it_is()
    {
        const string Sql = "IF a > 1 THEN SELECT 1; END IF";

        Assert.That(FromSqlAnywhere(Sql, SqlDialect.PostgreSql).Sql, Is.EqualTo(Sql));
    }

    [Test]
    public void A_syntax_that_isnt_one_is_refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SqlDialectConverter.Convert("SELECT 1", SqlDialect.SqlServer, SqlDialect.SqlAnywhere, (SqlAnywhereSyntax)7));
    }

    // Every dialect converts to and from SQL Anywhere, and back.
    [Test]
    public void Converts_with_every_dialect([Values] SqlDialect other)
    {
        const string Sql = "SELECT a, b FROM t WHERE c = 1 ORDER BY a";

        Assert.Multiple(() =>
        {
            Assert.That(ToSqlAnywhere(Sql, other).Sql, Does.StartWith("SELECT a, b FROM t WHERE c = 1"));
            Assert.That(FromSqlAnywhere(Sql, other).Sql, Does.StartWith("SELECT a, b FROM t WHERE c = 1"));
        });
    }
}
