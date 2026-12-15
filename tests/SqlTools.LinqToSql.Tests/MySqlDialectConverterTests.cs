using SqlTools.Breakdowns.LinqToSql;

namespace SqlTools.LinqToSql.Tests;

/// <summary>#178: a query converted to and from MySQL.</summary>
[TestFixture]
public class MySqlDialectConverterTests
{
    private const string AllRows = "18446744073709551615";

    private static SqlConversion ToMySql(string sql, SqlDialect from) => SqlDialectConverter.Convert(sql, from, SqlDialect.MySql);

    private static SqlConversion FromMySql(string sql, SqlDialect to) => SqlDialectConverter.Convert(sql, SqlDialect.MySql, to);

    [Test]
    public void Converts_SQL_Server_to_MySQL()
    {
        var result = ToMySql(
            "SELECT TOP (10) c.[Name], ISNULL(c.Nick, 'x') + ' y' AS Label FROM dbo.Customers c WHERE c.Joined >= @since ORDER BY c.[Name]",
            SqlDialect.SqlServer);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(
                "SELECT c.`Name`, CONCAT(IFNULL(c.Nick, 'x'), ' y') AS Label FROM Customers c WHERE c.Joined >= @since ORDER BY c.`Name` LIMIT 10"));
            Assert.That(result.Converted, Is.EqualTo(new[]
            {
                "+ → CONCAT() to join text",
                "TOP (10) → LIMIT 10",
                "[names] → `names`",
                "ISNULL() → IFNULL()",
                "dbo. dropped: a MySQL table is in the database you're connected to",
            }));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [Test]
    public void Converts_MySQL_to_SQL_Server()
    {
        var result = FromMySql(
            "SELECT e.`id`, IFNULL(e.nick, \"none\"), NOW() FROM employees e WHERE e.dept_id = ? ORDER BY e.name LIMIT 10, 5",
            SqlDialect.SqlServer);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(
                "SELECT e.[id], ISNULL(e.nick, 'none'), GETDATE() FROM employees e WHERE e.dept_id = @p1 ORDER BY e.name OFFSET 10 ROWS FETCH NEXT 5 ROWS ONLY"));
            Assert.That(result.Converted, Is.EqualTo(new[]
            {
                "\"text\" → 'text'",
                "? → @p1",
                "`names` → [names]",
                "IFNULL() → ISNULL()",
                "NOW() → GETDATE()",
                "LIMIT 10, 5 → OFFSET 10 ROWS FETCH NEXT 5 ROWS ONLY",
            }));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    // ---- To MySQL ----

