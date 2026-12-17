using SqlTools.Breakdowns.LinqToSql;

namespace SqlTools.LinqToSql.Tests;

/// <summary>#179: a query converted to and from MariaDB. What it shares with MySQL is tested in <see cref="MySqlDialectConverterTests"/>.</summary>
[TestFixture]
public class MariaDbDialectConverterTests
{
    // Converts, and checks that everything had a form in the target.
    private static void Converts(SqlDialect from, SqlDialect to, string sql, string expected)
    {
        var result = SqlDialectConverter.Convert(sql, from, to);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(expected));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    // Converts SQL that stays as it was, and checks the one reason given.
    private static void Keeps(SqlDialect from, SqlDialect to, string sql, string why)
    {
        var result = SqlDialectConverter.Convert(sql, from, to);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(sql));
            Assert.That(result.KeptAsWritten, Has.Count.EqualTo(1));
            Assert.That(result.KeptAsWritten[0], Does.Contain(why));
        });
    }

    // ---- To MariaDB ----

    [TestCase(SqlDialect.SqlServer, "SELECT TOP (10) c.[Name], ISNULL(c.Nick, 'x') + ' y' FROM dbo.Customers c WHERE c.Id = @id", "SELECT c.`Name`, CONCAT(IFNULL(c.Nick, 'x'), ' y') FROM Customers c WHERE c.Id = @id LIMIT 10")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t WHERE a = $1 OFFSET 20 LIMIT 10", "SELECT a FROM t WHERE a = ? LIMIT 10 OFFSET 20")]
    [TestCase(SqlDialect.Sqlite, "SELECT CAST(a AS TEXT), datetime('now'), iif(a IS b, 1, 2) FROM t LIMIT ?, ?", "SELECT CAST(a AS CHAR), UTC_TIMESTAMP(), IF(a <=> b, 1, 2) FROM t LIMIT ?, ?")]
    [TestCase(SqlDialect.Oracle, "SELECT SYSDATE, NVL(a, 0), NVL2(a, 1, 2) FROM DUAL", "SELECT NOW(), NVL(a, 0), NVL2(a, 1, 2) FROM DUAL")]
    // OFFSET … FETCH is MariaDB's too.
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t ORDER BY a OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY", "SELECT a FROM t ORDER BY a OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t ORDER BY a OFFSET 20 ROWS", "SELECT a FROM t ORDER BY a OFFSET 20 ROWS")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t OFFSET :1 ROWS FETCH NEXT :2 ROWS ONLY", "SELECT a FROM t OFFSET ? ROWS FETCH NEXT ? ROWS ONLY")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t ORDER BY a FETCH FIRST 5 ROWS WITH TIES", "SELECT a FROM t ORDER BY a FETCH FIRST 5 ROWS WITH TIES")]
    [TestCase(SqlDialect.SqlServer, "SELECT TOP 5 WITH TIES a FROM t ORDER BY a", "SELECT a FROM t ORDER BY a FETCH FIRST 5 ROWS WITH TIES")]
    // PostgreSQL takes the two in either order, and LIMIT after OFFSET … ROWS.
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t FETCH FIRST 5 ROWS ONLY OFFSET 10", "SELECT a FROM t LIMIT 5 OFFSET 10")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t OFFSET 10 ROWS LIMIT 5", "SELECT a FROM t LIMIT 5 OFFSET 10")]
    // Sequences.
    [TestCase(SqlDialect.SqlServer, "SELECT NEXT VALUE FOR dbo.s", "SELECT NEXT VALUE FOR s")]
    [TestCase(SqlDialect.PostgreSql, "SELECT nextval('public.s'), currval('a.s')", "SELECT NEXTVAL(s), LASTVAL(a.s)")]
    [TestCase(SqlDialect.Oracle, "SELECT app.s.NEXTVAL, \"My s\".CURRVAL FROM DUAL", "SELECT NEXTVAL(app.s), LASTVAL(`My s`) FROM DUAL")]
    [TestCase(SqlDialect.Snowflake, "SELECT s.NEXTVAL", "SELECT NEXTVAL(s)")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t MINUS SELECT a FROM u", "SELECT a FROM t EXCEPT SELECT a FROM u")]
    public void Converts_to_MariaDB(SqlDialect from, string sql, string expected) => Converts(from, SqlDialect.MariaDb, sql, expected);

    [TestCase(SqlDialect.PostgreSql, "SELECT a * 2 || 'x' FROM t", "|| means OR in MariaDB by default")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM #t", "# starts a comment in MariaDB")]
    [TestCase(SqlDialect.Oracle, "SELECT TO_CHAR(a, '999') FROM t", "MariaDB's TO_CHAR takes only dates and times")]
    [TestCase(SqlDialect.PostgreSql, "SELECT nextval('\"My s\"')", "nextval('\"My s\"') has no direct MariaDB form")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t ORDER BY a OFFSET (@p - 1) * 5 ROWS", "MariaDB's LIMIT takes a number or a ?, not an expression.")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t ORDER BY a OFFSET @n ROWS", "OFFSET is given @n, but MariaDB's takes only a number or a ?")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t FETCH FIRST 5 PERCENT ROWS ONLY", "MariaDB has no PERCENT in its paging.")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t FOR SYSTEM_TIME AS OF '2024-01-01'", "SQL Server reads its time as UTC")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t FOR SYSTEM_TIME CONTAINED IN ('2024-01-01', '2025-01-01')", "FOR SYSTEM_TIME CONTAINED IN has no direct MariaDB form")]
    public void Keeps_what_has_no_MariaDB_form_and_says_why(SqlDialect from, string sql, string why) => Keeps(from, SqlDialect.MariaDb, sql, why);

    // ---- From MariaDB ----

    [TestCase(SqlDialect.SqlServer, "SELECT e.`id`, NVL(e.nick, \"none\"), LENGTHB(a), CHR(65) FROM e WHERE a = ? || b = 1 LIMIT 10, 5", "SELECT e.[id], ISNULL(e.nick, 'none'), DATALENGTH(a), CHAR(65) FROM e WHERE a = @p1 OR b = 1 ORDER BY (SELECT NULL) OFFSET 10 ROWS FETCH NEXT 5 ROWS ONLY")]
    [TestCase(SqlDialect.PostgreSql, "SELECT NVL(a, 0) FROM t OFFSET ? ROWS FETCH NEXT ? ROWS ONLY", "SELECT COALESCE(a, 0) FROM t LIMIT $2 OFFSET $1")]
    [TestCase(SqlDialect.Sqlite, "SELECT CONCAT(a, b), GREATEST(a, 1) FROM t WHERE a <=> ? FETCH FIRST ROW ONLY", "SELECT (a || b), MAX(a, 1) FROM t WHERE a IS ? LIMIT 1")]
    [TestCase(SqlDialect.Oracle, "SELECT ROWNUM(), NVL2(a, 1, 2) FROM t LIMIT 5", "SELECT ROWNUM, NVL2(a, 1, 2) FROM t FETCH FIRST 5 ROWS ONLY")]
    // WITH TIES.
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t ORDER BY a FETCH FIRST 5 ROWS WITH TIES", "SELECT TOP (5) WITH TIES a FROM t ORDER BY a")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t ORDER BY a OFFSET ? ROWS FETCH FIRST 5 ROWS WITH TIES", "SELECT a FROM t ORDER BY a OFFSET $1 ROWS FETCH FIRST 5 ROWS WITH TIES")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t ORDER BY a FETCH FIRST 5 ROWS WITH TIES", "SELECT a FROM t ORDER BY a FETCH FIRST 5 ROWS WITH TIES")]
    // Sequences.
    [TestCase(SqlDialect.SqlServer, "SELECT NEXTVAL(`s`), NEXT VALUE FOR a.s", "SELECT NEXT VALUE FOR [s], NEXT VALUE FOR a.s")]
    [TestCase(SqlDialect.PostgreSql, "SELECT NEXTVAL(s), NEXT VALUE FOR a.`My s`, PREVIOUS VALUE FOR s", "SELECT NEXTVAL('s'), NEXTVAL('a.\"My s\"'), CURRVAL('s')")]
    [TestCase(SqlDialect.Oracle, "SELECT NEXTVAL(a.s), LASTVAL(s), NEXT VALUE FOR s", "SELECT a.s.NEXTVAL, s.CURRVAL, s.NEXTVAL FROM DUAL")]
    [TestCase(SqlDialect.Snowflake, "SELECT NEXT VALUE FOR s", "SELECT s.NEXTVAL")]
    public void Converts_from_MariaDB(SqlDialect to, string sql, string expected) => Converts(SqlDialect.MariaDb, to, sql, expected);

    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t LIMIT 5 ROWS EXAMINED 100", "only MariaDB's LIMIT has ROWS EXAMINED")]
    [TestCase(SqlDialect.Snowflake, "SELECT a FROM t LIMIT ROWS EXAMINED 100", "only MariaDB's LIMIT has ROWS EXAMINED")]
    [TestCase(SqlDialect.Snowflake, "SELECT a FROM t ORDER BY a FETCH FIRST 5 ROWS WITH TIES", "Snowflake has no WITH TIES in its paging.")]
    [TestCase(SqlDialect.Sqlite, "SELECT a FROM t ORDER BY a FETCH FIRST 5 ROWS WITH TIES", "without WITH TIES or PERCENT")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t ORDER BY a OFFSET 2 ROWS FETCH FIRST 5 ROWS WITH TIES", "only in TOP, which has no offset")]
    [TestCase(SqlDialect.Snowflake, "SELECT LASTVAL(s)", "LASTVAL(s) has no direct Snowflake form")]
    [TestCase(SqlDialect.Sqlite, "SELECT NEXT VALUE FOR s", "NEXT VALUE FOR has no direct SQLite form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT NVL2(a, 1, 2) FROM t", "NVL2(a, 1, 2) has no direct PostgreSQL form")]
    [TestCase(SqlDialect.Oracle, "SELECT JSON_DETAILED(a) FROM t", "JSON_DETAILED(a) has no direct Oracle form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t FOR SYSTEM_TIME ALL", "FOR SYSTEM_TIME has no direct PostgreSQL form")]
    [TestCase(SqlDialect.SqlServer, "DELETE FROM t WHERE a = 1 RETURNING a", "RETURNING has no direct SQL Server form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT /*M! STRAIGHT_JOIN */ a FROM t", "MariaDB runs what is in /*! … */ and /*M! … */, but it is only a comment in PostgreSQL.")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t WHERE ISNULL(a)", "asks whether it IS NULL in MariaDB")]
    public void Keeps_what_only_MariaDB_has_and_says_why(SqlDialect to, string sql, string why) => Keeps(SqlDialect.MariaDb, to, sql, why);

    [Test]
    public void Writes_the_time_of_a_temporal_table_as_SQL_Server_takes_it()
    {
        var result = SqlDialectConverter.Convert(
            "SELECT a FROM t FOR SYSTEM_TIME AS OF TIMESTAMP '2024-01-01 00:00:00'", SqlDialect.MariaDb, SqlDialect.SqlServer);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo("SELECT a FROM t FOR SYSTEM_TIME AS OF '2024-01-01 00:00:00'"));
            Assert.That(result.KeptAsWritten.Single(), Does.Contain("MariaDB as the session's time zone"));
        });
    }

    // ---- Between MySQL and MariaDB ----

    // What both read stays as it is, whatever the other dialects would make of it.
    [TestCase("SELECT \"it's\", 'a\\'b', a || b, `x``y` # note\nFROM t -- LIMIT\nWHERE a = ? && b <=> 5--1 LIMIT ?, ?")]
    [TestCase("SELECT IF(a, 1, 2), DATE_FORMAT(d, '%Y'), NOW(3) FROM t WHERE a REGEXP 'FETCH' LIMIT 5 OFFSET 2")]
    [TestCase("SELECT /*! STRAIGHT_JOIN */ a FROM t LOCK IN SHARE MODE")]
    public void Leaves_what_MySQL_and_MariaDB_share(string sql)
    {
        var toMariaDb = SqlDialectConverter.Convert(sql, SqlDialect.MySql, SqlDialect.MariaDb);
        var toMySql = SqlDialectConverter.Convert(sql, SqlDialect.MariaDb, SqlDialect.MySql);

        Assert.Multiple(() =>
        {
            foreach (var result in new[] { toMariaDb, toMySql })
            {
                Assert.That(result.Sql, Is.EqualTo(sql));
                Assert.That(result.Converted, Is.Empty);
                Assert.That(result.KeptAsWritten, Is.Empty);
            }
        });
    }

    [TestCase("SELECT t.a->'$.b', a ->> \"$.c\" FROM t", "SELECT JSON_EXTRACT(t.a, '$.b'), JSON_UNQUOTE(JSON_EXTRACT(a, \"$.c\")) FROM t")]
    [TestCase("SELECT a FROM t FOR SHARE SKIP LOCKED", "SELECT a FROM t LOCK IN SHARE MODE SKIP LOCKED")]
    [TestCase("SELECT a FROM t FOR UPDATE NOWAIT", "SELECT a FROM t FOR UPDATE NOWAIT")]
    public void Converts_MySQL_to_MariaDB(string sql, string expected) => Converts(SqlDialect.MySql, SqlDialect.MariaDb, sql, expected);

    [TestCase("SELECT ANY_VALUE(a) FROM t", "ANY_VALUE(a) has no direct MariaDB form")]
    [TestCase("SELECT a FROM t, LATERAL (SELECT 1) x", "LATERAL (SELECT 1) has no direct MariaDB form")]
    [TestCase("SELECT a FROM t FOR UPDATE OF t", "FOR UPDATE OF has no direct MariaDB form")]
    [TestCase("SELECT a FROM t FOR SHARE OF t", "FOR SHARE OF has no direct MariaDB form")]
    [TestCase("SELECT CAST(a AS JSON) FROM t", "CAST(x AS JSON) has no direct MariaDB form")]
    [TestCase("SELECT 1 MEMBER OF(a) FROM t", "MEMBER OF has no direct MariaDB form")]
    [TestCase("SELECT a COLLATE utf8mb4_0900_ai_ci FROM t", "utf8mb4_0900_ai_ci is MySQL's collation")]
    [TestCase("SELECT f(a)[0]->b FROM t", "-> has no direct MariaDB form here")]
    [TestCase("SELECT /*!80000 SQL_NO_CACHE */ a FROM t", "MySQL runs what is in /*!80000 … */")]
    public void Keeps_what_MySQL_has_and_MariaDB_does_not(string sql, string why) => Keeps(SqlDialect.MySql, SqlDialect.MariaDb, sql, why);

    [TestCase("SELECT NVL(a, 0), LENGTHB(a) FROM t", "SELECT IFNULL(a, 0), LENGTH(a) FROM t")]
    [TestCase("INSERT INTO t (a) VALUES (1) ON DUPLICATE KEY UPDATE a = VALUE(a)", "INSERT INTO t (a) VALUES (1) ON DUPLICATE KEY UPDATE a = VALUES(a)")]
    [TestCase("SELECT a FROM t OFFSET 10 ROWS FETCH NEXT 5 ROWS ONLY", "SELECT a FROM t LIMIT 5 OFFSET 10")]
    [TestCase("SELECT a FROM t OFFSET ? ROWS FETCH NEXT ? ROWS ONLY", "SELECT a FROM t LIMIT ?, ?")]
    [TestCase("SELECT a FROM t OFFSET 10 ROWS", "SELECT a FROM t LIMIT 18446744073709551615 OFFSET 10")]
    [TestCase("SELECT a FROM (SELECT a FROM t FETCH FIRST ROW ONLY) x", "SELECT a FROM (SELECT a FROM t LIMIT 1) x")]
    public void Converts_MariaDB_to_MySQL(string sql, string expected) => Converts(SqlDialect.MariaDb, SqlDialect.MySql, sql, expected);

    [TestCase("SELECT a FROM t LIMIT 5 ROWS EXAMINED 100", "MySQL's LIMIT has no ROWS EXAMINED.")]
    [TestCase("SELECT a FROM t ORDER BY a FETCH FIRST 5 ROWS WITH TIES", "MySQL has no WITH TIES in its paging.")]
    [TestCase("SELECT NEXTVAL(s)", "NEXTVAL(s) has no direct MySQL form")]
    [TestCase("SELECT NEXT VALUE FOR s", "NEXT VALUE FOR has no direct MySQL form")]
    [TestCase("SELECT a FROM t FOR SYSTEM_TIME ALL", "FOR SYSTEM_TIME has no direct MySQL form")]
    [TestCase("DELETE FROM t FOR PORTION OF p FROM '2024-01-01' TO '2025-01-01'", "FOR PORTION OF has no direct MySQL form")]
    [TestCase("DELETE FROM t WHERE a = 1 RETURNING a", "RETURNING has no direct MySQL form")]
    [TestCase("SELECT a FROM t FOR UPDATE WAIT 5", "WAIT has no direct MySQL form")]
    [TestCase("SELECT a FROM t INTERSECT SELECT a FROM u", "MySQL has it only from 8.0.31")]
    [TestCase("SELECT /*M! STRAIGHT_JOIN */ a FROM t", "MariaDB runs what is in /*M! … */")]
    [TestCase("SELECT /*!100600 STRAIGHT_JOIN */ a FROM t", "MariaDB runs what is in /*!100600 … */")]
    public void Keeps_what_MariaDB_has_and_MySQL_does_not(string sql, string why) => Keeps(SqlDialect.MariaDb, SqlDialect.MySql, sql, why);

    // ---- WITH TIES and FETCH with no count, between the other dialects ----

    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t ORDER BY a FETCH FIRST 5 ROWS WITH TIES", "SELECT TOP (5) WITH TIES a FROM t ORDER BY a")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t ORDER BY a FETCH FIRST :n PERCENT ROWS ONLY", "SELECT TOP (@n) PERCENT a FROM t ORDER BY a")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t FETCH FIRST ROW ONLY", "SELECT a FROM t LIMIT 1")]
    public void Reads_all_of_Oracles_FETCH(SqlDialect to, string sql, string expected) => Converts(SqlDialect.Oracle, to, sql, expected);
}
