using SqlTools.Breakdowns.LinqToSql;

namespace SqlTools.LinqToSql.Tests;

/// <summary>#77: a query converted from one dialect to another, its comments and layout kept.</summary>
[TestFixture]
public class SqlDialectConverterTests
{
    private static SqlConversion Convert(string sql, SqlDialect from, SqlDialect to) =>
        SqlDialectConverter.Convert(sql.ReplaceLineEndings("\n"), from, to);

    // #239: a value that isn't a dialect is refused, rather than converted as though it were Snowflake.
    [TestCase(SqlDialect.SqlServer, (SqlDialect)99, "to")]
    [TestCase((SqlDialect)99, SqlDialect.PostgreSql, "from")]
    [TestCase((SqlDialect)99, (SqlDialect)99, "from")]
    public void Refuses_a_dialect_it_does_not_know(SqlDialect from, SqlDialect to, string parameter)
    {
        var refused = Assert.Throws<ArgumentOutOfRangeException>(() => Convert("SELECT TOP (5) a FROM t", from, to));
        Assert.Multiple(() =>
        {
            Assert.That(refused!.ParamName, Is.EqualTo(parameter));
            Assert.That(refused.Message, Does.Contain("99 isn't a dialect the converter knows."));
        });
    }

    [Test]
    public void Converts_the_joins_example_to_PostgreSQL_keeping_its_comment()
    {
        var result = Convert("""
            -- Orders per customer since a date
            SELECT c.CustomerId, c.Name
            FROM dbo.Customers c
            INNER JOIN dbo.Orders o ON o.CustomerId = c.CustomerId
            WHERE o.OrderDate >= @since
            """, SqlDialect.SqlServer, SqlDialect.PostgreSql);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo("""
                -- Orders per customer since a date
                SELECT c.CustomerId, c.Name
                FROM public.Customers c
                INNER JOIN public.Orders o ON o.CustomerId = c.CustomerId
                WHERE o.OrderDate >= :since
                """.ReplaceLineEndings("\n")));
            Assert.That(result.Converted, Is.EqualTo(new[] { "dbo → public", "@since → :since" }));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [Test]
    public void Converts_TOP_to_LIMIT_at_the_end()
    {
        var result = Convert("""
            SELECT TOP (5) o.OrderId, o.Total
            FROM dbo.Orders o
            ORDER BY o.Total DESC
            """, SqlDialect.SqlServer, SqlDialect.Snowflake);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo("SELECT o.OrderId, o.Total\nFROM PUBLIC.Orders o\nORDER BY o.Total DESC\nLIMIT 5"));
            Assert.That(result.Converted, Does.Contain("TOP (5) → LIMIT 5"));
        });
    }

    [Test]
    public void Converts_OFFSET_and_FETCH_to_LIMIT_and_OFFSET_and_back()
    {
        const string sqlServer = "SELECT o.OrderId FROM Orders o ORDER BY o.OrderDate DESC OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY";
        const string postgres = "SELECT o.OrderId FROM Orders o ORDER BY o.OrderDate DESC LIMIT 10 OFFSET 20";

        Assert.Multiple(() =>
        {
            Assert.That(Convert(sqlServer, SqlDialect.SqlServer, SqlDialect.PostgreSql).Sql, Is.EqualTo(postgres));
            Assert.That(Convert(postgres, SqlDialect.PostgreSql, SqlDialect.SqlServer).Sql, Is.EqualTo(sqlServer));
        });
    }

    [Test]
    public void Converts_LIMIT_alone_to_TOP()
    {
        var result = Convert("SELECT u.id FROM public.users u WHERE u.status = :status ORDER BY u.id LIMIT 5", SqlDialect.PostgreSql, SqlDialect.SqlServer);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo("SELECT TOP (5) u.id FROM dbo.users u WHERE u.status = @status ORDER BY u.id"));
            Assert.That(result.Converted, Is.EqualTo(new[] { "public → dbo", ":status → @status", "LIMIT 5 → TOP (5)" }));
        });
    }

    [Test]
    public void Adds_an_ORDER_BY_for_an_OFFSET_without_one()
    {
        var result = Convert("SELECT id FROM users LIMIT 10 OFFSET 20", SqlDialect.PostgreSql, SqlDialect.SqlServer);

        Assert.That(result.Sql, Is.EqualTo("SELECT id FROM users ORDER BY (SELECT NULL) OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY"));
    }

    [Test]
    public void Converts_common_functions_and_joining_text()
    {
        var result = Convert(
            "SELECT ISNULL(c.Nick, c.Name) + ' x', LEN(c.Name) FROM Customers c WHERE c.Joined > DATEADD(day, -30, GETDATE())",
            SqlDialect.SqlServer,
            SqlDialect.PostgreSql);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(
                "SELECT COALESCE(c.Nick, c.Name) || ' x', LENGTH(c.Name) FROM Customers c WHERE c.Joined > (NOW() + INTERVAL '-30 day')"));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [Test]
    public void Snowflake_keeps_DATEADD_and_gets_CURRENT_TIMESTAMP()
    {
        var result = Convert("SELECT 1 FROM t WHERE d > DATEADD(day, -30, GETDATE())", SqlDialect.SqlServer, SqlDialect.Snowflake);

        Assert.That(result.Sql, Is.EqualTo("SELECT 1 FROM t WHERE d > DATEADD(day, -30, CURRENT_TIMESTAMP())"));
    }

    [Test]
    public void Keeps_what_has_no_direct_form_and_says_why()
    {
        var result = Convert("SELECT FORMAT(o.OrderDate, 'yyyy-MM') FROM Orders o", SqlDialect.SqlServer, SqlDialect.PostgreSql);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo("SELECT FORMAT(o.OrderDate, 'yyyy-MM') FROM Orders o"));
            Assert.That(result.KeptAsWritten.Single(), Does.StartWith("FORMAT(o.OrderDate, 'yyyy-MM') has no direct PostgreSQL form"));
        });
    }

    [Test]
    public void Converts_quoted_names()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Convert("SELECT [Order Id] FROM Orders", SqlDialect.SqlServer, SqlDialect.PostgreSql).Sql, Is.EqualTo("SELECT \"Order Id\" FROM Orders"));
            Assert.That(Convert("SELECT \"Order Id\" FROM Orders", SqlDialect.Snowflake, SqlDialect.SqlServer).Sql, Is.EqualTo("SELECT [Order Id] FROM Orders"));
        });
    }

    [Test]
    public void The_same_dialect_changes_nothing()
    {
        var result = Convert("SELECT TOP (1) [x] FROM dbo.t WHERE a = @a", SqlDialect.SqlServer, SqlDialect.SqlServer);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo("SELECT TOP (1) [x] FROM dbo.t WHERE a = @a"));
            Assert.That(result.Converted, Is.Empty);
        });
    }

    // ---- Oracle (#170) ----

    [Test]
    public void Converts_SQL_Server_to_Oracle()
    {
        var result = Convert(
            "SELECT TOP (10) c.Name, ISNULL(c.Nick, 'x') + ' y' FROM dbo.Customers c WHERE c.Joined >= @since ORDER BY c.Name",
            SqlDialect.SqlServer,
            SqlDialect.Oracle);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(
                "SELECT c.Name, NVL(c.Nick, 'x') || ' y' FROM Customers c WHERE c.Joined >= :since ORDER BY c.Name FETCH FIRST 10 ROWS ONLY"));
            Assert.That(result.Converted, Is.EqualTo(new[]
            {
                "TOP (10) → FETCH FIRST 10 ROWS ONLY",
                "ISNULL() → NVL()",
                "+ → || to join text",
                "dbo. dropped: Oracle's default schema is the user's own",
                "@since → :since",
            }));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [Test]
    public void Converts_TOP_to_FETCH_FIRST_at_the_end_for_Oracle()
    {
        var result = Convert("""
            SELECT TOP (5) o.OrderId
            FROM dbo.Orders o
            ORDER BY o.Total DESC
            """, SqlDialect.SqlServer, SqlDialect.Oracle);

        Assert.That(result.Sql, Is.EqualTo("SELECT o.OrderId\nFROM Orders o\nORDER BY o.Total DESC\nFETCH FIRST 5 ROWS ONLY"));
    }

    [Test]
    public void Converts_Oracle_to_SQL_Server()
    {
        var result = Convert(
            "SELECT e.id, NVL(e.nick, e.name) || ' x', SYSDATE FROM employees e WHERE e.dept_id = :dept ORDER BY e.name OFFSET 10 ROWS FETCH NEXT 5 ROWS ONLY",
            SqlDialect.Oracle,
            SqlDialect.SqlServer);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(
                "SELECT e.id, ISNULL(e.nick, e.name) + ' x', GETDATE() FROM employees e WHERE e.dept_id = @dept ORDER BY e.name OFFSET 10 ROWS FETCH NEXT 5 ROWS ONLY"));
            Assert.That(result.Converted, Is.SupersetOf(new[] { "NVL() → ISNULL()", "|| → + to join text", "SYSDATE → GETDATE()", ":dept → @dept" }));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [Test]
    public void Converts_Oracle_FETCH_FIRST_alone_to_TOP_and_adds_an_ORDER_BY_for_its_OFFSET()
    {
        var top = Convert("SELECT id FROM users FETCH FIRST 5 ROWS ONLY", SqlDialect.Oracle, SqlDialect.SqlServer);
        var offset = Convert("SELECT id FROM users OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY", SqlDialect.Oracle, SqlDialect.SqlServer);

        Assert.Multiple(() =>
        {
            Assert.That(top.Sql, Is.EqualTo("SELECT TOP (5) id FROM users"));
            Assert.That(top.Converted, Is.EqualTo(new[] { "FETCH FIRST 5 ROWS ONLY → TOP (5)" }));
            Assert.That(offset.Sql, Is.EqualTo("SELECT id FROM users ORDER BY (SELECT NULL) OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY"));
        });
    }

    [Test]
    public void Converts_Oracle_to_PostgreSQL_dropping_FROM_DUAL()
    {
        var dual = Convert("SELECT SYSTIMESTAMP, NVL(a, b) FROM DUAL", SqlDialect.Oracle, SqlDialect.PostgreSql);
        var paging = Convert("SELECT id FROM users ORDER BY id OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY", SqlDialect.Oracle, SqlDialect.PostgreSql);

        Assert.Multiple(() =>
        {
            Assert.That(dual.Sql, Is.EqualTo("SELECT NOW(), COALESCE(a, b)"));
            Assert.That(dual.Converted, Is.EqualTo(new[] { "SYSTIMESTAMP → NOW()", "NVL() → COALESCE()", "FROM DUAL dropped" }));
            Assert.That(paging.Sql, Is.EqualTo("SELECT id FROM users ORDER BY id LIMIT 10 OFFSET 20"));
        });
    }

    [Test]
    public void Converts_Oracle_to_Snowflake_keeping_DUAL()
    {
        var result = Convert("SELECT SYSDATE FROM DUAL WHERE x = :x", SqlDialect.Oracle, SqlDialect.Snowflake);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo("SELECT CURRENT_TIMESTAMP() FROM DUAL WHERE x = :x"));
            Assert.That(result.Converted, Is.EqualTo(new[] { "SYSDATE → CURRENT_TIMESTAMP()" }));
        });
    }

    [Test]
    public void Converts_LIMIT_to_Oracle_paging()
    {
        var both = Convert("SELECT id FROM users ORDER BY id LIMIT 10 OFFSET 20", SqlDialect.PostgreSql, SqlDialect.Oracle);
        var limit = Convert("SELECT id FROM users LIMIT 5", SqlDialect.Snowflake, SqlDialect.Oracle);
        var all = Convert("SELECT id FROM users LIMIT ALL", SqlDialect.PostgreSql, SqlDialect.Oracle);

        Assert.Multiple(() =>
        {
            Assert.That(both.Sql, Is.EqualTo("SELECT id FROM users ORDER BY id OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY"));
            Assert.That(both.Converted, Is.EqualTo(new[] { "LIMIT 10 OFFSET 20 → OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY" }));
            Assert.That(limit.Sql, Is.EqualTo("SELECT id FROM users FETCH FIRST 5 ROWS ONLY"));
            Assert.That(all.Sql, Is.EqualTo("SELECT id FROM users"));
            Assert.That(all.Converted, Is.EqualTo(new[] { "LIMIT ALL dropped" }));
        });
    }

    [Test]
    public void SQL_Servers_OFFSET_and_FETCH_is_already_Oracles()
    {
        const string sql = "SELECT id FROM t ORDER BY id OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY";
        var result = Convert(sql, SqlDialect.SqlServer, SqlDialect.Oracle);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(sql));
            Assert.That(result.Converted, Is.Empty);
        });
    }

    [Test]
    public void Converts_parameters_and_quoted_names_to_and_from_Oracle()
    {
        var positional = Convert("SELECT id FROM users WHERE id = $1 AND name = :name", SqlDialect.PostgreSql, SqlDialect.Oracle);

        Assert.Multiple(() =>
        {
            Assert.That(positional.Sql, Is.EqualTo("SELECT id FROM users WHERE id = :1 AND name = :name"));
            Assert.That(positional.Converted, Is.EqualTo(new[] { "$1 → :1" }));
            Assert.That(Convert("SELECT [Order Id] FROM Orders", SqlDialect.SqlServer, SqlDialect.Oracle).Sql, Is.EqualTo("SELECT \"Order Id\" FROM Orders"));
            Assert.That(Convert("SELECT \"Order Id\" FROM Orders", SqlDialect.Oracle, SqlDialect.SqlServer).Sql, Is.EqualTo("SELECT [Order Id] FROM Orders"));
        });
    }

    [Test]
    public void Adds_FROM_DUAL_to_an_Oracle_SELECT_without_FROM()
    {
        Assert.Multiple(() =>
        {
            var now = Convert("SELECT GETDATE()", SqlDialect.SqlServer, SqlDialect.Oracle);
            Assert.That(now.Sql, Is.EqualTo("SELECT SYSDATE FROM DUAL"));
            Assert.That(now.Converted, Is.EqualTo(new[] { "GETDATE() → SYSDATE", "FROM DUAL added: an Oracle SELECT needs a FROM" }));
            Assert.That(Convert("SELECT NOW()", SqlDialect.PostgreSql, SqlDialect.Oracle).Sql, Is.EqualTo("SELECT SYSTIMESTAMP FROM DUAL"));
            Assert.That(Convert("SELECT CURRENT_TIMESTAMP(3)", SqlDialect.Snowflake, SqlDialect.Oracle).Sql, Is.EqualTo("SELECT CURRENT_TIMESTAMP(3) FROM DUAL"));
            Assert.That(Convert("SELECT 1 AS n UNION ALL SELECT 2 ORDER BY n", SqlDialect.PostgreSql, SqlDialect.Oracle).Sql,
                Is.EqualTo("SELECT 1 AS n FROM DUAL UNION ALL SELECT 2 FROM DUAL ORDER BY n"));
            Assert.That(Convert("SELECT 1;", SqlDialect.SqlServer, SqlDialect.Oracle).Sql, Is.EqualTo("SELECT 1 FROM DUAL;"));
            Assert.That(Convert("SELECT a FROM t WHERE a IN (SELECT 1)", SqlDialect.SqlServer, SqlDialect.Oracle).Sql,
                Is.EqualTo("SELECT a FROM t WHERE a IN (SELECT 1 FROM DUAL)"));
        });
    }

    [Test]
    public void Converts_functions_and_schemas_to_Oracle()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Convert("SELECT IFNULL(a, 0) FROM t", SqlDialect.Snowflake, SqlDialect.Oracle).Sql, Is.EqualTo("SELECT NVL(a, 0) FROM t"));
            Assert.That(Convert("SELECT COALESCE(a, b, 0) FROM t", SqlDialect.PostgreSql, SqlDialect.Oracle).Sql, Is.EqualTo("SELECT COALESCE(a, b, 0) FROM t"));
            Assert.That(Convert("SELECT LEN(a) FROM t", SqlDialect.SqlServer, SqlDialect.Oracle).Sql, Is.EqualTo("SELECT LENGTH(a) FROM t"));
            Assert.That(Convert("SELECT u.id FROM public.users u", SqlDialect.PostgreSql, SqlDialect.Oracle).Sql, Is.EqualTo("SELECT u.id FROM users u"));
            Assert.That(Convert("SELECT ID FROM ANALYTICS.PUBLIC.ORDERS", SqlDialect.Snowflake, SqlDialect.Oracle).Sql, Is.EqualTo("SELECT ID FROM ANALYTICS.PUBLIC.ORDERS"));
        });
    }

    [Test]
    public void Keeps_what_has_no_Oracle_form_and_says_why()
    {
        var cast = Convert("SELECT a::int FROM t", SqlDialect.PostgreSql, SqlDialect.Oracle);
        var format = Convert("SELECT FORMAT(o.d, 'yyyy') FROM Orders o", SqlDialect.SqlServer, SqlDialect.Oracle);
        var functions = Convert("SELECT DATEADD(day, 1, o.d), IIF(o.x = 1, 'a', 'b') FROM Orders o", SqlDialect.SqlServer, SqlDialect.Oracle);
        var ilike = Convert("SELECT a FROM t WHERE a ILIKE 'x%'", SqlDialect.PostgreSql, SqlDialect.Oracle);

        Assert.Multiple(() =>
        {
            Assert.That(cast.Sql, Is.EqualTo("SELECT a::int FROM t"));
            Assert.That(cast.KeptAsWritten, Is.EqualTo(new[] { "A :: cast has no Oracle form, so it is kept as written. Oracle would use CAST(value AS type)." }));
            Assert.That(format.KeptAsWritten.Single(), Does.StartWith("FORMAT(o.d, 'yyyy') has no direct Oracle form"));
            Assert.That(functions.Sql, Is.EqualTo("SELECT DATEADD(day, 1, o.d), IIF(o.x = 1, 'a', 'b') FROM Orders o"));
            Assert.That(functions.KeptAsWritten, Is.EqualTo(new[]
            {
                "DATEADD(day, 1, o.d) has no direct Oracle form, so it is kept as written.",
                "IIF(o.x = 1, 'a', 'b') has no direct Oracle form, so it is kept as written.",
            }));
            Assert.That(ilike.KeptAsWritten, Is.EqualTo(new[] { "ILIKE has no Oracle form, so it is kept as written." }));
        });
    }

    [Test]
    public void Keeps_what_Oracle_has_and_the_others_lack()
    {
        var rownum = Convert("SELECT a FROM t WHERE ROWNUM <= 5", SqlDialect.Oracle, SqlDialect.SqlServer);
        var decode = Convert("SELECT DECODE(a, 1, 'x') FROM t", SqlDialect.Oracle, SqlDialect.SqlServer);

        Assert.Multiple(() =>
        {
            Assert.That(rownum.Sql, Is.EqualTo("SELECT a FROM t WHERE ROWNUM <= 5"));
            Assert.That(rownum.KeptAsWritten, Is.EqualTo(new[] { "ROWNUM has no SQL Server form, so it is kept as written." }));
            Assert.That(decode.KeptAsWritten, Is.EqualTo(new[] { "DECODE(a, 1, 'x') has no direct SQL Server form, so it is kept as written." }));
        });
    }

    // ---- #223: conversions that were wrong with no note ----

    // A parameter in the paging, which the rules token by token don't see.
    [TestCase(SqlDialect.SqlServer, SqlDialect.PostgreSql, "SELECT a FROM t ORDER BY a OFFSET 0 ROWS FETCH NEXT @take ROWS ONLY", "SELECT a FROM t ORDER BY a LIMIT :take OFFSET 0")]
    [TestCase(SqlDialect.SqlServer, SqlDialect.Snowflake, "SELECT a FROM t ORDER BY a OFFSET 0 ROWS FETCH NEXT @take ROWS ONLY", "SELECT a FROM t ORDER BY a LIMIT :take OFFSET 0")]
    [TestCase(SqlDialect.SqlServer, SqlDialect.Oracle, "SELECT a FROM t ORDER BY a OFFSET 0 ROWS FETCH NEXT @take ROWS ONLY", "SELECT a FROM t ORDER BY a OFFSET 0 ROWS FETCH NEXT :take ROWS ONLY")]
    [TestCase(SqlDialect.PostgreSql, SqlDialect.SqlServer, "SELECT a FROM t LIMIT :n", "SELECT TOP (@n) a FROM t")]
    [TestCase(SqlDialect.MySql, SqlDialect.PostgreSql, "SELECT a FROM t LIMIT @n", "SELECT a FROM t LIMIT :n")]
    // A count or offset that's worked out.
    [TestCase(SqlDialect.SqlServer, SqlDialect.PostgreSql, "SELECT a FROM t ORDER BY a OFFSET (@page - 1) * 10 ROWS FETCH NEXT 10 ROWS ONLY", "SELECT a FROM t ORDER BY a LIMIT 10 OFFSET (:page - 1) * 10")]
    [TestCase(SqlDialect.SqlServer, SqlDialect.Oracle, "SELECT a FROM t ORDER BY a OFFSET (@page - 1) * 10 ROWS FETCH NEXT 10 ROWS ONLY", "SELECT a FROM t ORDER BY a OFFSET (:page - 1) * 10 ROWS FETCH NEXT 10 ROWS ONLY")]
    [TestCase(SqlDialect.PostgreSql, SqlDialect.SqlServer, "SELECT a FROM t ORDER BY a LIMIT 10 OFFSET (:page - 1) * 10", "SELECT a FROM t ORDER BY a OFFSET (@page - 1) * 10 ROWS FETCH NEXT 10 ROWS ONLY")]
    // Every + in a chain that joins text.
    [TestCase(SqlDialect.SqlServer, SqlDialect.PostgreSql, "SELECT a + b + 'x' FROM t", "SELECT a || b || 'x' FROM t")]
    [TestCase(SqlDialect.SqlServer, SqlDialect.Snowflake, "SELECT 'x' + a + b FROM t", "SELECT 'x' || a || b FROM t")]
    [TestCase(SqlDialect.SqlServer, SqlDialect.Oracle, "SELECT a + b + 'x' FROM t", "SELECT a || b || 'x' FROM t")]
    [TestCase(SqlDialect.SqlServer, SqlDialect.PostgreSql, "SELECT a + b, (a + b) * 2 FROM t", "SELECT a + b, (a + b) * 2 FROM t")]
    // MySQL's <=>, TRUE and FALSE, and a \ in text.
    [TestCase(SqlDialect.MySql, SqlDialect.PostgreSql, "SELECT a FROM t WHERE a <=> b AND c<=>d AND a <= 1", "SELECT a FROM t WHERE a IS NOT DISTINCT FROM b AND c IS NOT DISTINCT FROM d AND a <= 1")]
    [TestCase(SqlDialect.MySql, SqlDialect.SqlServer, "SELECT a FROM t WHERE a <=> b", "SELECT a FROM t WHERE a IS NOT DISTINCT FROM b")]
    [TestCase(SqlDialect.PostgreSql, SqlDialect.SqlServer, "SELECT a FROM t WHERE a = TRUE OR b = FALSE", "SELECT a FROM t WHERE a = 1 OR b = 0")]
    [TestCase(SqlDialect.Snowflake, SqlDialect.Oracle, "SELECT TRUE", "SELECT 1 FROM DUAL")]
    [TestCase(SqlDialect.PostgreSql, SqlDialect.Snowflake, @"SELECT a FROM t WHERE a = 'C:\x'", @"SELECT a FROM t WHERE a = 'C:\\x'")]
    [TestCase(SqlDialect.SqlServer, SqlDialect.Snowflake, @"SELECT a FROM t WHERE a = 'C:\x'", @"SELECT a FROM t WHERE a = 'C:\\x'")]
    public void Converts_what_it_got_wrong_with_no_note(SqlDialect from, SqlDialect to, string sql, string expected)
    {
        var result = Convert(sql, from, to);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(expected));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [TestCase(SqlDialect.SqlServer, SqlDialect.Snowflake, "SELECT a FROM t ORDER BY a OFFSET (@page - 1) * 10 ROWS FETCH NEXT 10 ROWS ONLY",
        "OFFSET (@page - 1) * 10 ROWS FETCH NEXT 10 ROWS ONLY is kept as written: Snowflake's LIMIT and OFFSET take only a number, not one that's worked out.")]
    [TestCase(SqlDialect.PostgreSql, SqlDialect.SqlServer, "SELECT a FROM t WHERE a IS TRUE", "IS TRUE has no direct SQL Server form, so it is kept as written.")]
    [TestCase(SqlDialect.PostgreSql, SqlDialect.Oracle, "SELECT a FROM t WHERE a IS NOT FALSE", "IS NOT FALSE has no direct Oracle form, so it is kept as written.")]
    [TestCase(SqlDialect.MySql, SqlDialect.Oracle, "SELECT a FROM t WHERE a <=> b", "<=> compares two values, NULLs included, and has no direct Oracle form here, so it is kept as written.")]
    public void Keeps_what_it_got_wrong_with_no_note_and_says_why(SqlDialect from, SqlDialect to, string sql, string why)
    {
        var result = Convert(sql, from, to);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(sql));
            Assert.That(result.KeptAsWritten, Is.EqualTo(new[] { why }));
        });
    }

    [Test]
    public void Says_what_it_changed_in_the_paging_and_operators()
    {
        var limit = Convert("SELECT a FROM t LIMIT :n", SqlDialect.PostgreSql, SqlDialect.SqlServer);
        var workedOut = Convert("SELECT a FROM t ORDER BY a OFFSET (@page - 1) * 10 ROWS FETCH NEXT 10 ROWS ONLY", SqlDialect.SqlServer, SqlDialect.PostgreSql);
        var nullSafe = Convert("SELECT a FROM t WHERE a <=> b", SqlDialect.MySql, SqlDialect.SqlServer);
        var backslash = Convert(@"SELECT 'C:\x'", SqlDialect.PostgreSql, SqlDialect.Snowflake);

        Assert.Multiple(() =>
        {
            Assert.That(limit.Converted, Is.EqualTo(new[] { ":n → @n", "LIMIT :n → TOP (@n)" }));
            Assert.That(workedOut.Converted, Is.EqualTo(new[]
            {
                "@page → :page",
                "OFFSET (@page - 1) * 10 ROWS FETCH NEXT 10 ROWS ONLY → LIMIT 10 OFFSET (:page - 1) * 10",
            }));
            Assert.That(nullSafe.Converted, Is.EqualTo(new[] { "<=> → IS NOT DISTINCT FROM, which SQL Server has from 2022" }));
            Assert.That(backslash.Converted, Is.EqualTo(new[] { @"\ in text → \\, as Snowflake reads \ as an escape" }));
        });
    }
}
