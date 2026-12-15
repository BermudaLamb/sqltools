using SqlTools.Breakdowns.LinqToSql;

namespace SqlTools.LinqToSql.Tests;

/// <summary>#180: a query converted to and from SQLite.</summary>
[TestFixture]
public class SqliteDialectConverterTests
{
    private const string Now = "DATETIME('now', 'localtime')";

    private static SqlConversion ToSqlite(string sql, SqlDialect from) => SqlDialectConverter.Convert(sql, from, SqlDialect.Sqlite);

    private static SqlConversion FromSqlite(string sql, SqlDialect to) => SqlDialectConverter.Convert(sql, SqlDialect.Sqlite, to);

    [Test]
    public void Converts_SQL_Server_to_SQLite()
    {
        var result = ToSqlite(
            "SELECT TOP (10) c.[Name], ISNULL(c.Nick, N'x') + ' y' AS Label FROM dbo.Customers c WHERE c.Joined >= @since ORDER BY c.[Name]",
            SqlDialect.SqlServer);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(
                "SELECT c.\"Name\", IFNULL(c.Nick, 'x') || ' y' AS Label FROM Customers c WHERE c.Joined >= @since ORDER BY c.\"Name\" LIMIT 10"));
            Assert.That(result.Converted, Is.EqualTo(new[]
            {
                "+ → || to join text",
                "TOP (10) → LIMIT 10",
                "[names] → \"names\"",
                "ISNULL() → IFNULL()",
                "N'text' → 'text'",
                "dbo. dropped: a SQLite database has no schemas",
            }));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [Test]
    public void Converts_SQLite_to_SQL_Server()
    {
        var result = FromSqlite(
            "SELECT e.`id`, IFNULL(e.nick, 'none') || '!', datetime('now') FROM main.employees e WHERE e.dept_id == ? ORDER BY e.name LIMIT 10, 5",
            SqlDialect.SqlServer);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(
                "SELECT e.[id], ISNULL(e.nick, 'none') + '!', GETUTCDATE() FROM employees e WHERE e.dept_id = @p1 ORDER BY e.name OFFSET 10 ROWS FETCH NEXT 5 ROWS ONLY"));
            Assert.That(result.Converted, Is.EqualTo(new[]
            {
                "== → =",
                "? → @p1",
                "`names` → [names]",
                "IFNULL() → ISNULL()",
                "|| → + to join text",
                "datetime('now') → GETUTCDATE()",
                "main. dropped: it's SQLite's name for the database you're connected to",
                "LIMIT 10, 5 → OFFSET 10 ROWS FETCH NEXT 5 ROWS ONLY",
            }));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    // ---- To SQLite ----

