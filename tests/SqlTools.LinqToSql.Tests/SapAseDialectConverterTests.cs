using SqlTools.Breakdowns.LinqToSql;

namespace SqlTools.LinqToSql.Tests;

/// <summary>#183: a query converted to and from SAP ASE, whose Transact-SQL SQL Server's grew from.</summary>
[TestFixture]
public class SapAseDialectConverterTests
{
    private const string RowsLimitNote = "ROWS LIMIT needs SAP ASE 16.0 SP03 or later: earlier versions have only SELECT TOP n.";

    private static SqlConversion ToSapAse(string sql, SqlDialect from) => SqlDialectConverter.Convert(sql, from, SqlDialect.SapAse);

    private static SqlConversion FromSapAse(string sql, SqlDialect to) => SqlDialectConverter.Convert(sql, SqlDialect.SapAse, to);

    [Test]
    public void Converts_SQL_Server_to_SAP_ASE()
    {
        var result = ToSapAse(
            "SELECT TOP (10) [Name], ISNULL(Nick, 'x') + ' y' AS Label, GETDATE() FROM dbo.Customers WHERE Joined >= @since ORDER BY [Name]",
            SqlDialect.SqlServer);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(
                "SELECT TOP 10 [Name], ISNULL(Nick, 'x') + ' y' AS Label, GETDATE() FROM dbo.Customers WHERE Joined >= @since ORDER BY [Name]"));
            Assert.That(result.Converted, Is.EqualTo(new[] { "TOP (10) → TOP 10" }));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [Test]
    public void Converts_SAP_ASE_to_SQL_Server()
    {
        var result = FromSapAse(
            "SELECT c.id, \"Full Name\", c.a || c.b FROM customers c WHERE c.region = @region ORDER BY c.id ROWS LIMIT 10 OFFSET 20",
            SqlDialect.SqlServer);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(
                "SELECT c.id, [Full Name], c.a + c.b FROM customers c WHERE c.region = @region ORDER BY c.id OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY"));
            Assert.That(result.Converted, Is.EqualTo(new[]
            {
                "\"names\" → [names]",
                "|| → + to join text",
                "ROWS LIMIT 10 OFFSET 20 → OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY",
            }));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [Test]
    public void Converts_between_SAP_ASE_and_SQL_Server_only_where_they_differ()
    {
        const string Sql = "SELECT TOP 10 a, ISNULL(b, 0), CONVERT(VARCHAR(10), d, 101) FROM dbo.t WHERE c = @c AND d > DATEADD(day, -7, GETDATE()) ORDER BY a";

        Assert.Multiple(() =>
        {
            Assert.That(ToSapAse(Sql, SqlDialect.SqlServer).Sql, Is.EqualTo(Sql));
            Assert.That(FromSapAse(Sql, SqlDialect.SqlServer).Sql, Is.EqualTo(Sql));
            Assert.That(ToSapAse(Sql, SqlDialect.SqlServer).Converted, Is.Empty);
            Assert.That(FromSapAse(Sql, SqlDialect.SqlServer).Converted, Is.Empty);
            Assert.That(ToSapAse(Sql, SqlDialect.SqlServer).KeptAsWritten, Is.Empty);
            Assert.That(FromSapAse(Sql, SqlDialect.SqlServer).KeptAsWritten, Is.Empty);
        });
    }

    // ---- To SAP ASE ----

