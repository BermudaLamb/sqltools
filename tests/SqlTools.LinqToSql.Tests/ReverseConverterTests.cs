using NUnit.Framework;
using SqlTools.Breakdowns.SqlServer;
using SqlTools.Builders.LinqToSql;
using SqlTools.Converters.LinqToSql;
using PostgreSqlBreakdown = SqlTools.Breakdowns.PostgreSql.QueryBreakdown;
using SnowflakeBreakdown = SqlTools.Breakdowns.Snowflake.QueryBreakdown;
using OracleBreakdown = SqlTools.Breakdowns.Oracle.QueryBreakdown;
using MariaDbBreakdown = SqlTools.Breakdowns.MariaDb.QueryBreakdown;
using MySqlBreakdown = SqlTools.Breakdowns.MySql.QueryBreakdown;
using SqliteBreakdown = SqlTools.Breakdowns.Sqlite.QueryBreakdown;
using BigQueryBreakdown = SqlTools.Breakdowns.BigQuery.QueryBreakdown;
using RedshiftBreakdown = SqlTools.Breakdowns.Redshift.QueryBreakdown;
using SapAseBreakdown = SqlTools.Breakdowns.SapAse.QueryBreakdown;
using SqlAnywhereBreakdown = SqlTools.Breakdowns.SqlAnywhere.QueryBreakdown;

namespace SqlTools.LinqToSql.Tests;

[TestFixture]
public class ReverseConverterTests
{
    #region SQL Server to LINQ Conversion Tests