    // Text joined with +, || or CONCAT. || comes before arithmetic in SQLite, so every + of the chain has to change.
    [TestCase(SqlDialect.SqlServer, "SELECT a + b + 'x' FROM t", "SELECT a || b || 'x' FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT a + b, (a + b) * 2 FROM t", "SELECT a + b, (a + b) * 2 FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a || '-' || b FROM t", "SELECT a || '-' || b FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT -a || 'x' FROM t", "SELECT -a || 'x' FROM t")]
    [TestCase(SqlDialect.MySql, "SELECT CONCAT(a, 1 + 2, NOW()) FROM t", "SELECT (a || (1 + 2) || " + Now + ") FROM t")]
    [TestCase(SqlDialect.Snowflake, "SELECT CONCAT(a,b) FROM t", "SELECT (a || b) FROM t")]
    [TestCase(SqlDialect.MySql, "SELECT a FROM t WHERE a = 1 || b = 2", "SELECT a FROM t WHERE a = 1 OR b = 2")]
    // The current time is local there, and UTC in SQLite's CURRENT_TIMESTAMP.
    [TestCase(SqlDialect.SqlServer, "SELECT GETDATE(), SYSDATETIME(), GETUTCDATE()", "SELECT " + Now + ", " + Now + ", CURRENT_TIMESTAMP")]
    [TestCase(SqlDialect.PostgreSql, "SELECT NOW(), CURRENT_TIMESTAMP, CURRENT_DATE, CURRENT_TIME", "SELECT " + Now + ", " + Now + ", DATE('now', 'localtime'), TIME('now', 'localtime')")]
    [TestCase(SqlDialect.MySql, "SELECT NOW(), CURDATE(), CURTIME(), UTC_TIMESTAMP(), UTC_DATE(), UTC_TIME()", "SELECT " + Now + ", DATE('now', 'localtime'), TIME('now', 'localtime'), CURRENT_TIMESTAMP, CURRENT_DATE, CURRENT_TIME")]
    [TestCase(SqlDialect.Oracle, "SELECT SYSDATE, SYSTIMESTAMP, CURRENT_DATE FROM DUAL", "SELECT " + Now + ", " + Now + ", " + Now)]
    [TestCase(SqlDialect.Snowflake, "SELECT SYSDATE(), CURRENT_TIMESTAMP()", "SELECT CURRENT_TIMESTAMP, " + Now)]
    // Functions.
    [TestCase(SqlDialect.SqlServer, "SELECT LEN(a), SUBSTRING(a, 1, 2), CHARINDEX('x', LEN(a)) FROM t", "SELECT LENGTH(a), SUBSTR(a, 1, 2), INSTR(LENGTH(a), 'x') FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT IIF(a = 1,'x', 'y') FROM t", "SELECT CASE WHEN a = 1 THEN 'x' ELSE 'y' END FROM t")]
    [TestCase(SqlDialect.Snowflake, "SELECT IFF(a, NVL(b, 0), c) FROM t", "SELECT CASE WHEN a THEN IFNULL(b, 0) ELSE c END FROM t")]
    [TestCase(SqlDialect.MySql, "SELECT IF(a, b, c), LOCATE('x', a), IFNULL(a, 0) FROM t", "SELECT CASE WHEN a THEN b ELSE c END, INSTR(a, 'x'), IFNULL(a, 0) FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT TOP 5 YEAR(d), MONTH(d), DAY(d) FROM t", "SELECT CAST(STRFTIME('%Y', d) AS INTEGER), CAST(STRFTIME('%m', d) AS INTEGER), CAST(STRFTIME('%d', d) AS INTEGER) FROM t LIMIT 5")]
    [TestCase(SqlDialect.SqlServer, "SELECT TOP 5 YEAR(d)", "SELECT CAST(STRFTIME('%Y', d) AS INTEGER) LIMIT 5")]
    [TestCase(SqlDialect.SqlServer, "SELECT LEFT(a, 3), RIGHT(a, 3) FROM t", "SELECT SUBSTR(a, 1, 3), SUBSTR(a, -3) FROM t")]
    [TestCase(SqlDialect.MySql, "SELECT LENGTH(a), CHAR_LENGTH(a), OCTET_LENGTH(a) FROM t", "SELECT LENGTH(CAST(a AS BLOB)), LENGTH(a), LENGTH(CAST(a AS BLOB)) FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT LENGTH(a), STRPOS(a, 'x') FROM t", "SELECT LENGTH(a), INSTR(a, 'x') FROM t")]
    [TestCase(SqlDialect.Oracle, "SELECT NVL(a, 0), LENGTHB(a), CHR(65), INSTR(a, 'x'), GREATEST(a, b), LEAST(a, b) FROM t", "SELECT IFNULL(a, 0), LENGTH(CAST(a AS BLOB)), CHAR(65), INSTR(a, 'x'), MAX(a, b), MIN(a, b) FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t WHERE d > DATEADD(day, -30, GETDATE())", "SELECT a FROM t WHERE d > DATETIME(" + Now + ", '-30 day')")]
    [TestCase(SqlDialect.Snowflake, "SELECT DATEADD(week, 2, d) FROM t", "SELECT DATETIME(d, '14 day') FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT STRING_AGG(a, ', ') FROM t", "SELECT GROUP_CONCAT(a, ', ') FROM t")]
    [TestCase(SqlDialect.MySql, "SELECT GROUP_CONCAT(a SEPARATOR '; '), GROUP_CONCAT(DISTINCT a) FROM t", "SELECT GROUP_CONCAT(a, '; '), GROUP_CONCAT(DISTINCT a) FROM t")]
    // Types: SQLite's CAST to DATE would give only the year.
    [TestCase(SqlDialect.SqlServer, "SELECT CAST(a AS DATE), CAST(GETDATE() AS DATETIME2(3)), CAST(a AS TIME) FROM t", "SELECT DATE(a), DATETIME(" + Now + "), TIME(a) FROM t")]
    [TestCase(SqlDialect.Oracle, "SELECT CAST(a AS DATE) FROM t", "SELECT DATETIME(a) FROM t")]
    [TestCase(SqlDialect.Snowflake, "SELECT CAST(a AS STRING), CAST(a AS INT), CAST(a AS NUMBER) FROM t", "SELECT CAST(a AS TEXT), CAST(a AS INT), CAST(a AS NUMBER) FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT CAST(a AS VARBINARY(8)), CAST(a AS NVARCHAR(MAX)) FROM t", "SELECT CAST(a AS BLOB), CAST(a AS TEXT) FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT DATE '2024-01-05', date(d) FROM t", "SELECT '2024-01-05', date(d) FROM t")]
    // Words and operators.
    [TestCase(SqlDialect.PostgreSql, "SELECT TRUE, t.true FROM t WHERE a = FALSE AND b IS TRUE AND c IS NOT TRUE", "SELECT 1, t.true FROM t WHERE a = 0 AND b IS TRUE AND c IS NOT TRUE")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t WHERE a ILIKE 'x%' AND b IS NULL AND c IS NOT NULL", "SELECT a FROM t WHERE a LIKE 'x%' AND b IS NULL AND c IS NOT NULL")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t WHERE a IS NOT DISTINCT FROM b AND a IS DISTINCT FROM c", "SELECT a FROM t WHERE a IS b AND a IS NOT c")]
    [TestCase(SqlDialect.MySql, "SELECT a FROM t WHERE a <=> b AND c<=>d AND a <= 1", "SELECT a FROM t WHERE a IS b AND c IS d AND a <= 1")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t MINUS SELECT a FROM u", "SELECT a FROM t EXCEPT SELECT a FROM u")]
    // Paging.
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t ORDER BY a OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY", "SELECT a FROM t ORDER BY a LIMIT 10 OFFSET 20")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t ORDER BY a OFFSET 20 ROWS;", "SELECT a FROM t ORDER BY a LIMIT -1 OFFSET 20;")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM (SELECT b FROM t ORDER BY b OFFSET (@page - 1) * @size ROWS FETCH NEXT @size ROWS ONLY) x", "SELECT a FROM (SELECT b FROM t ORDER BY b LIMIT @size OFFSET (@page - 1) * @size) x")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t OFFSET :skip ROWS FETCH NEXT :2 ROWS ONLY", "SELECT a FROM t LIMIT ?2 OFFSET :skip")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t FETCH FIRST ROW ONLY", "SELECT a FROM t LIMIT 1")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t OFFSET 20 LIMIT 10", "SELECT a FROM t LIMIT 10 OFFSET 20")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t OFFSET 20 LIMIT ALL", "SELECT a FROM t LIMIT -1 OFFSET 20")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t LIMIT ALL", "SELECT a FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t LIMIT ALL OFFSET $1", "SELECT a FROM t LIMIT -1 OFFSET ?1")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t LIMIT $1 OFFSET ($2 - 1) * $1", "SELECT a FROM t LIMIT ?1 OFFSET (?2 - 1) * ?1")]
    [TestCase(SqlDialect.MySql, "SELECT a FROM t WHERE a = ? LIMIT ?, ?", "SELECT a FROM t WHERE a = ? LIMIT ?, ?")]
    [TestCase(SqlDialect.MySql, "SELECT a FROM t LIMIT ?, 18446744073709551615", "SELECT a FROM t LIMIT -1 OFFSET ?")]
    // Names, parameters and text.
    [TestCase(SqlDialect.MySql, "SELECT `a``b`, \"it's\" FROM t WHERE a = @a", "SELECT \"a`b\", 'it''s' FROM t WHERE a = @a")]
    [TestCase(SqlDialect.SqlServer, "SELECT [a\"b] FROM t", "SELECT \"a\"\"b\" FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT \"a\" FROM public.t WHERE a = $1 AND b = :b OR a = $1", "SELECT \"a\" FROM t WHERE a = ?1 AND b = :b OR a = ?1")]
    [TestCase(SqlDialect.PostgreSql, @"SELECT a FROM t WHERE a LIKE '5\%' AND b = 'C:\x'", @"SELECT a FROM t WHERE a LIKE '5\%' ESCAPE '\' AND b = 'C:\x'")]
    [TestCase(SqlDialect.PostgreSql, @"SELECT a FROM t WHERE a LIKE '5\%' ESCAPE '\'", @"SELECT a FROM t WHERE a LIKE '5\%' ESCAPE '\'")]
    public void Converts_to_SQLite(SqlDialect from, string sql, string expected)
    {
        var result = ToSqlite(sql, from);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(expected));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    // Text joined where it isn't clear, or where || comes before the arithmetic.
    [TestCase(SqlDialect.SqlServer, "SELECT a * b + 'x' FROM t", "+ adds numbers in SQLite, and it isn't clear here what it joins")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a + b || 'x' FROM t", "|| comes before + - * and / in SQLite, but not in PostgreSQL")]
    [TestCase(SqlDialect.Oracle, "SELECT 'x' || a * 2 FROM t", "|| comes before + - * and / in SQLite, but not in Oracle")]
    [TestCase(SqlDialect.SqlServer, "SELECT CONCAT(a, b) FROM t", "CONCAT(a, b) is kept as written, but SQLite has CONCAT only from 3.44.")]
    // Functions, with other arguments or that SQLite doesn't have.
    [TestCase(SqlDialect.SqlServer, "SELECT DATEDIFF(day, a, b) FROM t", "DATEDIFF(day, a, b) has no direct SQLite form")]
    [TestCase(SqlDialect.SqlServer, "SELECT DATEADD(day, @n, a) FROM t", "DATEADD(day, @n, a) has no direct SQLite form, so it is kept as written. SQLite would use DATETIME(value, '1 day').")]
    [TestCase(SqlDialect.SqlServer, "SELECT DATEADD(day, 1.5, a) FROM t", "DATEADD(day, 1.5, a) has no direct SQLite form")]
    [TestCase(SqlDialect.SqlServer, "SELECT CHARINDEX('x', a, 2) FROM t", "CHARINDEX('x', a, 2) has no direct SQLite form")]
    [TestCase(SqlDialect.SqlServer, "SELECT RIGHT(a, @n) FROM t", "RIGHT(a, @n) has no direct SQLite form")]
    [TestCase(SqlDialect.SqlServer, "SELECT STRING_AGG(a, ',') WITHIN GROUP (ORDER BY a) FROM t", "STRING_AGG(a, ',') has no direct SQLite form")]
    [TestCase(SqlDialect.Snowflake, "SELECT LISTAGG(a) FROM t", "LISTAGG(a) has no direct SQLite form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT STRING_AGG(DISTINCT a, ',') FROM t", "STRING_AGG(DISTINCT a, ',') has no direct SQLite form")]
    [TestCase(SqlDialect.MySql, "SELECT GROUP_CONCAT(a ORDER BY b) FROM t", "GROUP_CONCAT(a ORDER BY b) has no direct SQLite form")]
    [TestCase(SqlDialect.Oracle, "SELECT INSTR(a, 'x', 2) FROM t", "INSTR(a, 'x', 2) has no direct SQLite form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT RANDOM() FROM t", "RANDOM() has no direct SQLite form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT GREATEST(a, b) FROM t", "GREATEST(a, b) has no direct SQLite form")]
    [TestCase(SqlDialect.MySql, "SELECT NOW(3)", "NOW(3) has no direct SQLite form")]
    [TestCase(SqlDialect.MySql, "SELECT DATE_FORMAT(a, '%Y') FROM t", "DATE_FORMAT(a, '%Y') has no direct SQLite form")]
    [TestCase(SqlDialect.MySql, "SELECT a FROM t WHERE ISNULL(a)", "ISNULL(a) asks whether it IS NULL in MySQL")]
    // Types.
    [TestCase(SqlDialect.SqlServer, "SELECT CAST(a AS BIT) FROM t", "CAST(x AS BIT) is kept as written, but SQLite has no BIT type, so it makes a number.")]
    [TestCase(SqlDialect.SqlServer, "SELECT CAST(a AS VARCHAR(10)) FROM t", "CAST(x AS VARCHAR(10)) is kept as written, but SQLite doesn't cut or round the value to the type's size.")]
    [TestCase(SqlDialect.SqlServer, "SELECT TRY_CAST(a AS INT) FROM t", "TRY_CAST(a AS INT) has no direct SQLite form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a::int FROM t", "A :: cast has no SQLite form")]
    // Words, and text.
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM #Orders", "#Orders is kept as written, but # can't start a name in SQLite.")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t FULL OUTER JOIN u ON t.b = u.b", "FULL JOIN is kept as written, but SQLite has it only from 3.39.")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t RIGHT JOIN u ON t.b = u.b", "RIGHT JOIN is kept as written, but SQLite has it only from 3.39.")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t WHERE d > b - INTERVAL '1 day'", "INTERVAL has no direct SQLite form")]
    [TestCase(SqlDialect.MySql, "SELECT a FROM t WHERE a REGEXP 'x'", "REGEXP has no direct SQLite form")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t WHERE ROWNUM <= 5", "ROWNUM has no SQLite form")]
    [TestCase(SqlDialect.PostgreSql, @"SELECT E'a\nb'", @"E'a\nb' is kept as written, but \ is an escape there in PostgreSQL")]
    [TestCase(SqlDialect.Snowflake, @"SELECT 'a\nb'", @"'a\nb' is kept as written, but \ is an escape there in Snowflake")]
    // Paging.
    [TestCase(SqlDialect.SqlServer, "SELECT TOP 5 WITH TIES a FROM t ORDER BY a", "TOP 5 WITH… has no direct SQLite form")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t FETCH FIRST 5 ROWS WITH TIES", "FETCH FIRST 5 ROWS WITH TIES is kept as written")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t FETCH FIRST 5 PERCENT ROWS ONLY", "FETCH FIRST 5 PERCENT ROWS ONLY is kept as written")]
    public void Keeps_what_has_no_SQLite_form_and_says_why(SqlDialect from, string sql, string why)
    {
        var result = ToSqlite(sql, from);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(sql));
            Assert.That(result.KeptAsWritten.Single(), Does.StartWith(why));
        });
    }

    [TestCase("DATEADD(month, 1, d)", "DATETIME(d, '1 month')")]
    [TestCase("DATEADD(quarter, -1, d)", "DATETIME(d, '-3 month')")]
    [TestCase("DATEADD(year, 1, d)", "DATETIME(d, '1 year')")]
    public void Notes_that_SQLites_months_go_past_their_end(string call, string expected)
    {
        var result = ToSqlite($"SELECT {call} FROM t", SqlDialect.SqlServer);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo($"SELECT {expected} FROM t"));
            Assert.That(result.KeptAsWritten.Single(), Does.Contain("where SQL Server stops at its last one"));
        });
    }

    [Test]
    public void Says_what_it_changed_for_SQLite()
    {
        var mySql = ToSqlite("SELECT GROUP_CONCAT(a SEPARATOR ';'), LENGTH(a) FROM t WHERE a <=> 'x'", SqlDialect.MySql);
        var postgres = ToSqlite("SELECT STRPOS(a, 'b') FROM t WHERE a = $1 AND c IS DISTINCT FROM TRUE", SqlDialect.PostgreSql);

        Assert.Multiple(() =>
        {
            Assert.That(mySql.Converted, Is.EqualTo(new[]
            {
                "GROUP_CONCAT(a SEPARATOR ',') → GROUP_CONCAT(a, ',')",
                "LENGTH(x) → LENGTH(CAST(x AS BLOB)), which counts bytes",
                "<=> → IS",
            }));
            Assert.That(postgres.Sql, Is.EqualTo("SELECT INSTR(a, 'b') FROM t WHERE a = ?1 AND c IS NOT 1"));
            Assert.That(postgres.Converted, Is.EqualTo(new[] { "STRPOS() → INSTR()", "$1 → ?1", "IS DISTINCT FROM → IS NOT", "TRUE → 1" }));
        });
    }

    // ---- From SQLite ----

    // Parameters: SQLite numbers the named ones too, so a ? after :a is the second.
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t WHERE a = ? AND b = @b AND c = $c LIMIT ?, ?", "SELECT a FROM t WHERE a = $1 AND b = :b AND c = :c LIMIT $5 OFFSET $4")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t WHERE a = ?2 AND b = ?1 LIMIT ?", "SELECT a FROM t WHERE a = :2 AND b = :1 FETCH FIRST :3 ROWS ONLY")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t WHERE a = $a AND b = :p2 AND c = ?", "SELECT a FROM t WHERE a = @a AND b = @p2 AND c = @p3")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t WHERE a = ? AND b = :p1", "SELECT a FROM t WHERE a = @pp1 AND b = @p1")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t WHERE b = :b AND c = ?1 LIMIT :n", "SELECT TOP (@n) a FROM t WHERE b = @b AND c = @b")]
    [TestCase(SqlDialect.MySql, "SELECT a FROM t WHERE a = ?1 AND b = :b AND c = ? LIMIT ?, ?", "SELECT a FROM t WHERE a = ? AND b = @b AND c = ? LIMIT ?, ?")]
    [TestCase(SqlDialect.Snowflake, "SELECT a FROM t WHERE a = $a AND b = ? LIMIT ?", "SELECT a FROM t WHERE a = :a AND b = ? LIMIT ?")]
    [TestCase(SqlDialect.Snowflake, "SELECT a FROM t LIMIT ?, ?", "SELECT a FROM t LIMIT :2 OFFSET :1")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a$b, ?99999999999 FROM t", "SELECT a$b, ?99999999999 FROM t")]
    // Names, text and comments.
    [TestCase(SqlDialect.PostgreSql, "SELECT [a b], `c`, \"d\" FROM t", "SELECT \"a b\", \"c\", \"d\" FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT [a b], `c]`, \"d\", `e``f` FROM t", "SELECT [a b], [c]]], [d], [e`f] FROM t")]
    [TestCase(SqlDialect.MySql, "SELECT [a b], `c`, \"d\"\"e\" FROM t", "SELECT `a b`, `c`, `d\"e` FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a AS 'Full name', 'it''s' FROM t", "SELECT a AS \"Full name\", 'it''s' FROM t")]
    [TestCase(SqlDialect.MySql, @"SELECT 'C:\x' --note", @"SELECT 'C:\\x' -- note")]
    [TestCase(SqlDialect.Snowflake, @"SELECT 'C:\x'", @"SELECT 'C:\\x'")]
    // Operators.
    [TestCase(SqlDialect.MySql, "SELECT a || '-' || ? FROM t", "SELECT CONCAT(a, '-', ?) FROM t")]
    [TestCase(SqlDialect.Oracle, "SELECT a || 'x' FROM t", "SELECT a || 'x' FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t WHERE a IS ? AND b IS NOT c AND d IS NULL AND e NOTNULL", "SELECT a FROM t WHERE a IS NOT DISTINCT FROM $1 AND b IS DISTINCT FROM c AND d IS NULL AND e NOTNULL")]
    [TestCase(SqlDialect.Snowflake, "SELECT a FROM t WHERE a IS NOT DISTINCT FROM b AND c ISNULL AND d NOTNULL", "SELECT a FROM t WHERE a IS NOT DISTINCT FROM b AND c IS NULL AND d IS NOT NULL")]
    [TestCase(SqlDialect.MySql, "SELECT a FROM t WHERE a IS b AND t.c IS NOT 2", "SELECT a FROM t WHERE a <=> b AND NOT t.c <=> 2")]
    [TestCase(SqlDialect.Oracle, "SELECT TRUE", "SELECT 1 FROM DUAL")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t WHERE a = FALSE", "SELECT a FROM t WHERE a = 0")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t WHERE a = TRUE", "SELECT a FROM t WHERE a = TRUE")]
    // The current time.
    [TestCase(SqlDialect.SqlServer, "SELECT CURRENT_TIMESTAMP, CURRENT_DATE, datetime('now', 'localtime'), date()", "SELECT GETUTCDATE(), CAST(GETUTCDATE() AS DATE), GETDATE(), CAST(GETUTCDATE() AS DATE)")]
    [TestCase(SqlDialect.PostgreSql, "SELECT CURRENT_TIMESTAMP, date('NOW', 'localtime')", "SELECT (NOW() AT TIME ZONE 'UTC'), CURRENT_DATE")]
    [TestCase(SqlDialect.Snowflake, "SELECT CURRENT_TIMESTAMP, time('now')", "SELECT SYSDATE(), CAST(SYSDATE() AS TIME)")]
    [TestCase(SqlDialect.Oracle, "SELECT CURRENT_TIMESTAMP, datetime('now', 'localtime')", "SELECT SYS_EXTRACT_UTC(SYSTIMESTAMP), SYSTIMESTAMP FROM DUAL")]
    [TestCase(SqlDialect.MySql, "SELECT CURRENT_TIMESTAMP, date('now'), time(d), date(d), datetime('now', 'localtime') FROM t", "SELECT UTC_TIMESTAMP(), UTC_DATE(), time(d), date(d), NOW() FROM t")]
    // Functions.
    [TestCase(SqlDialect.SqlServer, "SELECT LENGTH(a), OCTET_LENGTH(a), SUBSTR(a, 1, 2), INSTR(a, 'x'), iif(a, b, c) FROM t", "SELECT LEN(a), DATALENGTH(a), SUBSTRING(a, 1, 2), CHARINDEX('x', a), iif(a, b, c) FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT SUBSTR(a, 2), INSTR(a, 'x'), IIF(a = 1, b, c), IFNULL(a, 0) FROM t", "SELECT SUBSTR(a, 2), STRPOS(a, 'x'), CASE WHEN a = 1 THEN b ELSE c END, COALESCE(a, 0) FROM t")]
    [TestCase(SqlDialect.Snowflake, "SELECT INSTR(a, 'x'), IIF(a, b, c), MAX(a, b), MAX(a), RANDOM() FROM t", "SELECT CHARINDEX('x', a), IFF(a, b, c), GREATEST(a, b), MAX(a), RANDOM() FROM t")]
    [TestCase(SqlDialect.Oracle, "SELECT SUBSTRING(a, -2), INSTR(a, 'x'), IFNULL(a, 0), MIN(a, b) FROM t", "SELECT SUBSTR(a, -2), INSTR(a, 'x'), NVL(a, 0), LEAST(a, b) FROM t")]
    [TestCase(SqlDialect.MySql, "SELECT IIF(a, b, c), LENGTH(a), IFNULL(a, 0) FROM t", "SELECT IF(a, b, c), CHAR_LENGTH(a), IFNULL(a, 0) FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT GROUP_CONCAT(a), GROUP_CONCAT(a, '; ') FROM t", "SELECT STRING_AGG(a, ','), STRING_AGG(a, '; ') FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT GROUP_CONCAT(DISTINCT a) FROM t", "SELECT STRING_AGG(DISTINCT a, ',') FROM t")]
    [TestCase(SqlDialect.Oracle, "SELECT GROUP_CONCAT(a) FROM t", "SELECT LISTAGG(a, ',') WITHIN GROUP (ORDER BY NULL) FROM t")]
    [TestCase(SqlDialect.MySql, "SELECT GROUP_CONCAT(a), STRING_AGG(a, '; ') FROM t", "SELECT GROUP_CONCAT(a), GROUP_CONCAT(a SEPARATOR '; ') FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT CAST(a AS TEXT), CAST(a AS REAL), CAST(a AS INTEGER), CAST(a AS NUMERIC(9, 2)) FROM t", "SELECT CAST(a AS NVARCHAR(MAX)), CAST(a AS FLOAT), CAST(a AS INTEGER), CAST(a AS NUMERIC(9, 2)) FROM t")]
    [TestCase(SqlDialect.MySql, "SELECT CAST(a AS INTEGER), CAST(a AS text) FROM t", "SELECT CAST(a AS SIGNED), CAST(a AS CHAR) FROM t")]
    // Paging.
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t LIMIT 5", "SELECT TOP (5) a FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t LIMIT -1", "SELECT a FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t limit 5 offset 10", "SELECT a FROM t limit 5 offset 10")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t LIMIT @n", "SELECT a FROM t LIMIT :n")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t LIMIT -1 OFFSET 10", "SELECT a FROM t OFFSET 10")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t LIMIT 10, -1", "SELECT a FROM t OFFSET 10 ROWS")]
    [TestCase(SqlDialect.MySql, "SELECT a FROM t LIMIT 10, 5", "SELECT a FROM t LIMIT 10, 5")]
    [TestCase(SqlDialect.MySql, "SELECT a FROM t LIMIT -1 OFFSET 10", "SELECT a FROM t LIMIT 18446744073709551615 OFFSET 10")]
    public void Converts_from_SQLite(SqlDialect to, string sql, string expected)
    {
        var result = FromSqlite(sql, to);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(expected));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [Test]
    public void Says_what_it_changed_in_SQLites_own_text()
    {
        var snowflake = FromSqlite("SELECT a FROM t WHERE a = ?1 LIMIT ?", SqlDialect.Snowflake);
        var sqlServer = FromSqlite("SELECT a FROM t WHERE a IS b LIMIT $n", SqlDialect.SqlServer);
        var mySql = FromSqlite("SELECT a FROM t WHERE a IS NOT ?1", SqlDialect.MySql);

        Assert.Multiple(() =>
        {
            Assert.That(snowflake.Converted, Is.EqualTo(new[] { "?1 → ?" }));
            Assert.That(sqlServer.Sql, Is.EqualTo("SELECT TOP (@n) a FROM t WHERE a IS NOT DISTINCT FROM b"));
            Assert.That(sqlServer.Converted, Is.EqualTo(new[]
            {
                "IS → IS NOT DISTINCT FROM, which SQL Server has from 2022",
                "$n → @n",
                "LIMIT $n → TOP (@n)",
            }));
            Assert.That(mySql.Converted, Is.EqualTo(new[] { "IS NOT → NOT … <=>", "?1 → ?" }));
        });
    }

    [Test]
    public void Keeps_numbered_parameters_that_MySQLs_placeholder_would_mix_up()
    {
        const string sql = "SELECT a FROM t WHERE a = ?2 AND b = ?1 LIMIT ?";
        var result = FromSqlite(sql, SqlDialect.MySql);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(sql));
            Assert.That(result.KeptAsWritten.Single(), Does.EndWith("so they are kept as written: ?2, ?1, ?."));
        });
    }

    // Operators and words.
    [TestCase(SqlDialect.PostgreSql, "SELECT a + b || 'x' FROM t", "|| comes before + - * and / in SQLite, but not in PostgreSQL")]
    [TestCase(SqlDialect.MySql, "SELECT a * b || 'x' FROM t", "|| means OR in MySQL by default")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t WHERE a IS NOT b", "IS NOT compares two values, NULLs included, and has no direct Oracle form here")]
    [TestCase(SqlDialect.MySql, "SELECT a FROM t WHERE a * 2 IS NOT b", "IS NOT compares two values, NULLs included, and has no direct MySQL form here")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t WHERE a IS TRUE", "TRUE has no direct SQL Server form here")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t WHERE a GLOB 'x*'", "GLOB has no direct PostgreSQL form here")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t WHERE a REGEXP 'x'", "REGEXP has no direct SQL Server form here")]
    [TestCase(SqlDialect.SqlServer, "SELECT rowid FROM t", "ROWID has no direct SQL Server form here")]
    [TestCase(SqlDialect.MySql, "SELECT a FROM t ORDER BY a COLLATE NOCASE", "NOCASE has no direct MySQL form here")]
    // Functions.
    [TestCase(SqlDialect.SqlServer, "SELECT strftime('%Y', d) FROM t", "strftime('%Y', d) has no direct SQL Server form")]
    [TestCase(SqlDialect.MySql, "SELECT date('now', '-30 days') FROM t", "date('now', '-30 days') has no direct MySQL form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT datetime(now) FROM t", "datetime(now) has no direct PostgreSQL form")]
    [TestCase(SqlDialect.SqlServer, "SELECT date(d) FROM t", "date(d) has no direct SQL Server form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT time(d) FROM t", "time(d) has no direct PostgreSQL form")]
    [TestCase(SqlDialect.SqlServer, "SELECT SUBSTR(a, 2) FROM t", "SUBSTR(a, 2) has no direct SQL Server form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT SUBSTR(a, -2) FROM t", "SUBSTR(a, -2) has no direct PostgreSQL form")]
    [TestCase(SqlDialect.SqlServer, "SELECT MAX(a, b) FROM t", "MAX(a, b) has no direct SQL Server form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT RANDOM() FROM t", "RANDOM() has no direct PostgreSQL form")]
    [TestCase(SqlDialect.SqlServer, "SELECT GROUP_CONCAT(DISTINCT a) FROM t", "GROUP_CONCAT(DISTINCT a) has no direct SQL Server form")]
    [TestCase(SqlDialect.Oracle, "SELECT CONCAT(a, b, c) FROM t", "CONCAT(a, b, c) is kept as written, but Oracle's CONCAT takes two arguments.")]
    [TestCase(SqlDialect.MySql, "SELECT CONCAT(a, b) FROM t", "CONCAT(a, b) is kept as written, but it is NULL in MySQL when any value is")]
    [TestCase(SqlDialect.SqlServer, "SELECT CAST(a AS NUMERIC) FROM t", "CAST(x AS NUMERIC) is kept as written, but it has no decimals in SQL Server")]
    // Paging.
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t LIMIT 5 * 2", "LIMIT 5 * 2 is kept as written: a count or offset that's worked out isn't converted.")]
    [TestCase(SqlDialect.MySql, "SELECT a FROM t LIMIT 5 OFFSET -1", "LIMIT 5 OFFSET -1 is kept as written: MySQL's LIMIT takes a number or a ?")]
    public void Keeps_what_only_SQLite_has_and_says_why(SqlDialect to, string sql, string why)
    {
        var result = FromSqlite(sql, to);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(sql));
            Assert.That(result.KeptAsWritten.Single(), Does.StartWith(why));
        });
    }

    // Text that stops short is left for the parser to report.
    [TestCase("SELECT 'a")]
    [TestCase("SELECT f(a")]
    [TestCase("SELECT a FROM t WHERE a IS")]
    [TestCase("SELECT a FROM t OFFSET")]
    public void Leaves_unfinished_SQL_as_it_is(string sql)
    {
        Assert.Multiple(() =>
        {
            Assert.That(ToSqlite(sql, SqlDialect.SqlServer).Sql, Is.EqualTo(sql));
            Assert.That(FromSqlite(sql, SqlDialect.MySql).Sql, Is.EqualTo(sql));
        });
    }
}