    // Paging: a number of rows alone is TOP n, which every version runs.
    [TestCase(SqlDialect.SqlServer, "SELECT TOP (5) a FROM t ORDER BY a", "SELECT TOP 5 a FROM t ORDER BY a")]
    [TestCase(SqlDialect.SqlServer, "SELECT DISTINCT TOP (5) a FROM t", "SELECT DISTINCT TOP 5 a FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t ORDER BY a LIMIT 5", "SELECT TOP 5 a FROM t ORDER BY a")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t FETCH FIRST 5 ROWS ONLY", "SELECT TOP 5 a FROM t")]
    [TestCase(SqlDialect.MySql, "SELECT a FROM t LIMIT 5", "SELECT TOP 5 a FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t LIMIT ALL", "SELECT a FROM t")]
    // Names and parameters, as SQL Server's.
    [TestCase(SqlDialect.PostgreSql, "SELECT \"Full Name\" FROM public.t WHERE b = $1", "SELECT [Full Name] FROM dbo.t WHERE b = @p1")]
    [TestCase(SqlDialect.MySql, "SELECT `a` FROM t WHERE b = ?", "SELECT [a] FROM t WHERE b = @p1")]
    [TestCase(SqlDialect.BigQuery, "SELECT `a` FROM t WHERE b = @b", "SELECT [a] FROM t WHERE b = @b")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t WHERE b = :b", "SELECT a FROM t WHERE b = @b")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t WHERE b = TRUE", "SELECT a FROM t WHERE b = 1")]
    // Text: || stays ||, as SAP ASE has it, and + stays +.
    [TestCase(SqlDialect.PostgreSql, "SELECT a || ' ' || b FROM t", "SELECT a || ' ' || b FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT a + ' ' + b FROM t", "SELECT a + ' ' + b FROM t")]
    [TestCase(SqlDialect.MySql, @"SELECT 'it\'s' FROM t", "SELECT 'it''s' FROM t")]
    // Functions: ISNULL for a two-argument NVL or IFNULL, GETDATE() for the current time, and CASE for IIF.
    [TestCase(SqlDialect.MySql, "SELECT IFNULL(a, 0), NOW() FROM t", "SELECT ISNULL(a, 0), GETDATE() FROM t")]
    [TestCase(SqlDialect.Oracle, "SELECT NVL(a, 0), SYSDATE FROM DUAL", "SELECT ISNULL(a, 0), GETDATE()")]
    [TestCase(SqlDialect.Snowflake, "SELECT NVL(a, 0), CURRENT_TIMESTAMP() FROM t", "SELECT ISNULL(a, 0), GETDATE() FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT NOW(), CURRENT_TIMESTAMP, COALESCE(a, b, c) FROM t", "SELECT GETDATE(), GETDATE(), COALESCE(a, b, c) FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT IIF(a = 1, 'x', 'y') FROM t", "SELECT CASE WHEN a = 1 THEN 'x' ELSE 'y' END FROM t")]
    [TestCase(SqlDialect.Snowflake, "SELECT IFF(a = 1, 'x', 'y') FROM t", "SELECT CASE WHEN a = 1 THEN 'x' ELSE 'y' END FROM t")]
    [TestCase(SqlDialect.MySql, "SELECT IF(a = 1, 'x', 'y') FROM t", "SELECT CASE WHEN a = 1 THEN 'x' ELSE 'y' END FROM t")]
    [TestCase(SqlDialect.PostgreSql, "SELECT LENGTH(a) FROM t", "SELECT LEN(a) FROM t")]
    // What SAP ASE shares with SQL Server stays as it is.
    [TestCase(SqlDialect.SqlServer, "SELECT a INTO #totals FROM t WHERE b = @b", "SELECT a INTO #totals FROM t WHERE b = @b")]
    public void Converts_to_SAP_ASE(SqlDialect from, string sql, string expected)
    {
        var result = ToSapAse(sql, from);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(expected));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    // Paging with an offset, or a count that's a variable, is ROWS LIMIT, which needs 16.0 SP03.
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t ORDER BY a OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY", "SELECT a FROM t ORDER BY a ROWS LIMIT 10 OFFSET 20")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t ORDER BY a OFFSET @skip ROWS FETCH NEXT @take ROWS ONLY", "SELECT a FROM t ORDER BY a ROWS LIMIT @take OFFSET @skip")]
    [TestCase(SqlDialect.SqlServer, "SELECT TOP (@n) a FROM t ORDER BY a", "SELECT a FROM t ORDER BY a ROWS LIMIT @n")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t LIMIT 10 OFFSET 20", "SELECT a FROM t ROWS LIMIT 10 OFFSET 20")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t LIMIT $1", "SELECT a FROM t ROWS LIMIT @p1")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t OFFSET 5", "SELECT a FROM t ROWS LIMIT 2147483647 OFFSET 5")]
    [TestCase(SqlDialect.MySql, "SELECT a FROM t LIMIT 10, 5", "SELECT a FROM t ROWS LIMIT 5 OFFSET 10")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t ORDER BY a OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY", "SELECT a FROM t ORDER BY a ROWS LIMIT 10 OFFSET 20")]
    public void Pages_with_an_offset_as_ROWS_LIMIT_and_says_it_needs_16_SP03(SqlDialect from, string sql, string expected)
    {
        var result = ToSapAse(sql, from);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(expected));
            Assert.That(result.KeptAsWritten, Is.EqualTo(new[] { RowsLimitNote }));
        });
    }

    [TestCase(SqlDialect.SqlServer, "WITH c AS (SELECT id FROM t) SELECT id FROM c", "WITH … AS (…), a common table expression, has no SAP ASE form")]
    [TestCase(SqlDialect.PostgreSql, "WITH RECURSIVE n (x) AS (SELECT 1 UNION ALL SELECT x + 1 FROM n WHERE x < 5) SELECT x FROM n", "WITH … AS (…), a common table expression, has no SAP ASE form")]
    [TestCase(SqlDialect.SqlServer, "SELECT ROW_NUMBER() OVER (ORDER BY a) FROM t", "A window function (OVER) has no SAP ASE form")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t INTERSECT SELECT a FROM u", "INTERSECT has no SAP ASE form, so it is kept as written. SAP ASE would use EXISTS.")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t EXCEPT SELECT a FROM u", "EXCEPT has no SAP ASE form, so it is kept as written. SAP ASE would use NOT EXISTS.")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t MINUS SELECT a FROM u", "MINUS has no SAP ASE form")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t FULL OUTER JOIN u ON t.id = u.id", "FULL JOIN has no SAP ASE form")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t CROSS JOIN u", "CROSS JOIN has no SAP ASE form")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t CROSS APPLY (SELECT TOP 1 b FROM u WHERE u.id = t.id) x", "CROSS APPLY has no SAP ASE form")]
    [TestCase(SqlDialect.SqlServer, "INSERT INTO t (a) VALUES (1), (2)", "INSERT … VALUES with more than one row has no SAP ASE form")]
    [TestCase(SqlDialect.SqlServer, "SELECT TOP (10) PERCENT a FROM t", "TOP (10) PERCENT has no SAP ASE form")]
    [TestCase(SqlDialect.SqlServer, "SELECT TOP (5) WITH TIES a FROM t ORDER BY a", "TOP (5) WITH TIES has no SAP ASE form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t ORDER BY a FETCH FIRST 5 ROWS WITH TIES", "FETCH FIRST 5 ROWS WITH TIES is kept as written: SAP ASE has no WITH TIES in its paging")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t ORDER BY a OFFSET (@page - 1) * 10 ROWS FETCH NEXT 10 ROWS ONLY",
        "OFFSET (@page - 1) * 10 ROWS FETCH NEXT 10 ROWS ONLY is kept as written: SAP ASE's TOP takes a number")]
    [TestCase(SqlDialect.SqlServer, "SELECT TRY_CONVERT(INT, a) FROM t", "TRY_CONVERT(INT, a) has no SAP ASE form, so it is kept as written: it's SQL Server's. SAP ASE would use CONVERT")]
    [TestCase(SqlDialect.SqlServer, "SELECT FORMAT(d, 'yyyy') FROM t", "FORMAT(d, 'yyyy') has no SAP ASE form")]
    [TestCase(SqlDialect.SqlServer, "SELECT EOMONTH(d), CHOOSE(a, 'x', 'y') FROM t", "EOMONTH(d) has no SAP ASE form")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t WITH (NOLOCK)", "WITH (NOLOCK) is a SQL Server table hint")]
    [TestCase(SqlDialect.SqlServer, "SELECT STRING_AGG(a, ',') FROM t", "STRING_AGG(a, ',') has no SAP ASE form, so it is kept as written. SAP ASE has no aggregate")]
    [TestCase(SqlDialect.Oracle, "SELECT LISTAGG(a, ',') WITHIN GROUP (ORDER BY a) FROM t", "LISTAGG(a, ',') has no SAP ASE form")]
    [TestCase(SqlDialect.MySql, "SELECT GROUP_CONCAT(a) FROM t", "GROUP_CONCAT(a) has no SAP ASE form")]
    [TestCase(SqlDialect.PostgreSql, "INSERT INTO t (a) VALUES (1) RETURNING a", "RETURNING has no SAP ASE form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a::int FROM t", "A :: cast has no SAP ASE form")]
    [TestCase(SqlDialect.MySql, "SELECT a FROM t WHERE a <=> b", "<=> compares two values, NULLs included, and has no direct SAP ASE form")]
    public void Keeps_what_SAP_ASE_doesnt_have_and_says_why(SqlDialect from, string sql, string why)
    {
        var result = ToSapAse(sql, from);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(sql));
            Assert.That(result.KeptAsWritten, Has.Some.StartsWith(why));
        });
    }

    // ---- From SAP ASE ----

    // Paging: TOP n is SQL Server's, and ROWS LIMIT the others' LIMIT.
    [TestCase(SqlDialect.SqlServer, "SELECT TOP 5 a FROM t", "SELECT TOP 5 a FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t ROWS LIMIT 10", "SELECT TOP (10) a FROM t")]
    [TestCase(SqlDialect.SqlServer, "SELECT a FROM t ROWS LIMIT 10 OFFSET 20", "SELECT a FROM t ORDER BY (SELECT NULL) OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY")]
    [TestCase(SqlDialect.PostgreSql, "SELECT TOP 5 a FROM t ORDER BY a", "SELECT a FROM t ORDER BY a LIMIT 5")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t ORDER BY a ROWS LIMIT 10 OFFSET 20", "SELECT a FROM t ORDER BY a LIMIT 10 OFFSET 20")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t ROWS LIMIT @n", "SELECT a FROM t LIMIT :n")]
    [TestCase(SqlDialect.Oracle, "SELECT TOP 5 a FROM t ORDER BY a", "SELECT a FROM t ORDER BY a FETCH FIRST 5 ROWS ONLY")]
    [TestCase(SqlDialect.Oracle, "SELECT a FROM t ORDER BY a ROWS LIMIT 10 OFFSET 20", "SELECT a FROM t ORDER BY a OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY")]
    [TestCase(SqlDialect.MySql, "SELECT TOP 5 a FROM t", "SELECT a FROM t LIMIT 5")]
    [TestCase(SqlDialect.Redshift, "SELECT a FROM t ROWS LIMIT 10 OFFSET 20", "SELECT a FROM t LIMIT 10 OFFSET 20")]
    // Names, parameters, text and functions, as SQL Server's.
    [TestCase(SqlDialect.PostgreSql, "SELECT [Full Name], ISNULL(a, 0), GETDATE(), LEN(a) FROM dbo.t WHERE b = @b",
        "SELECT \"Full Name\", COALESCE(a, 0), NOW(), LENGTH(a) FROM public.t WHERE b = :b")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a + 'x' FROM t", "SELECT a || 'x' FROM t")]
    [TestCase(SqlDialect.MySql, "SELECT \"Full Name\", ISNULL(a, 0) FROM t WHERE b = @b", "SELECT `Full Name`, IFNULL(a, 0) FROM t WHERE b = @b")]
    [TestCase(SqlDialect.Oracle, "SELECT GETDATE(), ISNULL(a, 0) FROM t", "SELECT SYSDATE, NVL(a, 0) FROM t")]
    [TestCase(SqlDialect.Snowflake, "SELECT ISNULL(a, 0) FROM t WHERE b = @b", "SELECT COALESCE(a, 0) FROM t WHERE b = :b")]
    public void Converts_from_SAP_ASE(SqlDialect to, string sql, string expected)
    {
        var result = FromSapAse(sql, to);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(expected));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [Test]
    public void Says_ROWS_LIMIT_in_the_notes_of_its_paging()
    {
        var toPostgres = FromSapAse("SELECT a FROM t ORDER BY a ROWS LIMIT 10 OFFSET 20", SqlDialect.PostgreSql);
        var toOracle = FromSapAse("SELECT a FROM t ORDER BY a ROWS LIMIT 10 OFFSET 20", SqlDialect.Oracle);

        Assert.Multiple(() =>
        {
            Assert.That(toPostgres.Converted, Is.EqualTo(new[] { "ROWS LIMIT → LIMIT" }));
            Assert.That(toOracle.Converted, Is.EqualTo(new[] { "ROWS LIMIT 10 OFFSET 20 → OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY" }));
        });
    }

    [TestCase(SqlDialect.PostgreSql, "SELECT c.name, o.total FROM customers c, orders o WHERE c.id *= o.customer_id",
        "*= is SAP ASE's old outer join, which PostgreSQL has no form for, so it is kept as written. PostgreSQL would use LEFT JOIN … ON … in the FROM clause.")]
    [TestCase(SqlDialect.SqlServer, "SELECT c.name FROM customers c, orders o WHERE c.id =* o.customer_id",
        "=* is SAP ASE's old outer join, which SQL Server no longer runs, so it is kept as written. SQL Server would use RIGHT JOIN … ON … in the FROM clause.")]
    [TestCase(SqlDialect.SqlServer, "SELECT region, amount FROM sales ORDER BY region COMPUTE SUM(amount) BY region",
        "COMPUTE … is SAP ASE's summary rows, which SQL Server has no form for")]
    [TestCase(SqlDialect.PostgreSql, "SELECT region, amount FROM sales ORDER BY region COMPUTE SUM(amount)",
        "COMPUTE … is SAP ASE's summary rows, which PostgreSQL has no form for")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t AT ISOLATION READ UNCOMMITTED", "AT ISOLATION has no PostgreSQL form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t FOR BROWSE", "FOR BROWSE has no PostgreSQL form")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM t PLAN '(i_scan t_idx t)'", "PLAN '…' is SAP ASE's abstract plan")]
    [TestCase(SqlDialect.PostgreSql, "SELECT a FROM #totals", "#totals is a SAP ASE temporary table, which PostgreSQL names another way")]
    [TestCase(SqlDialect.SqlServer, "SELECT STR_REPLACE(a, 'x', 'y') FROM t", "STR_REPLACE(a, 'x', 'y') has no direct SQL Server form")]
    public void Keeps_what_only_SAP_ASE_has_and_says_why(SqlDialect to, string sql, string why)
    {
        var result = FromSapAse(sql, to);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(sql));
            Assert.That(result.KeptAsWritten, Has.Some.StartsWith(why));
        });
    }

    [Test]
    public void SQL_Server_has_SAP_ASEs_temporary_tables_and_FOR_BROWSE()
    {
        var result = FromSapAse("SELECT a FROM #totals FOR BROWSE", SqlDialect.SqlServer);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo("SELECT a FROM #totals FOR BROWSE"));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [Test]
    public void Names_SAP_ASE_in_what_other_dialects_keep()
    {
        var result = SqlDialectConverter.Convert("SELECT a FROM t QUALIFY ROW_NUMBER() OVER (ORDER BY a) = 1", SqlDialect.Snowflake, SqlDialect.SapAse);

        Assert.That(result.KeptAsWritten, Has.Some.StartsWith("QUALIFY has no SAP ASE form"));
    }
}
