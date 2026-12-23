using SqlTools.Breakdowns.LinqToSql;

namespace SqlTools.LinqToSql.Tests;

/// <summary>#227: a recursive CTE gets RECURSIVE where the dialect needs it, loses it where it can't have it, and gets Oracle's column list.</summary>
[TestFixture]
public class RecursiveCteConversionTests
{
    private const string PostgresCounter = "WITH RECURSIVE a AS (SELECT 1 AS n UNION ALL SELECT n + 1 FROM a WHERE n < 5) SELECT n FROM a";
    private const string SqlServerCounter = "WITH a AS (SELECT 1 AS n UNION ALL SELECT n + 1 FROM a WHERE n < 5) SELECT n FROM a";
    private const string OracleColumnList = "a AS (…) → a (n) AS (…): Oracle needs the column list on a recursive CTE";
    private const string DualAdded = "FROM DUAL added: an Oracle SELECT needs a FROM";

    private static SqlConversion Convert(string sql, SqlDialect from, SqlDialect to) =>
        SqlDialectConverter.Convert(sql.ReplaceLineEndings("\n"), from, to);

    [Test]
    public void Drops_RECURSIVE_for_SQL_Server()
    {
        var result = Convert(PostgresCounter, SqlDialect.PostgreSql, SqlDialect.SqlServer);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(SqlServerCounter));
            Assert.That(result.Converted, Is.EqualTo(new[] { "WITH RECURSIVE → WITH" }));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [Test]
    public void Drops_RECURSIVE_and_adds_the_column_list_for_Oracle()
    {
        var result = Convert(PostgresCounter, SqlDialect.PostgreSql, SqlDialect.Oracle);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(
                "WITH a (n) AS (SELECT 1 AS n FROM DUAL UNION ALL SELECT n + 1 FROM a WHERE n < 5) SELECT n FROM a"));
            Assert.That(result.Converted, Is.EqualTo(new[] { "WITH RECURSIVE → WITH", OracleColumnList, DualAdded }));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [Test]
    public void Oracle_gets_the_column_list_from_plain_names_and_aliases()
    {
        var result = Convert(
            "WITH RECURSIVE tree AS (SELECT e.id, parent_id, 0 AS depth FROM employees e WHERE e.parent_id IS NULL "
            + "UNION ALL SELECT c.id, c.parent_id, tree.depth + 1 FROM employees c JOIN tree ON c.parent_id = tree.id) SELECT id, depth FROM tree",
            SqlDialect.PostgreSql,
            SqlDialect.Oracle);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(
                "WITH tree (id, parent_id, depth) AS (SELECT e.id, parent_id, 0 AS depth FROM employees e WHERE e.parent_id IS NULL "
                + "UNION ALL SELECT c.id, c.parent_id, tree.depth + 1 FROM employees c JOIN tree ON c.parent_id = tree.id) SELECT id, depth FROM tree"));
            Assert.That(result.Converted, Is.EqualTo(new[]
            {
                "WITH RECURSIVE → WITH",
                "tree AS (…) → tree (id, parent_id, depth) AS (…): Oracle needs the column list on a recursive CTE",
            }));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [Test]
    public void Oracle_without_plain_names_keeps_the_CTE_and_says_it_needs_the_column_list()
    {
        var result = Convert(
            "WITH RECURSIVE a AS (SELECT 1 UNION ALL SELECT n + 1 FROM a WHERE n < 5) SELECT * FROM a",
            SqlDialect.PostgreSql,
            SqlDialect.Oracle);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo("WITH a AS (SELECT 1 FROM DUAL UNION ALL SELECT n + 1 FROM a WHERE n < 5) SELECT * FROM a"));
            Assert.That(result.Converted, Is.EqualTo(new[] { "WITH RECURSIVE → WITH", DualAdded }));
            Assert.That(result.KeptAsWritten, Is.EqualTo(new[]
            {
                "a AS (…) is kept as written, but Oracle needs the column list on a recursive CTE, as in a (col1, col2) AS (…). Not every column of its first SELECT has a plain name.",
            }));
        });
    }

    [Test]
    public void Oracle_keeps_a_column_list_already_there()
    {
        var result = Convert(SqlServerCounter.Replace("WITH a AS", "WITH a (n) AS", StringComparison.Ordinal), SqlDialect.SqlServer, SqlDialect.Oracle);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(
                "WITH a (n) AS (SELECT 1 AS n FROM DUAL UNION ALL SELECT n + 1 FROM a WHERE n < 5) SELECT n FROM a"));
            Assert.That(result.Converted, Is.EqualTo(new[] { DualAdded }));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [TestCase(SqlDialect.PostgreSql)]
    [TestCase(SqlDialect.MySql)]
    [TestCase(SqlDialect.MariaDb)]
    [TestCase(SqlDialect.Sqlite)]
    public void Adds_RECURSIVE_from_SQL_Server(SqlDialect to)
    {
        var result = Convert(SqlServerCounter, SqlDialect.SqlServer, to);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(PostgresCounter));
            Assert.That(result.Converted, Is.EqualTo(new[] { "WITH → WITH RECURSIVE" }));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [Test]
    public void Adds_RECURSIVE_and_the_column_list_for_Redshift()
    {
        // #182: Redshift needs both.
        var fromSqlServer = Convert(SqlServerCounter, SqlDialect.SqlServer, SqlDialect.Redshift);
        var fromPostgres = Convert(PostgresCounter, SqlDialect.PostgreSql, SqlDialect.Redshift);
        var withoutNames = Convert(
            "WITH RECURSIVE a AS (SELECT 1 UNION ALL SELECT n + 1 FROM a WHERE n < 5) SELECT * FROM a",
            SqlDialect.PostgreSql,
            SqlDialect.Redshift);
        const string Expected = "WITH RECURSIVE a (n) AS (SELECT 1 AS n UNION ALL SELECT n + 1 FROM a WHERE n < 5) SELECT n FROM a";
        const string ColumnList = "a AS (…) → a (n) AS (…): Redshift needs the column list on a recursive CTE";

        Assert.Multiple(() =>
        {
            Assert.That(fromSqlServer.Sql, Is.EqualTo(Expected));
            Assert.That(fromSqlServer.Converted, Is.EqualTo(new[] { "WITH → WITH RECURSIVE", ColumnList }));
            Assert.That(fromPostgres.Sql, Is.EqualTo(Expected));
            Assert.That(fromPostgres.Converted, Is.EqualTo(new[] { ColumnList }));
            Assert.That(withoutNames.KeptAsWritten.Single(), Does.StartWith("a AS (…) is kept as written, but Redshift needs the column list on a recursive CTE"));
            Assert.That(Convert(Expected, SqlDialect.Redshift, SqlDialect.SqlServer).Sql, Is.EqualTo(SqlServerCounter.Replace("WITH a AS", "WITH a (n) AS", StringComparison.Ordinal)));
        });
    }

    [Test]
    public void Adds_RECURSIVE_from_Oracle()
    {
        var result = Convert(
            "WITH a (n) AS (SELECT 1 FROM DUAL UNION ALL SELECT n + 1 FROM a WHERE n < 5) SELECT n FROM a",
            SqlDialect.Oracle,
            SqlDialect.PostgreSql);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo("WITH RECURSIVE a (n) AS (SELECT 1 UNION ALL SELECT n + 1 FROM a WHERE n < 5) SELECT n FROM a"));
            Assert.That(result.Converted, Is.EqualTo(new[] { "WITH → WITH RECURSIVE", "FROM DUAL dropped" }));
        });
    }

    [Test]
    public void Snowflake_is_left_as_written_either_way()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Convert(SqlServerCounter, SqlDialect.SqlServer, SqlDialect.Snowflake).Sql, Is.EqualTo(SqlServerCounter));
            Assert.That(Convert(PostgresCounter, SqlDialect.PostgreSql, SqlDialect.Snowflake).Sql, Is.EqualTo(PostgresCounter));
        });
    }

    [TestCase("WITH b AS (SELECT 5 AS n) SELECT n FROM b", SqlDialect.SqlServer, SqlDialect.PostgreSql, TestName = "SQL Server to PostgreSQL")]
    [TestCase("WITH b AS (SELECT 5 AS n) SELECT n FROM b", SqlDialect.PostgreSql, SqlDialect.SqlServer, TestName = "PostgreSQL to SQL Server")]
    [TestCase("WITH recursive AS (SELECT 5 AS n) SELECT n FROM recursive", SqlDialect.PostgreSql, SqlDialect.SqlServer, TestName = "A CTE named recursive")]
    public void Leaves_a_CTE_that_isnt_recursive_alone(string sql, SqlDialect from, SqlDialect to)
    {
        var result = Convert(sql, from, to);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(sql));
            Assert.That(result.Converted, Is.Empty);
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [Test]
    public void Adds_RECURSIVE_once_when_only_the_second_CTE_is_recursive()
    {
        var result = Convert(
            "WITH b AS (SELECT 5 AS top_n), a AS (SELECT 1 AS n UNION ALL SELECT n + 1 FROM a JOIN b ON n < b.top_n) SELECT n FROM a",
            SqlDialect.SqlServer,
            SqlDialect.PostgreSql);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(
                "WITH RECURSIVE b AS (SELECT 5 AS top_n), a AS (SELECT 1 AS n UNION ALL SELECT n + 1 FROM a JOIN b ON n < b.top_n) SELECT n FROM a"));
            Assert.That(result.Converted, Is.EqualTo(new[] { "WITH → WITH RECURSIVE" }));
        });
    }

    [Test]
    public void Oracle_gets_the_column_list_on_only_the_recursive_CTE()
    {
        var result = Convert(
            "WITH RECURSIVE b AS (SELECT 5 AS top_n), a AS (SELECT 1 AS n UNION ALL SELECT n + 1 FROM a JOIN b ON n < b.top_n) SELECT n FROM a",
            SqlDialect.PostgreSql,
            SqlDialect.Oracle);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(
                "WITH b AS (SELECT 5 AS top_n FROM DUAL), a (n) AS (SELECT 1 AS n FROM DUAL UNION ALL SELECT n + 1 FROM a JOIN b ON n < b.top_n) SELECT n FROM a"));
            Assert.That(result.Converted, Is.EqualTo(new[] { "WITH RECURSIVE → WITH", OracleColumnList, DualAdded }));
            Assert.That(result.KeptAsWritten, Is.Empty);
        });
    }

    [TestCase("WITH /* walk */ RECURSIVE a AS", "WITH /* walk */ a AS", TestName = "A comment before RECURSIVE")]
    [TestCase("WITH RECURSIVE /* walk */ a AS", "WITH /* walk */ a AS", TestName = "A comment after RECURSIVE")]
    [TestCase("WITH RECURSIVE\n  a AS", "WITH\n  a AS", TestName = "RECURSIVE at the end of a line")]
    public void Keeps_comments_and_layout_around_RECURSIVE(string written, string expected)
    {
        var tail = " (SELECT 1 AS n UNION ALL SELECT n + 1 FROM a WHERE n < 5) SELECT n FROM a";

        var result = Convert(written + tail, SqlDialect.PostgreSql, SqlDialect.SqlServer);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo(expected + tail));
            Assert.That(result.Converted, Is.EqualTo(new[] { "WITH RECURSIVE → WITH" }));
        });
    }
}