    [Test]
    public void ToLinqQueryBreakdown_FromSqlServer_PreservesAllClauses()
    {
        // Arrange
        var sqlServerBreakdown = new QueryBreakdown();
        sqlServerBreakdown.SelectClause.Clause = "Id, Name, Email";
        sqlServerBreakdown.FromClause.Clause = "Users";
        sqlServerBreakdown.WhereClause.Clause = "IsActive = 1";
        sqlServerBreakdown.OrderByClause.Clause = "Name ASC";

        // Act
        var linqBreakdown = sqlServerBreakdown.ToLinqQueryBreakdown();

        // Assert
        Assert.That(linqBreakdown, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(linqBreakdown.SelectClause.Clause, Contains.Substring("Id"));
            Assert.That(linqBreakdown.FromClause.Clause, Is.EqualTo("Users"));
            Assert.That(linqBreakdown.WhereClause.Clause, Is.EqualTo("IsActive = 1"));
            Assert.That(linqBreakdown.OrderByClause.Clause, Is.EqualTo("Name ASC"));
        });
    }

    [Test]
    public void ToLinqQueryBreakdown_FromSqlServer_WithGroupBy_PreservesGroupByAndHaving()
    {
        // Arrange
        var sqlServerBreakdown = new QueryBreakdown();
        sqlServerBreakdown.SelectClause.Clause = "Department, COUNT(*) as EmployeeCount";
        sqlServerBreakdown.FromClause.Clause = "Employees";
        sqlServerBreakdown.GroupByClause.Clause = "Department";
        sqlServerBreakdown.HavingClause.Clause = "COUNT(*) > 5";

        // Act
        var linqBreakdown = sqlServerBreakdown.ToLinqQueryBreakdown();

        Assert.Multiple(() =>
        {
            // Assert
            Assert.That(linqBreakdown.GroupByClause.Clause, Is.EqualTo("Department"));
            Assert.That(linqBreakdown.HavingClause.Clause, Is.EqualTo("COUNT(*) > 5"));
        });
    }

    [Test]
    public void ToLinqQueryBreakdown_FromSqlServer_WithNullInput_ThrowsArgumentNullException()
    {
        // Arrange
        QueryBreakdown? sqlServerBreakdown = null;

        // Act & Assert
#pragma warning disable CS8604 // Possible null reference argument.
        Assert.Throws<ArgumentNullException>(() => sqlServerBreakdown.ToLinqQueryBreakdown());
#pragma warning restore CS8604 // Possible null reference argument.
    }

    #endregion

    #region PostgreSQL to LINQ Conversion Tests

    [Test]
    public void ToLinqQueryBreakdown_FromPostgreSQL_PreservesAllClauses()
    {
        // Arrange
        var pgBreakdown = new PostgreSqlBreakdown();
        pgBreakdown.SelectClause.Clause = "user_id, user_name";
        pgBreakdown.FromClause.Clause = "users";
        pgBreakdown.WhereClause.Clause = "is_active = true";

        // Act
        var linqBreakdown = pgBreakdown.ToLinqQueryBreakdown();

        // Assert
        Assert.That(linqBreakdown, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(linqBreakdown.SelectClause.Clause, Contains.Substring("user_id"));
            Assert.That(linqBreakdown.FromClause.Clause, Is.EqualTo("users"));
            Assert.That(linqBreakdown.WhereClause.Clause, Is.EqualTo("is_active = true"));
        });
    }

    [Test]
    public void ToLinqQueryBreakdown_FromPostgreSQL_WithNullInput_ThrowsArgumentNullException()
    {
        // Arrange
        PostgreSqlBreakdown? pgBreakdown = null;

        // Act & Assert
#pragma warning disable CS8604 // Possible null reference argument.
        Assert.Throws<ArgumentNullException>(() => pgBreakdown.ToLinqQueryBreakdown());
#pragma warning restore CS8604 // Possible null reference argument.
    }

    #endregion

    #region Snowflake to LINQ Conversion Tests

    [Test]
    public void ToLinqQueryBreakdown_FromSnowflake_PreservesAllClauses()
    {
        // Arrange
        var sfBreakdown = new SnowflakeBreakdown();
        sfBreakdown.SelectClause.Clause = "USER_ID, USER_NAME";
        sfBreakdown.FromClause.Clause = "USERS";
        sfBreakdown.WhereClause.Clause = "IS_ACTIVE = TRUE";

        // Act
        var linqBreakdown = sfBreakdown.ToLinqQueryBreakdown();

        // Assert
        Assert.That(linqBreakdown, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(linqBreakdown.SelectClause.Clause, Contains.Substring("USER_ID"));
            Assert.That(linqBreakdown.FromClause.Clause, Is.EqualTo("USERS"));
            Assert.That(linqBreakdown.WhereClause.Clause, Is.EqualTo("IS_ACTIVE = TRUE"));
        });
    }

    [Test]
    public void ToLinqQueryBreakdown_FromSnowflake_WithNullInput_ThrowsArgumentNullException()
    {
        // Arrange
        SnowflakeBreakdown? sfBreakdown = null;

        // Act & Assert
#pragma warning disable CS8604 // Possible null reference argument.
        Assert.Throws<ArgumentNullException>(() => sfBreakdown.ToLinqQueryBreakdown());
#pragma warning restore CS8604 // Possible null reference argument.
    }

    #endregion

    #region Dialect-to-Dialect Conversion Tests

    [Test]
    public void ConvertToDialect_SqlServerToPostgreSQL_ReturnsPostgreSQLBreakdown()
    {
        // Arrange
        var sqlServerBreakdown = new QueryBreakdown();
        sqlServerBreakdown.SelectClause.Clause = "Id, Name";
        sqlServerBreakdown.FromClause.Clause = "Users";

        // Act
        var result = sqlServerBreakdown.ConvertToDialect("postgresql");

        // Assert
        Assert.That(result, Is.TypeOf<PostgreSqlBreakdown>());
    }

    [Test]
    public void ConvertToDialect_SqlServerToSnowflake_ReturnsSnowflakeBreakdown()
    {
        // Arrange
        var sqlServerBreakdown = new QueryBreakdown();
        sqlServerBreakdown.SelectClause.Clause = "Id, Name";
        sqlServerBreakdown.FromClause.Clause = "Users";

        // Act
        var result = sqlServerBreakdown.ConvertToDialect("snowflake");

        // Assert
        Assert.That(result, Is.TypeOf<SnowflakeBreakdown>());
    }

    [Test]
    public void ConvertToDialect_SqlServerToLINQ_ReturnsLinqQueryBreakdown()
    {
        // Arrange
        var sqlServerBreakdown = new QueryBreakdown();
        sqlServerBreakdown.SelectClause.Clause = "Id, Name";
        sqlServerBreakdown.FromClause.Clause = "Users";

        // Act
        var result = sqlServerBreakdown.ConvertToDialect("linq");

        // Assert
        Assert.That(result, Is.TypeOf<SqlTools.Breakdowns.LinqToSql.LinqQueryBreakdown>());
    }

    [Test]
    public void ConvertToDialect_SqlServerToSqlServer_ReturnsSameSqlServerBreakdown()
    {
        // Arrange
        var sqlServerBreakdown = new QueryBreakdown();
        sqlServerBreakdown.SelectClause.Clause = "Id, Name";
        sqlServerBreakdown.FromClause.Clause = "Users";

        // Act
        var result = sqlServerBreakdown.ConvertToDialect("sqlserver");

        // Assert
        Assert.That(result, Is.SameAs(sqlServerBreakdown));
    }

    [Test]
    public void ConvertToDialect_PostgresToSqlServer_ReturnsSqlServerBreakdown()
    {
        // Arrange
        var pgBreakdown = new PostgreSqlBreakdown();
        pgBreakdown.SelectClause.Clause = "id, name";
        pgBreakdown.FromClause.Clause = "users";

        // Act
        var result = pgBreakdown.ConvertToDialect("sqlserver");

        // Assert
        Assert.That(result, Is.TypeOf<QueryBreakdown>());
    }

    [Test]
    public void ConvertToDialect_SnowflakeToPostgreSQL_ReturnsPostgresBreakdown()
    {
        // Arrange
        var sfBreakdown = new SnowflakeBreakdown();
        sfBreakdown.SelectClause.Clause = "ID, NAME";
        sfBreakdown.FromClause.Clause = "USERS";

        // Act
        var result = sfBreakdown.ConvertToDialect("postgres");

        // Assert
        Assert.That(result, Is.TypeOf<PostgreSqlBreakdown>());
    }

    [Test]
    public void ConvertToDialect_WithUnknownDialect_ThrowsArgumentException()
    {
        // Arrange
        var sqlServerBreakdown = new QueryBreakdown();
        sqlServerBreakdown.SelectClause.Clause = "Id";
        sqlServerBreakdown.FromClause.Clause = "Users";

        // Act & Assert
        Assert.Throws<ArgumentException>(() => sqlServerBreakdown.ConvertToDialect("unknown"));
    }

    [Test]
    public void ConvertToDialect_IsCaseInsensitive()
    {
        // Arrange
        var sqlServerBreakdown = new QueryBreakdown();
        sqlServerBreakdown.SelectClause.Clause = "Id";
        sqlServerBreakdown.FromClause.Clause = "Users";

        // Act
        var result1 = sqlServerBreakdown.ConvertToDialect("PostgreSQL");
        var result2 = sqlServerBreakdown.ConvertToDialect("POSTGRESQL");
        var result3 = sqlServerBreakdown.ConvertToDialect("postgresql");

        Assert.Multiple(() =>
        {
            // Assert
            Assert.That(result1, Is.TypeOf<PostgreSqlBreakdown>());
            Assert.That(result2, Is.TypeOf<PostgreSqlBreakdown>());
            Assert.That(result3, Is.TypeOf<PostgreSqlBreakdown>());
        });
    }

    #endregion

    #region Round-Trip Conversion Tests

    [Test]
    public void RoundTrip_SqlServer_ToLinq_ToPostgres_ToLinq_ToSqlServer_PreservesData()
    {
        // Arrange
        var original = LinqQueryBreakdownBuilder
            .Create()
            .SelectColumns("Id", "Name")
            .FromTable("Users")
            .Where("IsActive = true")
            .OrderByAscending("Name")
            .Build();

        // Act - Convert: LINQ -> SqlServer -> LINQ -> PostgreSQL -> LINQ -> SqlServer
        var toSqlServer = original.ConvertToSqlServerBreakdown() as QueryBreakdown;
        var backToLinq = toSqlServer!.ToLinqQueryBreakdown();
        var toPostgres = backToLinq.ConvertToPostgreSqlBreakdown() as PostgreSqlBreakdown;
        var backToLinq2 = toPostgres!.ToLinqQueryBreakdown();
        var finalToSqlServer = backToLinq2.ConvertToSqlServerBreakdown();

        Assert.Multiple(() =>
        {
            // Assert - Check that clauses are preserved
            Assert.That(backToLinq.SelectClause.Clause, Contains.Substring("Id"));
            Assert.That(backToLinq.FromClause.Clause, Is.EqualTo("Users"));
            Assert.That(backToLinq.WhereClause.Clause, Is.EqualTo("IsActive = true"));
        });
    }

    #endregion

    #region Null Handling Tests

    [Test]
    public void ToLinqQueryBreakdown_WithNullPostgreSQL_ThrowsArgumentNullException()
    {
        // Arrange
        PostgreSqlBreakdown? pgBreakdown = null;

        // Act & Assert
#pragma warning disable CS8604 // Possible null reference argument.
        Assert.Throws<ArgumentNullException>(() => pgBreakdown.ToLinqQueryBreakdown());
#pragma warning restore CS8604 // Possible null reference argument.
    }

    [Test]
    public void ConvertToDialect_WithNullBreakdown_ThrowsArgumentNullException()
    {
        // Arrange
        QueryBreakdown? sqlServerBreakdown = null;

        // Act & Assert
#pragma warning disable CS8604 // Possible null reference argument.
        Assert.Throws<ArgumentNullException>(() => sqlServerBreakdown.ConvertToDialect("postgresql"));
#pragma warning restore CS8604 // Possible null reference argument.
    }

    #endregion

    #region Alternative Dialect Names Tests

    [Test]
    public void ConvertToDialect_AcceptsAlternativeDialectNames()
    {
        // Arrange
        var sqlServerBreakdown = new QueryBreakdown();
        sqlServerBreakdown.SelectClause.Clause = "Id";
        sqlServerBreakdown.FromClause.Clause = "Users";

        // Act
        var resultPostgres1 = sqlServerBreakdown.ConvertToDialect("postgres");
        var resultPostgres2 = sqlServerBreakdown.ConvertToDialect("postgresql");
        var resultSqlServer1 = sqlServerBreakdown.ConvertToDialect("sqlserver");
        var resultSqlServer2 = sqlServerBreakdown.ConvertToDialect("sql_server");

        Assert.Multiple(() =>
        {
            // Assert
            Assert.That(resultPostgres1, Is.TypeOf<PostgreSqlBreakdown>());
            Assert.That(resultPostgres2, Is.TypeOf<PostgreSqlBreakdown>());
            Assert.That(resultSqlServer1, Is.SameAs(sqlServerBreakdown));
            Assert.That(resultSqlServer2, Is.SameAs(sqlServerBreakdown));
        });
    }

    #endregion

    #region Oracle Conversion Tests (#170)

    private const string OracleSql = "SELECT id, name FROM employees WHERE dept_id = :dept ORDER BY name OFFSET 10 ROWS FETCH NEXT 5 ROWS ONLY";

    [Test]
    public void ToLinqQueryBreakdown_FromOracle_PreservesAllClausesAndPaging()
    {
        var oracle = OracleBreakdown.Parse(OracleSql);

        var linq = oracle.ToLinqQueryBreakdown();

        Assert.Multiple(() =>
        {
            Assert.That(linq.SelectClause.Clause, Contains.Substring("name"));
            Assert.That(linq.FromClause.Clause, Is.EqualTo("employees"));
            Assert.That(linq.WhereClause.Clause, Is.EqualTo("dept_id = :dept"));
            Assert.That(linq.OrderByClause.Clause, Is.EqualTo("name"));
            Assert.That(linq.OffsetClause.Clause, Is.EqualTo("10"));
            Assert.That(linq.FetchClause.Clause, Is.EqualTo("5"));
        });
    }

    [Test]
    public void ToLinqQueryBreakdown_FromOracle_WithNullInput_ThrowsArgumentNullException()
    {
        OracleBreakdown? oracle = null;

#pragma warning disable CS8604 // Possible null reference argument.
        Assert.Throws<ArgumentNullException>(() => oracle.ToLinqQueryBreakdown());
#pragma warning restore CS8604 // Possible null reference argument.
    }

    [Test]
    public void ConvertToDialect_OracleToSqlServer_KeepsItsParametersTextAndPaging()
    {
        var oracle = OracleBreakdown.Parse(OracleSql);

        var result = oracle.ConvertToDialect("sqlserver");

        Assert.That(result, Is.TypeOf<QueryBreakdown>());
        var sqlServer = (QueryBreakdown)result;
        Assert.Multiple(() =>
        {
            Assert.That(sqlServer.WhereClause.Clause, Is.EqualTo("dept_id = :dept"));
            Assert.That(sqlServer.OffsetClause.Clause, Is.EqualTo("10"));
            Assert.That(sqlServer.FetchClause.Clause, Is.EqualTo("5"));
        });
    }

    [Test]
    public void ConvertToDialect_FromOracle_ReachesEveryDialect()
    {
        var oracle = OracleBreakdown.Parse(OracleSql);

        Assert.Multiple(() =>
        {
            Assert.That(oracle.ConvertToDialect("postgres"), Is.TypeOf<PostgreSqlBreakdown>());
            Assert.That(oracle.ConvertToDialect("snowflake"), Is.TypeOf<SnowflakeBreakdown>());
            Assert.That(oracle.ConvertToDialect("linq"), Is.TypeOf<SqlTools.Breakdowns.LinqToSql.LinqQueryBreakdown>());
            Assert.That(oracle.ConvertToDialect("Oracle"), Is.SameAs(oracle));
        });
        Assert.Throws<ArgumentException>(() => oracle.ConvertToDialect("unknown"));
    }

    [Test]
    public void ConvertToDialect_ToOracle_FromEveryDialect()
    {
        var sqlServer = new QueryBreakdown("Id, Name", "Users", "IsActive = 1");
        sqlServer.OffsetClause.Clause = "20";
        sqlServer.FetchClause.Clause = "10";
        var postgres = new PostgreSqlBreakdown();
        postgres.SelectClause.Clause = "id";
        postgres.FromClause.Clause = "users";
        var snowflake = new SnowflakeBreakdown();
        snowflake.SelectClause.Clause = "ID";
        snowflake.FromClause.Clause = "USERS";

        var fromSqlServer = sqlServer.ConvertToDialect("ORACLE");

        Assert.Multiple(() =>
        {
            Assert.That(fromSqlServer, Is.TypeOf<OracleBreakdown>());
            Assert.That(((OracleBreakdown)fromSqlServer).OffsetClause.Clause, Is.EqualTo("20"));
            Assert.That(((OracleBreakdown)fromSqlServer).FetchClause.Clause, Is.EqualTo("10"));
            Assert.That(postgres.ConvertToDialect("oracle"), Is.TypeOf<OracleBreakdown>());
            Assert.That(snowflake.ConvertToDialect("oracle"), Is.TypeOf<OracleBreakdown>());
        });
    }

    [Test]
    public void ConvertToDialect_WithNullOracleBreakdown_ThrowsArgumentNullException()
    {
        OracleBreakdown? oracle = null;

#pragma warning disable CS8604 // Possible null reference argument.
        Assert.Throws<ArgumentNullException>(() => oracle.ConvertToDialect("sqlserver"));
#pragma warning restore CS8604 // Possible null reference argument.
    }

    #endregion

    #region MySQL Conversion Tests (#178)

    private static MySqlBreakdown MySqlPage() =>
        MySqlBreakdown.Parse("SELECT id FROM employees WHERE dept_id = @dept ORDER BY name LIMIT 10, 5");

    [Test]
    public void ToLinqQueryBreakdown_FromMySql_PreservesAllClausesAndPaging()
    {
        var linq = MySqlPage().ToLinqQueryBreakdown();

        Assert.Multiple(() =>
        {
            Assert.That(linq.SelectClause.Clause, Is.EqualTo("id"));
            Assert.That(linq.FromClause.Clause, Is.EqualTo("employees"));
            Assert.That(linq.WhereClause.Clause, Is.EqualTo("dept_id = @dept"));
            Assert.That(linq.OrderByClause.Clause, Is.EqualTo("name"));
            Assert.That(linq.OffsetClause.Clause, Is.EqualTo("10"));
            Assert.That(linq.FetchClause.Clause, Is.EqualTo("5"));
        });
    }

    [Test]
    public void ConvertToDialect_FromMySql_ReachesEveryDialect()
    {
        var mySql = MySqlPage();

        Assert.Multiple(() =>
        {
            Assert.That(mySql.ConvertToDialect("sqlserver"), Is.TypeOf<QueryBreakdown>());
            Assert.That(mySql.ConvertToDialect("postgres"), Is.TypeOf<PostgreSqlBreakdown>());
            Assert.That(mySql.ConvertToDialect("snowflake"), Is.TypeOf<SnowflakeBreakdown>());
            Assert.That(mySql.ConvertToDialect("oracle"), Is.TypeOf<OracleBreakdown>());
            Assert.That(mySql.ConvertToDialect("linq"), Is.TypeOf<SqlTools.Breakdowns.LinqToSql.LinqQueryBreakdown>());
            Assert.That(mySql.ConvertToDialect("MySql"), Is.SameAs(mySql));
        });
        Assert.Throws<ArgumentException>(() => mySql.ConvertToDialect("unknown"));
    }

    [Test]
    public void ConvertToDialect_ToMySql_FromEveryDialect()
    {
        var sqlServer = new QueryBreakdown("Id", "Users", "IsActive = 1");
        sqlServer.OffsetClause.Clause = "20";
        sqlServer.FetchClause.Clause = "10";

        var fromSqlServer = sqlServer.ConvertToDialect("MYSQL");

        Assert.That(fromSqlServer, Is.TypeOf<MySqlBreakdown>());
        Assert.Multiple(() =>
        {
            Assert.That(((MySqlBreakdown)fromSqlServer).GetSql(), Does.Contain("LIMIT 10 OFFSET 20"));
            Assert.That(PostgreSqlBreakdown.Parse("SELECT id FROM users").ConvertToDialect("mysql"), Is.TypeOf<MySqlBreakdown>());
            Assert.That(SnowflakeBreakdown.Parse("SELECT ID FROM USERS", false).ConvertToDialect("mysql"), Is.TypeOf<MySqlBreakdown>());
            Assert.That(OracleBreakdown.Parse(OracleSql).ConvertToDialect("mysql"), Is.TypeOf<MySqlBreakdown>());
        });
    }

    [Test]
    public void MySqlConversions_WithNull_ThrowArgumentNullException()
    {
        MySqlBreakdown mySql = null!;

        Assert.Throws<ArgumentNullException>(() => mySql.ToLinqQueryBreakdown());
        Assert.Throws<ArgumentNullException>(() => mySql.ConvertToDialect("sqlserver"));
    }

    #endregion

    #region MariaDB Conversion Tests (#179)

    [Test]
    public void ConvertToDialect_FromMariaDb_ReachesEveryDialect()
    {
        var mariaDb = MariaDbBreakdown.Parse("SELECT id FROM employees WHERE dept_id = @dept ORDER BY name OFFSET 10 ROWS FETCH NEXT 5 ROWS ONLY");
        var linq = mariaDb.ToLinqQueryBreakdown();

        Assert.Multiple(() =>
        {
            Assert.That(linq.WhereClause.Clause, Is.EqualTo("dept_id = @dept"));
            Assert.That(linq.OffsetClause.Clause, Is.EqualTo("10"));
            Assert.That(linq.FetchClause.Clause, Is.EqualTo("5"));
            Assert.That(mariaDb.ConvertToDialect("sqlserver"), Is.TypeOf<QueryBreakdown>());
            Assert.That(mariaDb.ConvertToDialect("postgres"), Is.TypeOf<PostgreSqlBreakdown>());
            Assert.That(mariaDb.ConvertToDialect("snowflake"), Is.TypeOf<SnowflakeBreakdown>());
            Assert.That(mariaDb.ConvertToDialect("oracle"), Is.TypeOf<OracleBreakdown>());
            Assert.That(mariaDb.ConvertToDialect("mysql"), Is.TypeOf<MySqlBreakdown>());
            Assert.That(mariaDb.ConvertToDialect("sqlite"), Is.TypeOf<SqliteBreakdown>());
            Assert.That(mariaDb.ConvertToDialect("linq"), Is.TypeOf<SqlTools.Breakdowns.LinqToSql.LinqQueryBreakdown>());
            Assert.That(mariaDb.ConvertToDialect("MariaDB"), Is.SameAs(mariaDb));
        });
        Assert.Throws<ArgumentException>(() => mariaDb.ConvertToDialect("unknown"));
    }

    [Test]
    public void ConvertToDialect_FromMariaDb_KeepsItsSetOperations()
    {
        var mariaDb = MariaDbBreakdown.Parse("SELECT id FROM a WHERE id > 1 UNION ALL SELECT id FROM b ORDER BY id");

        var sql = ((PostgreSqlBreakdown)mariaDb.ConvertToDialect("postgresql")).GetSql();

        Assert.Multiple(() =>
        {
            Assert.That(SqlOnOneLine(sql), Is.EqualTo("SELECT id FROM a WHERE id > 1 UNION ALL SELECT id FROM b ORDER BY id"));
            Assert.That(mariaDb.SetOperationClause.Clause, Is.EqualTo("UNION ALL SELECT id FROM b"));
        });
    }

    private static string SqlOnOneLine(string sql) => string.Join(' ', sql.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    [Test]
    public void ConvertToDialect_ToMariaDb_FromEveryDialect()
    {
        Assert.Multiple(() =>
        {
            Assert.That(new QueryBreakdown("Id", "Users").ConvertToDialect("MARIADB"), Is.TypeOf<MariaDbBreakdown>());
            Assert.That(PostgreSqlBreakdown.Parse("SELECT id FROM users").ConvertToDialect("mariadb"), Is.TypeOf<MariaDbBreakdown>());
            Assert.That(SnowflakeBreakdown.Parse("SELECT ID FROM USERS", false).ConvertToDialect("mariadb"), Is.TypeOf<MariaDbBreakdown>());
            Assert.That(OracleBreakdown.Parse(OracleSql).ConvertToDialect("mariadb"), Is.TypeOf<MariaDbBreakdown>());
            Assert.That(MySqlPage().ConvertToDialect("mariadb"), Is.TypeOf<MariaDbBreakdown>());
            Assert.That(SqliteBreakdown.Parse("SELECT id FROM users").ConvertToDialect("mariadb"), Is.TypeOf<MariaDbBreakdown>());
        });
    }

    [Test]
    public void MariaDbConversions_WithNull_ThrowArgumentNullException()
    {
        MariaDbBreakdown mariaDb = null!;

        Assert.Throws<ArgumentNullException>(() => mariaDb.ToLinqQueryBreakdown());
        Assert.Throws<ArgumentNullException>(() => mariaDb.ConvertToDialect("sqlserver"));
    }

    #endregion

    #region SQLite Conversion Tests (#180)

    [Test]
    public void ConvertToDialect_FromSqlite_ReachesEveryDialect()
    {
        var sqlite = SqliteBreakdown.Parse("SELECT id FROM employees WHERE dept_id = @dept ORDER BY name LIMIT 10, 5");
        var linq = sqlite.ToLinqQueryBreakdown();

        Assert.Multiple(() =>
        {
            Assert.That(linq.WhereClause.Clause, Is.EqualTo("dept_id = @dept"));
            Assert.That(linq.OrderByClause.Clause, Is.EqualTo("name"));
            Assert.That(linq.OffsetClause.Clause, Is.EqualTo("10"));
            Assert.That(linq.FetchClause.Clause, Is.EqualTo("5"));
            Assert.That(sqlite.ConvertToDialect("sqlserver"), Is.TypeOf<QueryBreakdown>());
            Assert.That(sqlite.ConvertToDialect("postgres"), Is.TypeOf<PostgreSqlBreakdown>());
            Assert.That(sqlite.ConvertToDialect("snowflake"), Is.TypeOf<SnowflakeBreakdown>());
            Assert.That(sqlite.ConvertToDialect("oracle"), Is.TypeOf<OracleBreakdown>());
            Assert.That(sqlite.ConvertToDialect("mysql"), Is.TypeOf<MySqlBreakdown>());
            Assert.That(sqlite.ConvertToDialect("linq"), Is.TypeOf<SqlTools.Breakdowns.LinqToSql.LinqQueryBreakdown>());
            Assert.That(sqlite.ConvertToDialect("SQLITE"), Is.SameAs(sqlite));
        });
        Assert.Throws<ArgumentException>(() => sqlite.ConvertToDialect("unknown"));
    }

    [Test]
    public void ConvertToDialect_ToSqlite_FromEveryDialect()
    {
        var sqlServer = new QueryBreakdown("Id", "Users", "IsActive = 1");
        sqlServer.OffsetClause.Clause = "20";
        sqlServer.FetchClause.Clause = "10";

        var fromSqlServer = sqlServer.ConvertToDialect("SQLite");

        Assert.That(fromSqlServer, Is.TypeOf<SqliteBreakdown>());
        Assert.Multiple(() =>
        {
            Assert.That(((SqliteBreakdown)fromSqlServer).GetSql(), Does.Contain("LIMIT 10 OFFSET 20"));
            Assert.That(PostgreSqlBreakdown.Parse("SELECT id FROM users").ConvertToDialect("sqlite"), Is.TypeOf<SqliteBreakdown>());
            Assert.That(SnowflakeBreakdown.Parse("SELECT ID FROM USERS", false).ConvertToDialect("sqlite"), Is.TypeOf<SqliteBreakdown>());
            Assert.That(OracleBreakdown.Parse(OracleSql).ConvertToDialect("sqlite"), Is.TypeOf<SqliteBreakdown>());
            Assert.That(MySqlPage().ConvertToDialect("sqlite"), Is.TypeOf<SqliteBreakdown>());
        });
    }

    [Test]
    public void SqliteConversions_WithNull_ThrowArgumentNullException()
    {
        SqliteBreakdown sqlite = null!;

        Assert.Throws<ArgumentNullException>(() => sqlite.ToLinqQueryBreakdown());
        Assert.Throws<ArgumentNullException>(() => sqlite.ConvertToDialect("sqlserver"));
    }

    #endregion

    #region BigQuery Conversion Tests (#181)

    [Test]
    public void ConvertToDialect_FromBigQuery_ReachesEveryDialect()
    {
        var bigQuery = BigQueryBreakdown.Parse("SELECT id FROM employees WHERE dept_id = @dept ORDER BY name LIMIT 5 OFFSET 10");
        var linq = bigQuery.ToLinqQueryBreakdown();

        Assert.Multiple(() =>
        {
            Assert.That(linq.WhereClause.Clause, Is.EqualTo("dept_id = @dept"));
            Assert.That(linq.OrderByClause.Clause, Is.EqualTo("name"));
            Assert.That(linq.OffsetClause.Clause, Is.EqualTo("10"));
            Assert.That(linq.FetchClause.Clause, Is.EqualTo("5"));
            Assert.That(bigQuery.ConvertToDialect("sqlserver"), Is.TypeOf<QueryBreakdown>());
            Assert.That(bigQuery.ConvertToDialect("postgres"), Is.TypeOf<PostgreSqlBreakdown>());
            Assert.That(bigQuery.ConvertToDialect("snowflake"), Is.TypeOf<SnowflakeBreakdown>());
            Assert.That(bigQuery.ConvertToDialect("oracle"), Is.TypeOf<OracleBreakdown>());
            Assert.That(bigQuery.ConvertToDialect("mysql"), Is.TypeOf<MySqlBreakdown>());
            Assert.That(bigQuery.ConvertToDialect("mariadb"), Is.TypeOf<MariaDbBreakdown>());
            Assert.That(bigQuery.ConvertToDialect("sqlite"), Is.TypeOf<SqliteBreakdown>());
            Assert.That(bigQuery.ConvertToDialect("redshift"), Is.TypeOf<RedshiftBreakdown>());
            Assert.That(bigQuery.ConvertToDialect("linq"), Is.TypeOf<SqlTools.Breakdowns.LinqToSql.LinqQueryBreakdown>());
            Assert.That(bigQuery.ConvertToDialect("BigQuery"), Is.SameAs(bigQuery));
        });
        Assert.Throws<ArgumentException>(() => bigQuery.ConvertToDialect("unknown"));
    }

    [Test]
    public void ConvertToDialect_FromBigQuery_KeepsItsSetOperations()
    {
        var bigQuery = BigQueryBreakdown.Parse("SELECT id FROM a WHERE id > 1 UNION ALL SELECT id FROM b ORDER BY id");

        var sql = ((PostgreSqlBreakdown)bigQuery.ConvertToDialect("postgresql")).GetSql();

        Assert.Multiple(() =>
        {
            Assert.That(SqlOnOneLine(sql), Is.EqualTo("SELECT id FROM a WHERE id > 1 UNION ALL SELECT id FROM b ORDER BY id"));
            Assert.That(bigQuery.SetOperationClause.Clause, Is.EqualTo("UNION ALL SELECT id FROM b"));
        });
    }

    [Test]
    public void ConvertToDialect_ToBigQuery_FromEveryDialect()
    {
        var sqlServer = new QueryBreakdown("Id", "Users", "IsActive = 1");
        sqlServer.OffsetClause.Clause = "20";
        sqlServer.FetchClause.Clause = "10";

        var fromSqlServer = sqlServer.ConvertToDialect("BIGQUERY");

        Assert.That(fromSqlServer, Is.TypeOf<BigQueryBreakdown>());
        Assert.Multiple(() =>
        {
            Assert.That(((BigQueryBreakdown)fromSqlServer).GetSql(), Does.Contain("LIMIT 10 OFFSET 20"));
            Assert.That(PostgreSqlBreakdown.Parse("SELECT id FROM users").ConvertToDialect("bigquery"), Is.TypeOf<BigQueryBreakdown>());
            Assert.That(SnowflakeBreakdown.Parse("SELECT ID FROM USERS", false).ConvertToDialect("bigquery"), Is.TypeOf<BigQueryBreakdown>());
            Assert.That(OracleBreakdown.Parse(OracleSql).ConvertToDialect("bigquery"), Is.TypeOf<BigQueryBreakdown>());
            Assert.That(MySqlPage().ConvertToDialect("bigquery"), Is.TypeOf<BigQueryBreakdown>());
            Assert.That(SqliteBreakdown.Parse("SELECT id FROM users").ConvertToDialect("bigquery"), Is.TypeOf<BigQueryBreakdown>());
            Assert.That(RedshiftBreakdown.Parse("SELECT id FROM users").ConvertToDialect("bigquery"), Is.TypeOf<BigQueryBreakdown>());
        });
    }

    [Test]
    public void BigQueryConversions_WithNull_ThrowArgumentNullException()
    {
        BigQueryBreakdown bigQuery = null!;

        Assert.Throws<ArgumentNullException>(() => bigQuery.ToLinqQueryBreakdown());
        Assert.Throws<ArgumentNullException>(() => bigQuery.ConvertToDialect("sqlserver"));
    }

    #endregion

    #region Redshift Conversion Tests (#182)

    [Test]
    public void ConvertToDialect_FromRedshift_ReachesEveryDialect()
    {
        var redshift = RedshiftBreakdown.Parse("SELECT TOP 5 id FROM employees WHERE dept_id = $1 ORDER BY name");
        var linq = redshift.ToLinqQueryBreakdown();

        Assert.Multiple(() =>
        {
            Assert.That(linq.WhereClause.Clause, Is.EqualTo("dept_id = $1"));
            Assert.That(linq.OrderByClause.Clause, Is.EqualTo("name"));
            Assert.That(linq.FetchClause.Clause, Is.EqualTo("5"));
            Assert.That(redshift.ConvertToDialect("sqlserver"), Is.TypeOf<QueryBreakdown>());
            Assert.That(redshift.ConvertToDialect("postgres"), Is.TypeOf<PostgreSqlBreakdown>());
            Assert.That(redshift.ConvertToDialect("snowflake"), Is.TypeOf<SnowflakeBreakdown>());
            Assert.That(redshift.ConvertToDialect("oracle"), Is.TypeOf<OracleBreakdown>());
            Assert.That(redshift.ConvertToDialect("mysql"), Is.TypeOf<MySqlBreakdown>());
            Assert.That(redshift.ConvertToDialect("mariadb"), Is.TypeOf<MariaDbBreakdown>());
            Assert.That(redshift.ConvertToDialect("sqlite"), Is.TypeOf<SqliteBreakdown>());
            Assert.That(redshift.ConvertToDialect("bigquery"), Is.TypeOf<BigQueryBreakdown>());
            Assert.That(redshift.ConvertToDialect("linq"), Is.TypeOf<SqlTools.Breakdowns.LinqToSql.LinqQueryBreakdown>());
            Assert.That(redshift.ConvertToDialect("Redshift"), Is.SameAs(redshift));
            Assert.That(SqlOnOneLine(((PostgreSqlBreakdown)redshift.ConvertToDialect("postgresql")).GetSql()),
                Is.EqualTo("SELECT id FROM employees WHERE dept_id = $1 ORDER BY name LIMIT 5"));
        });
        Assert.Throws<ArgumentException>(() => redshift.ConvertToDialect("unknown"));
    }

    [Test]
    public void ConvertToDialect_FromRedshift_KeepsItsSetOperations()
    {
        var redshift = RedshiftBreakdown.Parse("SELECT id FROM a WHERE id > 1 UNION ALL SELECT id FROM b ORDER BY id");

        var sql = ((QueryBreakdown)redshift.ConvertToDialect("sqlserver")).GetSql();

        Assert.That(SqlOnOneLine(sql), Is.EqualTo("SELECT id FROM a WHERE id > 1 UNION ALL SELECT id FROM b ORDER BY id"));
    }

    [Test]
    public void ConvertToDialect_ToRedshift_FromEveryDialect()
    {
        var sqlServer = new QueryBreakdown("Id", "Users", "IsActive = 1");
        sqlServer.OffsetClause.Clause = "20";
        sqlServer.FetchClause.Clause = "10";

        var fromSqlServer = sqlServer.ConvertToDialect("REDSHIFT");

        Assert.That(fromSqlServer, Is.TypeOf<RedshiftBreakdown>());
        Assert.Multiple(() =>
        {
            Assert.That(((RedshiftBreakdown)fromSqlServer).GetSql(), Does.Contain("LIMIT 10 OFFSET 20"));
            Assert.That(((RedshiftBreakdown)fromSqlServer).GetSql(), Does.Not.Contain("TOP"));
            Assert.That(PostgreSqlBreakdown.Parse("SELECT id FROM users").ConvertToDialect("redshift"), Is.TypeOf<RedshiftBreakdown>());
            Assert.That(SnowflakeBreakdown.Parse("SELECT ID FROM USERS", false).ConvertToDialect("redshift"), Is.TypeOf<RedshiftBreakdown>());
            Assert.That(OracleBreakdown.Parse(OracleSql).ConvertToDialect("redshift"), Is.TypeOf<RedshiftBreakdown>());
            Assert.That(MySqlPage().ConvertToDialect("redshift"), Is.TypeOf<RedshiftBreakdown>());
            Assert.That(SqliteBreakdown.Parse("SELECT id FROM users").ConvertToDialect("redshift"), Is.TypeOf<RedshiftBreakdown>());
            Assert.That(BigQueryBreakdown.Parse("SELECT id FROM users").ConvertToDialect("redshift"), Is.TypeOf<RedshiftBreakdown>());
        });
    }

    [Test]
    public void RedshiftConversions_WithNull_ThrowArgumentNullException()
    {
        RedshiftBreakdown redshift = null!;

        Assert.Throws<ArgumentNullException>(() => redshift.ToLinqQueryBreakdown());
        Assert.Throws<ArgumentNullException>(() => redshift.ConvertToDialect("sqlserver"));
    }

    #endregion

    #region SAP ASE Conversion Tests (#183)

    [Test]
    public void ConvertToDialect_FromSapAse_ReachesEveryDialect()
    {
        var ase = SapAseBreakdown.Parse("SELECT TOP 5 id FROM employees WHERE dept_id = @dept ORDER BY name");
        var linq = ase.ToLinqQueryBreakdown();

        Assert.Multiple(() =>
        {
            Assert.That(linq.WhereClause.Clause, Is.EqualTo("dept_id = @dept"));
            Assert.That(linq.OrderByClause.Clause, Is.EqualTo("name"));
            Assert.That(linq.FetchClause.Clause, Is.EqualTo("5"));
            Assert.That(ase.ConvertToDialect("sqlserver"), Is.TypeOf<QueryBreakdown>());
            Assert.That(ase.ConvertToDialect("postgres"), Is.TypeOf<PostgreSqlBreakdown>());
            Assert.That(ase.ConvertToDialect("snowflake"), Is.TypeOf<SnowflakeBreakdown>());
            Assert.That(ase.ConvertToDialect("oracle"), Is.TypeOf<OracleBreakdown>());
            Assert.That(ase.ConvertToDialect("mysql"), Is.TypeOf<MySqlBreakdown>());
            Assert.That(ase.ConvertToDialect("mariadb"), Is.TypeOf<MariaDbBreakdown>());
            Assert.That(ase.ConvertToDialect("sqlite"), Is.TypeOf<SqliteBreakdown>());
            Assert.That(ase.ConvertToDialect("bigquery"), Is.TypeOf<BigQueryBreakdown>());
            Assert.That(ase.ConvertToDialect("redshift"), Is.TypeOf<RedshiftBreakdown>());
            Assert.That(ase.ConvertToDialect("linq"), Is.TypeOf<SqlTools.Breakdowns.LinqToSql.LinqQueryBreakdown>());
            Assert.That(ase.ConvertToDialect("SapAse"), Is.SameAs(ase));
            Assert.That(ase.ConvertToDialect("sybase"), Is.SameAs(ase));
            Assert.That(SqlOnOneLine(((PostgreSqlBreakdown)ase.ConvertToDialect("postgresql")).GetSql()),
                Is.EqualTo("SELECT id FROM employees WHERE dept_id = @dept ORDER BY name LIMIT 5"));
        });
        Assert.Throws<ArgumentException>(() => ase.ConvertToDialect("unknown"));
    }

    [Test]
    public void ConvertToDialect_FromSapAse_PagesWithAnOffset()
    {
        var ase = SapAseBreakdown.Parse("SELECT id FROM employees ORDER BY name ROWS LIMIT 10 OFFSET 20");

        var postgres = ((PostgreSqlBreakdown)ase.ConvertToDialect("postgresql")).GetSql();

        Assert.That(SqlOnOneLine(postgres), Is.EqualTo("SELECT id FROM employees ORDER BY name LIMIT 10 OFFSET 20"));
    }

    [Test]
    public void ConvertToDialect_ToSapAse_FromEveryDialect()
    {
        var sqlServer = new QueryBreakdown("Id", "Users", "IsActive = 1");
        sqlServer.OffsetClause.Clause = "20";
        sqlServer.FetchClause.Clause = "10";
        var first = new QueryBreakdown("Id", "Users");
        first.FetchClause.Clause = "10";

        var fromSqlServer = sqlServer.ConvertToDialect("SAPASE");

        Assert.That(fromSqlServer, Is.TypeOf<SapAseBreakdown>());
        Assert.Multiple(() =>
        {
            Assert.That(SqlOnOneLine(((SapAseBreakdown)fromSqlServer).GetSql()), Does.EndWith("ROWS LIMIT 10 OFFSET 20"));
            Assert.That(SqlOnOneLine(((SapAseBreakdown)first.ConvertToDialect("sap_ase")).GetSql()), Is.EqualTo("SELECT TOP 10 Id FROM Users"));
            Assert.That(PostgreSqlBreakdown.Parse("SELECT id FROM users").ConvertToDialect("sapase"), Is.TypeOf<SapAseBreakdown>());
            Assert.That(SnowflakeBreakdown.Parse("SELECT ID FROM USERS", false).ConvertToDialect("sapase"), Is.TypeOf<SapAseBreakdown>());
            Assert.That(OracleBreakdown.Parse(OracleSql).ConvertToDialect("sapase"), Is.TypeOf<SapAseBreakdown>());
            Assert.That(MySqlPage().ConvertToDialect("sapase"), Is.TypeOf<SapAseBreakdown>());
            Assert.That(SqliteBreakdown.Parse("SELECT id FROM users").ConvertToDialect("sapase"), Is.TypeOf<SapAseBreakdown>());
            Assert.That(BigQueryBreakdown.Parse("SELECT id FROM users").ConvertToDialect("sapase"), Is.TypeOf<SapAseBreakdown>());
            Assert.That(RedshiftBreakdown.Parse("SELECT id FROM users").ConvertToDialect("sapase"), Is.TypeOf<SapAseBreakdown>());
        });
    }

    [Test]
    public void SapAseConversions_WithNull_ThrowArgumentNullException()
    {
        SapAseBreakdown ase = null!;

        Assert.Throws<ArgumentNullException>(() => ase.ToLinqQueryBreakdown());
        Assert.Throws<ArgumentNullException>(() => ase.ConvertToDialect("sqlserver"));
    }

    #endregion

    #region SQL Anywhere Conversion Tests (#184)

    [Test]
    public void ConvertToDialect_FromSqlAnywhere_ReachesEveryDialect()
    {
        var sqlAnywhere = SqlAnywhereBreakdown.Parse("SELECT TOP 5 START AT 11 id FROM employees WHERE dept_id = :dept ORDER BY name");
        var linq = sqlAnywhere.ToLinqQueryBreakdown();

        Assert.Multiple(() =>
        {
            Assert.That(linq.WhereClause.Clause, Is.EqualTo("dept_id = :dept"));
            Assert.That(linq.OrderByClause.Clause, Is.EqualTo("name"));
            Assert.That(linq.FetchClause.Clause, Is.EqualTo("5"));
            Assert.That(linq.OffsetClause.Clause, Is.EqualTo("10"));
            Assert.That(sqlAnywhere.ConvertToDialect("sqlserver"), Is.TypeOf<QueryBreakdown>());
            Assert.That(sqlAnywhere.ConvertToDialect("postgres"), Is.TypeOf<PostgreSqlBreakdown>());
            Assert.That(sqlAnywhere.ConvertToDialect("snowflake"), Is.TypeOf<SnowflakeBreakdown>());
            Assert.That(sqlAnywhere.ConvertToDialect("oracle"), Is.TypeOf<OracleBreakdown>());
            Assert.That(sqlAnywhere.ConvertToDialect("mysql"), Is.TypeOf<MySqlBreakdown>());
            Assert.That(sqlAnywhere.ConvertToDialect("mariadb"), Is.TypeOf<MariaDbBreakdown>());
            Assert.That(sqlAnywhere.ConvertToDialect("sqlite"), Is.TypeOf<SqliteBreakdown>());
            Assert.That(sqlAnywhere.ConvertToDialect("bigquery"), Is.TypeOf<BigQueryBreakdown>());
            Assert.That(sqlAnywhere.ConvertToDialect("redshift"), Is.TypeOf<RedshiftBreakdown>());
            Assert.That(sqlAnywhere.ConvertToDialect("sybase"), Is.TypeOf<SapAseBreakdown>());
            Assert.That(sqlAnywhere.ConvertToDialect("linq"), Is.TypeOf<SqlTools.Breakdowns.LinqToSql.LinqQueryBreakdown>());
            Assert.That(sqlAnywhere.ConvertToDialect("SqlAnywhere"), Is.SameAs(sqlAnywhere));
            Assert.That(sqlAnywhere.ConvertToDialect("sql_anywhere"), Is.SameAs(sqlAnywhere));
            Assert.That(sqlAnywhere.ConvertToDialect("sqla"), Is.SameAs(sqlAnywhere));
            Assert.That(sqlAnywhere.ConvertToDialect("ASA"), Is.SameAs(sqlAnywhere));
            Assert.That(SqlOnOneLine(((PostgreSqlBreakdown)sqlAnywhere.ConvertToDialect("postgresql")).GetSql()),
                Is.EqualTo("SELECT id FROM employees WHERE dept_id = :dept ORDER BY name LIMIT 5 OFFSET 10"));
        });
        Assert.Throws<ArgumentException>(() => sqlAnywhere.ConvertToDialect("unknown"));
    }

    [Test]
    public void ConvertToDialect_ToSqlAnywhere_FromEveryDialect()
    {
        var sqlServer = new QueryBreakdown("Id", "Users", "IsActive = 1");
        sqlServer.OffsetClause.Clause = "20";
        sqlServer.FetchClause.Clause = "10";

        var fromSqlServer = sqlServer.ConvertToDialect("SQLANYWHERE");

        Assert.That(fromSqlServer, Is.TypeOf<SqlAnywhereBreakdown>());
        Assert.Multiple(() =>
        {
            Assert.That(SqlOnOneLine(((SqlAnywhereBreakdown)fromSqlServer).GetSql()), Is.EqualTo("SELECT TOP 10 START AT 21 Id FROM Users WHERE IsActive = 1"));
            Assert.That(PostgreSqlBreakdown.Parse("SELECT id FROM users").ConvertToDialect("sqlanywhere"), Is.TypeOf<SqlAnywhereBreakdown>());
            Assert.That(SnowflakeBreakdown.Parse("SELECT ID FROM USERS", false).ConvertToDialect("asa"), Is.TypeOf<SqlAnywhereBreakdown>());
            Assert.That(OracleBreakdown.Parse(OracleSql).ConvertToDialect("sqlanywhere"), Is.TypeOf<SqlAnywhereBreakdown>());
            Assert.That(MySqlPage().ConvertToDialect("sqlanywhere"), Is.TypeOf<SqlAnywhereBreakdown>());
            Assert.That(SqliteBreakdown.Parse("SELECT id FROM users").ConvertToDialect("sqlanywhere"), Is.TypeOf<SqlAnywhereBreakdown>());
            Assert.That(BigQueryBreakdown.Parse("SELECT id FROM users").ConvertToDialect("sqlanywhere"), Is.TypeOf<SqlAnywhereBreakdown>());
            Assert.That(RedshiftBreakdown.Parse("SELECT id FROM users").ConvertToDialect("sqlanywhere"), Is.TypeOf<SqlAnywhereBreakdown>());
            Assert.That(SapAseBreakdown.Parse("SELECT id FROM users").ConvertToDialect("sqlanywhere"), Is.TypeOf<SqlAnywhereBreakdown>());
        });
    }

    [Test]
    public void SqlAnywhereConversions_WithNull_ThrowArgumentNullException()
    {
        SqlAnywhereBreakdown sqlAnywhere = null!;

        Assert.Throws<ArgumentNullException>(() => sqlAnywhere.ToLinqQueryBreakdown());
        Assert.Throws<ArgumentNullException>(() => sqlAnywhere.ConvertToDialect("sqlserver"));
    }

    #endregion
}