    // Text joined with || or +.
    [TestCase(SqlDialect.PostgreSql, "SELECT a || '-' || b AS x FROM t", "SELECT CONCAT(a, '-', b) AS x FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT 'a'||b FROM t", "SELECT CONCAT('a', b) FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t WHERE a LIKE '%' || :q || '%'", "SELECT a FROM t WHERE a LIKE CONCAT('%', @q, '%')")]
    [TestCase(SqlDialect.Oracle, "SELECT s.f(a) || t.b \"x\" FROM t", "SELECT CONCAT(s.f(a), t.b) `x` FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a /* c */ || f(b) FROM t", "SELECT CONCAT(a /* c */ , f(b)) FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t WHERE (a) || b = c || 'x'", "SELECT a FROM t WHERE CONCAT((a), b) = CONCAT(c, 'x')")]
    [TestCase(SqlDialect.SqlServer, "SELECT TOP (5) ('a' + t.b) + c FROM t", "SELECT CONCAT((CONCAT('a', t.b)), c) FROM t LIMIT 5")]
    [TestCase(SqlDialect.SqlServer, "SELECT TOP 5 a + (b + 'x') FROM t", "SELECT CONCAT(a, (CONCAT(b, 'x'))) FROM t LIMIT 5")]
    [TestCase(SqlDialect.SqlServer, "SELECT a + b, (a + b) * 2, LEN(a) + (b) FROM t", "SELECT a + b, (a + b) * 2, CHAR_LENGTH(a) + (b) FROM t")]
    // Functions.
    [TestCase(SqlDialect.SqlServer, "SELECT LEN(a), IIF(a = 1, 'x', 'y'), CHARINDEX('x', a) FROM t", "SELECT CHAR_LENGTH(a), IF(a = 1, 'x', 'y'), LOCATE('x', a) FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT GETUTCDATE(), SYSDATETIME()", "SELECT UTC_TIMESTAMP(), NOW()")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t WHERE d > DATEADD(day, -30, GETDATE())", "SELECT a FROM t WHERE d > DATE_ADD(NOW(), INTERVAL -30 DAY)")]
    [TestCase(SqlDialect.Snowflake, "SELECT CURRENT_TIMESTAMP(3), IFNULL(a, 0) FROM t", "SELECT NOW(3), IFNULL(a, 0) FROM t")]
    [TestCase(SqlDialect.Oracle, "SELECT SYSDATE, SYSTIMESTAMP, NVL(a, 0) FROM DUAL", "SELECT NOW(), NOW(), IFNULL(a, 0) FROM DUAL")]
    [TestCase(SqlDialect.PostgreSql, "SELECT NOW(), u.id FROM public.users u", "SELECT NOW(), u.id FROM users u")]
    // Paging.
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t ORDER BY a OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY", "SELECT a FROM t ORDER BY a LIMIT 10 OFFSET 20")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t ORDER BY a OFFSET 20 ROWS", "SELECT a FROM t ORDER BY a LIMIT " + AllRows + " OFFSET 20")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t FETCH FIRST 5 ROWS ONLY", "SELECT a FROM t LIMIT 5")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t OFFSET 20 LIMIT 10", "SELECT a FROM t LIMIT 10 OFFSET 20")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t LIMIT ALL", "SELECT a FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t limit 10", "SELECT a FROM t limit 10")]
    // Names, parameters, text and comments.
    [TestCase(SqlDialect.SqlServer, "SELECT [a`b] FROM t", "SELECT `a``b` FROM t")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t WHERE a = :1 AND b = :2", "SELECT a FROM t WHERE a = ? AND b = ?")]
    [TestCase(SqlDialect.SqlServer, @"SELECT a FROM t WHERE a = 'C:\temp'", @"SELECT a FROM t WHERE a = 'C:\\temp'")]
    [TestCase(SqlDialect.Snowflake, @"SELECT a FROM t WHERE a = 'C:\\temp'", @"SELECT a FROM t WHERE a = 'C:\\temp'")]
    [TestCase(SqlDialect.PostgreSql, @"SELECT E'a\nb'", @"SELECT E'a\nb'")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a --note\nFROM t -- one\n--\n", "SELECT a -- note\nFROM t -- one\n--\n")]
    public void Converts_to_MySQL(SqlDialect from, string sql, string expected)
    {
        var result = ToMySql(sql, from);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(expected));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [Test]
    public void Converts_parameters_in_order_to_MySQLs_placeholders()
    {
        var result = ToMySql("SELECT a FROM t WHERE a = $1 AND b = :name LIMIT $2 OFFSET $3", SqlDialect.PostgreSql);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo("SELECT a FROM t WHERE a = ? AND b = @name LIMIT ? OFFSET ?"));
            Assert.That(result.Converted, Is.EqualTo(new[] { ":name → @name", "$1 → ?", "$2 → ?", "$3 → ?" }));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [TestCase("SELECT a FROM t WHERE a = $1 OR b = $1", "SELECT a FROM t WHERE a = $1 OR b = $1", "$1")]
    [TestCase("SELECT a FROM t OFFSET $1 LIMIT $2", "SELECT a FROM t LIMIT $2 OFFSET $1", "$2, $1")]
    public void Keeps_numbered_parameters_that_a_placeholder_would_mix_up(string sql, string expected, string names)
    {
        var result = ToMySql(sql, SqlDialect.PostgreSql);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(expected));
            Assert.That(result.KeptAsWritten, Is.EqualTo(new[]
            {
                $"MySQL's ? takes its values in order, once each, and these aren't, so they are kept as written: {names}.",
            }));
        });
    }

    // Joined text whose ends aren't clear.
    [TestCase(SqlDialect.PostgreSql, "SELECT a * 2 || 'x' FROM t", "|| means OR in MySQL by default")]
    [TestCase(SqlDialect.PostgreSql, "SELECT 'x' || a * 2 FROM t", "|| means OR in MySQL by default")]
    [TestCase(SqlDialect.PostgreSql, "SELECT CASE WHEN a = 1 THEN b END || 'x' FROM t", "|| means OR in MySQL by default")]
    [TestCase(SqlDialect.PostgreSql, "SELECT 'x' || CASE WHEN a = 1 THEN b END FROM t", "|| means OR in MySQL by default")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a || b COLLATE c FROM t", "|| means OR in MySQL by default")]
    [TestCase(SqlDialect.SqlServer, "SELECT -a + 'x' FROM t", "+ adds numbers in MySQL")]
    // Functions and words.
    [TestCase(SqlDialect.PostgreSql, "SELECT a::int FROM t", "A :: cast has no MySQL form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t WHERE a ILIKE 'x%'", "ILIKE has no direct MySQL form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t WHERE d > b - INTERVAL '1 day'", "INTERVAL has no direct MySQL form")]
    [TestCase(SqlDialect.SqlServer, "SELECT TRY_CONVERT(int, a) FROM t", "TRY_CONVERT(int, a) has no direct MySQL form")]
    [TestCase(SqlDialect.SqlServer, "SELECT DATEDIFF(day, a, b) FROM t", "DATEDIFF(day, a, b) has no direct MySQL form")]
    [TestCase(SqlDialect.SqlServer, "SELECT DATEADD(day, @n, a) FROM t", "DATEADD(day, @n, a) has no direct MySQL form, so it is kept as written. MySQL would add an INTERVAL.")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM #Orders", "#Orders is kept as written, but # starts a comment in MySQL.")]
    // Paging by more than a number.
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t ORDER BY a OFFSET (@page - 1) * 10 ROWS FETCH NEXT 10 ROWS ONLY", "OFFSET (@page - 1) * 10 ROWS FETCH NEXT 10 ROWS ONLY is kept as written")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM (SELECT b FROM t ORDER BY b OFFSET @n * 2 ROWS) x", "OFFSET @n * 2 ROWS is kept as written")]
    public void Keeps_what_has_no_MySQL_form_and_says_why(SqlDialect from, string sql, string why)
    {
        var result = ToMySql(sql, from);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(sql));
            Assert.That(result.KeptAsWritten.Single(), Does.StartWith(why));
        });
    }

    [TestCase(SqlDialect.SqlServer, "SELECT TOP (@n) a FROM t", "SELECT a FROM t LIMIT @n", "@n")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t OFFSET :skip ROWS FETCH NEXT 5 ROWS ONLY", "SELECT a FROM t LIMIT 5 OFFSET @skip", "@skip")]
    public void Notes_a_user_variable_in_LIMIT(SqlDialect from, string sql, string expected, string variable)
    {
        var result = ToMySql(sql, from);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(expected));
            Assert.That(result.KeptAsWritten, Is.EqualTo(new[]
            {
                $"LIMIT is given {variable}, but MySQL's takes only a number or a ?, so write the number in or bind it.",
            }));
        });
    }

    // ---- From MySQL ----

    // Parameters.
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t WHERE a = ? AND b = @b LIMIT ?, ?", "SELECT a FROM t WHERE a = $1 AND b = :b LIMIT $3 OFFSET $2")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t WHERE a = ? LIMIT ?", "SELECT a FROM t WHERE a = :1 FETCH FIRST :2 ROWS ONLY")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t WHERE a = @p1 AND b = ?", "SELECT a FROM t WHERE a = @p1 AND b = @p2")]
    [TestCase(SqlDialect.Snowflake, "SELECT a FROM t WHERE a = ? LIMIT ?", "SELECT a FROM t WHERE a = ? LIMIT ?")]
    [TestCase(SqlDialect.Snowflake, "SELECT a FROM t LIMIT ?, ?", "SELECT a FROM t LIMIT :2 OFFSET :1")]
    // Text, names and comments.
    [TestCase(SqlDialect.PostgreSql, @"SELECT a FROM t WHERE a = 'it\'s' OR a = 'x\\y' OR a LIKE '5\%'", @"SELECT a FROM t WHERE a = 'it''s' OR a = 'x\y' OR a LIKE '5\%'")]
    [TestCase(SqlDialect.Snowflake, @"SELECT a FROM t WHERE a = 'it\'s' OR a = 'x\\y'", @"SELECT a FROM t WHERE a = 'it''s' OR a = 'x\\y'")]
    [TestCase(SqlDialect.PostgreSql, "SELECT \"say \"\"hi\"\"\", 'a\\tb\\nc\\rd'", "SELECT 'say \"hi\"', 'a\tb\nc\rd'")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a AS 'Full name', b AS \"B\" FROM t", "SELECT a AS \"Full name\", b AS \"B\" FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT a AS 'say \"hi\"', b as \"B\" FROM t", "SELECT a AS [say \"hi\"], b as [B] FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT `a b` FROM t", "SELECT \"a b\" FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT `a``b` FROM t", "SELECT [a`b] FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a # note\nFROM t -- x\nWHERE a = 5--3", "SELECT a -- note\nFROM t -- x\nWHERE a = 5- -3")]
    // || and && are OR and AND.
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t WHERE a = 1||b = 2 && c = 3", "SELECT a FROM t WHERE a = 1 OR b = 2 AND c = 3")]
    // Functions.
    [TestCase(SqlDialect.SqlServer, "SELECT CHAR_LENGTH(a), LENGTH(a), IF(a = 1, 'x', 'y'), SYSDATE() FROM t", "SELECT LEN(a), DATALENGTH(a), IIF(a = 1, 'x', 'y'), GETDATE() FROM t")]
    [TestCase(SqlDialect.Snowflake, "SELECT CHAR_LENGTH(a), LENGTH(a), IF(a = 1, 'x', 'y'), NOW(), IFNULL(a, 0) FROM t", "SELECT LENGTH(a), OCTET_LENGTH(a), IFF(a = 1, 'x', 'y'), CURRENT_TIMESTAMP(), IFNULL(a, 0) FROM t")]
    [TestCase(SqlDialect.Oracle, "SELECT CHAR_LENGTH(a), LENGTH(a), CONCAT(a, b), IFNULL(a, 0), NOW(), NOW(3) FROM t", "SELECT LENGTH(a), LENGTHB(a), CONCAT(a, b), NVL(a, 0), SYSTIMESTAMP, CURRENT_TIMESTAMP(3) FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT CHAR_LENGTH(a), LENGTH(a), IFNULL(a, 0), CURRENT_TIMESTAMP(), NOW(3), CURDATE() FROM t", "SELECT CHAR_LENGTH(a), OCTET_LENGTH(a), COALESCE(a, 0), NOW(), CURRENT_TIMESTAMP(3), CURRENT_DATE FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT CONCAT(a, b, c) FROM t", "SELECT CONCAT(a, b, c) FROM t")]
    // DUAL.
    [TestCase(SqlDialect.SqlServer, "SELECT NOW() FROM DUAL", "SELECT GETDATE()")]
    [TestCase(SqlDialect.Oracle, "SELECT 1", "SELECT 1 FROM DUAL")]
    // Paging.
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t LIMIT 5", "SELECT TOP (5) a FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t LIMIT 5 OFFSET 10", "SELECT a FROM t LIMIT 5 OFFSET 10")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t LIMIT " + AllRows + " OFFSET 10", "SELECT a FROM t OFFSET 10")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t LIMIT 10, " + AllRows, "SELECT a FROM t OFFSET 10 ROWS")]
    public void Converts_from_MySQL(SqlDialect to, string sql, string expected)
    {
        var result = FromMySql(sql, to);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(expected));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [Test]
    public void Reads_MySQLs_escapes_for_control_characters()
    {
        Assert.That(FromMySql("SELECT '\\0\\b\\Z'", SqlDialect.PostgreSql).Sql, Is.EqualTo("SELECT '\0\b\u001A'"));
    }

    [Test]
    public void Says_what_it_changed_in_MySQLs_own_text()
    {
        var text = FromMySql("SELECT a AS 'n' # note\nFROM t WHERE a = 'it\\'s' || b = 1", SqlDialect.PostgreSql);
        var numbered = FromMySql("SELECT a FROM t LIMIT ?, ?", SqlDialect.Snowflake);
        var same = FromMySql("SELECT a FROM t WHERE a = ?", SqlDialect.Snowflake);

        Assert.Multiple(() =>
        {
            Assert.That(text.Converted, Is.EqualTo(new[]
            {
                "AS 'name' → AS \"name\"",
                "# comments → -- comments",
                "\\ escapes in text → the characters they stand for",
                "|| → OR, as MySQL reads it by default",
            }));
            Assert.That(numbered.Converted, Is.EqualTo(new[] { "LIMIT $1, $2 → LIMIT $2 OFFSET $1", "? → :2", "? → :1" }));
            Assert.That(same.Converted, Is.Empty);
        });
    }

    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t WHERE ISNULL(a)", "ISNULL(a) asks whether it IS NULL in MySQL")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t WHERE ISNULL(a)", "ISNULL(a) asks whether it IS NULL in MySQL")]
    [TestCase(SqlDialect.Oracle, "SELECT CONCAT(a, b, c) FROM t", "CONCAT(a, b, c) is kept as written, but Oracle's CONCAT takes two arguments.")]
    [TestCase(SqlDialect.PostgreSql, "SELECT IF(a = 1, 2, 3) FROM t", "IF(a = 1, 2, 3) has no direct PostgreSQL form")]
    [TestCase(SqlDialect.SqlServer, "SELECT DATE_FORMAT(a, '%Y') FROM t", "DATE_FORMAT(a, '%Y') has no direct SQL Server form")]
    [TestCase(SqlDialect.SqlServer, "SELECT NOW(3)", "NOW(3) has no direct SQL Server form")]
    [TestCase(SqlDialect.SqlServer, "SELECT CURDATE()", "CURDATE() has no direct SQL Server form")]
    [TestCase(SqlDialect.SqlServer, "SELECT a DIV 2 FROM t", "DIV has no direct SQL Server form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t WHERE a REGEXP 'x'", "REGEXP has no direct PostgreSQL form")]
    [TestCase(SqlDialect.Oracle, "SELECT a + INTERVAL 1 DAY FROM t", "INTERVAL has no direct Oracle form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT /*! STRAIGHT_JOIN */ a FROM t", "MySQL runs what is in /*! … */, but it is only a comment in PostgreSQL.")]
    public void Keeps_what_only_MySQL_has_and_says_why(SqlDialect to, string sql, string why)
    {
        var result = FromMySql(sql, to);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(sql));
            Assert.That(result.KeptAsWritten.Single(), Does.StartWith(why));
        });
    }
}
