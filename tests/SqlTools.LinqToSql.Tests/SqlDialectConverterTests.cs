using SqlTools.Breakdowns.LinqToSql;

namespace SqlTools.LinqToSql.Tests;

/// <summary>#77: a query converted from one dialect to another, its comments and layout kept.</summary>
[TestFixture]
public class SqlDialectConverterTests
{
    private static SqlConversion Convert(string sql, SqlDialect from, SqlDialect to) =>
        SqlDialectConverter.Convert(sql.ReplaceLineEndings("\n"), from, to);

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
}
