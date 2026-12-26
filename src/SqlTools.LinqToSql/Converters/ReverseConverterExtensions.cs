using SqlTools.Breakdowns.LinqToSql;
using SqlTools.Breakdowns.SqlServer;
using BigQueryBreakdown = SqlTools.Breakdowns.BigQuery.QueryBreakdown;
using MariaDbBreakdown = SqlTools.Breakdowns.MariaDb.QueryBreakdown;
using MySqlBreakdown = SqlTools.Breakdowns.MySql.QueryBreakdown;
using OracleBreakdown = SqlTools.Breakdowns.Oracle.QueryBreakdown;
using PostgreSqlBreakdown = SqlTools.Breakdowns.PostgreSql.QueryBreakdown;
using RedshiftBreakdown = SqlTools.Breakdowns.Redshift.QueryBreakdown;
using SapAseBreakdown = SqlTools.Breakdowns.SapAse.QueryBreakdown;
using SqlAnywhereBreakdown = SqlTools.Breakdowns.SqlAnywhere.QueryBreakdown;
using SnowflakeBreakdown = SqlTools.Breakdowns.Snowflake.QueryBreakdown;
using SqliteBreakdown = SqlTools.Breakdowns.Sqlite.QueryBreakdown;

namespace SqlTools.Converters.LinqToSql;

/// <summary>
/// Converts dialect-specific QueryBreakdown instances back to the generic LinqQueryBreakdown format.
/// Enables parsing from any dialect and converting between all supported dialects.
/// </summary>
public static class ReverseConverterExtensions
{
    private const string SqlServerName = "sqlserver";
    private const string PostgreSqlName = "postgresql";
    private const string SnowflakeName = "snowflake";
    private const string OracleName = "oracle";
    private const string MySqlName = "mysql";
    private const string SqliteName = "sqlite";
    private const string MariaDbName = "mariadb";
    private const string BigQueryName = "bigquery";
    private const string RedshiftName = "redshift";
    private const string SapAseName = "sapase";
    private const string SqlAnywhereName = "sqlanywhere";

    /// <summary>
    /// Converts a SQL Server QueryBreakdown to a LinqQueryBreakdown.
    /// </summary>
    /// <param name="breakdown">The SQL Server breakdown to convert.</param>
    /// <returns>A new LinqQueryBreakdown with the same clauses.</returns>
    public static LinqQueryBreakdown ToLinqQueryBreakdown(this QueryBreakdown breakdown)
    {
        ArgumentNullException.ThrowIfNull(breakdown);
        return BuildLinqBreakdownFrom(breakdown);
    }

    /// <summary>
    /// Converts a PostgreSQL QueryBreakdown to a LinqQueryBreakdown.
    /// </summary>
    /// <param name="breakdown">The PostgreSQL breakdown to convert.</param>
    /// <returns>A new LinqQueryBreakdown with the same clauses.</returns>
    public static LinqQueryBreakdown ToLinqQueryBreakdown(this PostgreSqlBreakdown breakdown)
    {
        ArgumentNullException.ThrowIfNull(breakdown);
        return BuildLinqBreakdownFrom(breakdown);
    }

    /// <summary>
    /// Converts a Snowflake QueryBreakdown to a LinqQueryBreakdown.
    /// </summary>
    /// <param name="breakdown">The Snowflake breakdown to convert.</param>
    /// <returns>A new LinqQueryBreakdown with the same clauses.</returns>
    public static LinqQueryBreakdown ToLinqQueryBreakdown(this SnowflakeBreakdown breakdown)
    {
        ArgumentNullException.ThrowIfNull(breakdown);
        return BuildLinqBreakdownFrom(breakdown);
    }

    /// <summary>
    /// Converts an Oracle QueryBreakdown to a LinqQueryBreakdown (#170).
    /// </summary>
    /// <param name="breakdown">The Oracle breakdown to convert.</param>
    /// <returns>A new LinqQueryBreakdown with the same clauses.</returns>
    public static LinqQueryBreakdown ToLinqQueryBreakdown(this OracleBreakdown breakdown)
    {
        ArgumentNullException.ThrowIfNull(breakdown);
        return BuildLinqBreakdownFrom(breakdown);
    }

    /// <summary>
    /// Converts a MySQL QueryBreakdown to a LinqQueryBreakdown (#178).
    /// </summary>
    /// <param name="breakdown">The MySQL breakdown to convert.</param>
    /// <returns>A new LinqQueryBreakdown with the same clauses.</returns>
    public static LinqQueryBreakdown ToLinqQueryBreakdown(this MySqlBreakdown breakdown)
    {
        ArgumentNullException.ThrowIfNull(breakdown);
        return BuildLinqBreakdownFrom(breakdown);
    }

    /// <summary>
    /// Converts a MariaDB QueryBreakdown to a LinqQueryBreakdown (#179). Its set operations go after its last clause
    /// before the ORDER BY. The lock, ROWS EXAMINED and WITH TIES, which other dialects' breakdowns have no place for,
    /// are left out.
    /// </summary>
    /// <param name="breakdown">The MariaDB breakdown to convert.</param>
    /// <returns>A new LinqQueryBreakdown with the same clauses.</returns>
    public static LinqQueryBreakdown ToLinqQueryBreakdown(this MariaDbBreakdown breakdown)
    {
        ArgumentNullException.ThrowIfNull(breakdown);
        return BuildLinqBreakdownFrom(breakdown);
    }

    /// <summary>
    /// Converts a SQLite QueryBreakdown to a LinqQueryBreakdown (#180).
    /// </summary>
    /// <param name="breakdown">The SQLite breakdown to convert.</param>
    /// <returns>A new LinqQueryBreakdown with the same clauses.</returns>
    public static LinqQueryBreakdown ToLinqQueryBreakdown(this SqliteBreakdown breakdown)
    {
        ArgumentNullException.ThrowIfNull(breakdown);
        return BuildLinqBreakdownFrom(breakdown);
    }

    /// <summary>
    /// Converts a BigQuery QueryBreakdown to a LinqQueryBreakdown (#181). Its set operations go after its last clause
    /// before the ORDER BY. QUALIFY and WINDOW, which other dialects' breakdowns have no place for, are left out.
    /// </summary>
    /// <param name="breakdown">The BigQuery breakdown to convert.</param>
    /// <returns>A new LinqQueryBreakdown with the same clauses.</returns>
    public static LinqQueryBreakdown ToLinqQueryBreakdown(this BigQueryBreakdown breakdown)
    {
        ArgumentNullException.ThrowIfNull(breakdown);
        return BuildLinqBreakdownFrom(breakdown);
    }

    /// <summary>
    /// Converts a Redshift QueryBreakdown to a LinqQueryBreakdown (#182). A <c>SELECT TOP n</c> is its row count, as a
    /// LIMIT is, and its set operations go after its last clause before the ORDER BY.
    /// </summary>
    /// <param name="breakdown">The Redshift breakdown to convert.</param>
    /// <returns>A new LinqQueryBreakdown with the same clauses.</returns>
    public static LinqQueryBreakdown ToLinqQueryBreakdown(this RedshiftBreakdown breakdown)
    {
        ArgumentNullException.ThrowIfNull(breakdown);
        return BuildLinqBreakdownFrom(breakdown);
    }

    /// <summary>
    /// Converts a SAP ASE QueryBreakdown to a LinqQueryBreakdown (#183). Its <c>TOP n</c> and <c>ROWS LIMIT n OFFSET m</c>
    /// are its row count and offset. Its COMPUTE clauses and its locking, isolation, browse and plan options have no
    /// LINQ form, so they're left out.
    /// </summary>
    /// <param name="breakdown">The SAP ASE breakdown to convert.</param>
    /// <returns>A new LinqQueryBreakdown with the same clauses.</returns>
    public static LinqQueryBreakdown ToLinqQueryBreakdown(this SapAseBreakdown breakdown)
    {
        ArgumentNullException.ThrowIfNull(breakdown);
        return BuildLinqBreakdownFrom(breakdown);
    }

    /// <summary>
    /// Converts a SAP SQL Anywhere QueryBreakdown to a LinqQueryBreakdown (#184). Its <c>TOP n START AT m</c>,
    /// <c>FIRST</c> and <c>LIMIT n OFFSET m</c> are its row count and offset. Its <c>FOR UPDATE</c>,
    /// <c>FOR READ ONLY</c>, <c>FOR XML</c>, <c>FOR JSON</c> and <c>OPTION (…)</c> have no LINQ form, so they're left out.
    /// </summary>
    /// <param name="breakdown">The SQL Anywhere breakdown to convert.</param>
    /// <returns>A new LinqQueryBreakdown with the same clauses.</returns>
    public static LinqQueryBreakdown ToLinqQueryBreakdown(this SqlAnywhereBreakdown breakdown)
    {
        ArgumentNullException.ThrowIfNull(breakdown);
        return BuildLinqBreakdownFrom(breakdown);
    }

    // Shared body — every dialect's QueryBreakdown derives from SqlServer.QueryBreakdown,
    // so all the public overloads can flow through this single helper.
    private static LinqQueryBreakdown BuildLinqBreakdownFrom(QueryBreakdown breakdown)
    {
        // #179, #181, #182, #219: a breakdown, BigQuery's and Redshift's too, keeps its UNION and the like apart.
        breakdown = StandardQuery.WithSetOperations(breakdown);

        var linq = new LinqQueryBreakdown(
            breakdown.SelectClause?.Clause ?? "*",
            breakdown.FromClause?.Clause ?? string.Empty,
            breakdown.WhereClause?.Clause ?? string.Empty
        );

        if (!string.IsNullOrWhiteSpace(breakdown.GroupByClause?.Clause))
        {
            linq.GroupByClause.Clause = breakdown.GroupByClause.Clause;
        }

        if (!string.IsNullOrWhiteSpace(breakdown.HavingClause?.Clause))
        {
            linq.HavingClause.Clause = breakdown.HavingClause.Clause;
        }

        if (!string.IsNullOrWhiteSpace(breakdown.OrderByClause?.Clause))
        {
            linq.OrderByClause.Clause = breakdown.OrderByClause.Clause;
        }

        // #170: the paging too, so an Oracle OFFSET … FETCH reaches the other dialects.
        if (!string.IsNullOrWhiteSpace(breakdown.OffsetClause?.Clause))
        {
            linq.OffsetClause.Clause = breakdown.OffsetClause.Clause;
        }

        if (!string.IsNullOrWhiteSpace(breakdown.FetchClause?.Clause))
        {
            linq.FetchClause.Clause = breakdown.FetchClause.Clause;
        }

        return linq;
    }

    /// <summary>
    /// Converts a SQL Server QueryBreakdown to a different dialect.
    /// </summary>
    /// <param name="breakdown">The SQL Server breakdown to convert.</param>
    /// <param name="targetDialect">The target dialect: "postgresql", "snowflake", "oracle", "mysql", "mariadb", "sqlite", "bigquery", "redshift", "sapase", "sqlanywhere", or "linq".</param>
    /// <returns>A new breakdown in the target dialect format.</returns>
    public static object ConvertToDialect(this QueryBreakdown breakdown, string targetDialect) =>
        ConvertThroughLinq(breakdown, targetDialect, SqlServerName);

    /// <summary>
    /// Converts a PostgreSQL QueryBreakdown to a different dialect.
    /// </summary>
    /// <param name="breakdown">The PostgreSQL breakdown to convert.</param>
    /// <param name="targetDialect">The target dialect: "sqlserver", "snowflake", "oracle", "mysql", "mariadb", "sqlite", "bigquery", "redshift", "sapase", "sqlanywhere", or "linq".</param>
    /// <returns>A new breakdown in the target dialect format.</returns>
    public static object ConvertToDialect(this PostgreSqlBreakdown breakdown, string targetDialect) =>
        ConvertThroughLinq(breakdown, targetDialect, PostgreSqlName);

    /// <summary>
    /// Converts a Snowflake QueryBreakdown to a different dialect.
    /// </summary>
    /// <param name="breakdown">The Snowflake breakdown to convert.</param>
    /// <param name="targetDialect">The target dialect: "sqlserver", "postgresql", "oracle", "mysql", "mariadb", "sqlite", "bigquery", "redshift", "sapase", "sqlanywhere", or "linq".</param>
    /// <returns>A new breakdown in the target dialect format.</returns>
    public static object ConvertToDialect(this SnowflakeBreakdown breakdown, string targetDialect) =>
        ConvertThroughLinq(breakdown, targetDialect, SnowflakeName);

    /// <summary>
    /// Converts an Oracle QueryBreakdown to a different dialect (#170).
    /// </summary>
    /// <param name="breakdown">The Oracle breakdown to convert.</param>
    /// <param name="targetDialect">The target dialect: "sqlserver", "postgresql", "snowflake", "mysql", "mariadb", "sqlite", "bigquery", "redshift", "sapase", "sqlanywhere", or "linq".</param>
    /// <returns>A new breakdown in the target dialect format.</returns>
    public static object ConvertToDialect(this OracleBreakdown breakdown, string targetDialect) =>
        ConvertThroughLinq(breakdown, targetDialect, OracleName);

    /// <summary>
    /// Converts a MySQL QueryBreakdown to a different dialect (#178).
    /// </summary>
    /// <param name="breakdown">The MySQL breakdown to convert.</param>
    /// <param name="targetDialect">The target dialect: "sqlserver", "postgresql", "snowflake", "oracle", "mariadb", "sqlite", "bigquery", "redshift", "sapase", "sqlanywhere", or "linq".</param>
    /// <returns>A new breakdown in the target dialect format.</returns>
    public static object ConvertToDialect(this MySqlBreakdown breakdown, string targetDialect) =>
        ConvertThroughLinq(breakdown, targetDialect, MySqlName);

    /// <summary>
    /// Converts a MariaDB QueryBreakdown to a different dialect (#179), with what
    /// <see cref="ToLinqQueryBreakdown(MariaDbBreakdown)"/> keeps of it.
    /// </summary>
    /// <param name="breakdown">The MariaDB breakdown to convert.</param>
    /// <param name="targetDialect">The target dialect: "sqlserver", "postgresql", "snowflake", "oracle", "mysql", "sqlite", "bigquery", "redshift", "sapase", "sqlanywhere", or "linq".</param>
    /// <returns>A new breakdown in the target dialect format.</returns>
    public static object ConvertToDialect(this MariaDbBreakdown breakdown, string targetDialect) =>
        ConvertThroughLinq(breakdown, targetDialect, MariaDbName);

    /// <summary>
    /// Converts a SQLite QueryBreakdown to a different dialect (#180).
    /// </summary>
    /// <param name="breakdown">The SQLite breakdown to convert.</param>
    /// <param name="targetDialect">The target dialect: "sqlserver", "postgresql", "snowflake", "oracle", "mysql", "mariadb", "bigquery", "redshift", "sapase", "sqlanywhere", or "linq".</param>
    /// <returns>A new breakdown in the target dialect format.</returns>
    public static object ConvertToDialect(this SqliteBreakdown breakdown, string targetDialect) =>
        ConvertThroughLinq(breakdown, targetDialect, SqliteName);

    /// <summary>
    /// Converts a BigQuery QueryBreakdown to a different dialect (#181), with what
    /// <see cref="ToLinqQueryBreakdown(BigQueryBreakdown)"/> keeps of it.
    /// </summary>
    /// <param name="breakdown">The BigQuery breakdown to convert.</param>
    /// <param name="targetDialect">The target dialect: "sqlserver", "postgresql", "snowflake", "oracle", "mysql", "mariadb", "sqlite", "redshift", "sapase", "sqlanywhere", or "linq".</param>
    /// <returns>A new breakdown in the target dialect format.</returns>
    public static object ConvertToDialect(this BigQueryBreakdown breakdown, string targetDialect) =>
        ConvertThroughLinq(breakdown, targetDialect, BigQueryName);

    /// <summary>
    /// Converts a Redshift QueryBreakdown to a different dialect (#182), with what
    /// <see cref="ToLinqQueryBreakdown(RedshiftBreakdown)"/> keeps of it.
    /// </summary>
    /// <param name="breakdown">The Redshift breakdown to convert.</param>
    /// <param name="targetDialect">The target dialect: "sqlserver", "postgresql", "snowflake", "oracle", "mysql", "mariadb", "sqlite", "bigquery", "sapase", "sqlanywhere", or "linq".</param>
    /// <returns>A new breakdown in the target dialect format.</returns>
    public static object ConvertToDialect(this RedshiftBreakdown breakdown, string targetDialect) =>
        ConvertThroughLinq(breakdown, targetDialect, RedshiftName);

    /// <summary>
    /// Converts a SAP ASE QueryBreakdown to a different dialect (#183), with what
    /// <see cref="ToLinqQueryBreakdown(SapAseBreakdown)"/> keeps of it.
    /// </summary>
    /// <param name="breakdown">The SAP ASE breakdown to convert.</param>
    /// <param name="targetDialect">The target dialect: "sqlserver", "postgresql", "snowflake", "oracle", "mysql", "mariadb", "sqlite", "bigquery", "redshift", "sqlanywhere", or "linq".</param>
    /// <returns>A new breakdown in the target dialect format.</returns>
    public static object ConvertToDialect(this SapAseBreakdown breakdown, string targetDialect) =>
        ConvertThroughLinq(breakdown, targetDialect, SapAseName);

    /// <summary>
    /// Converts a SAP SQL Anywhere QueryBreakdown to a different dialect (#184), with what
    /// <see cref="ToLinqQueryBreakdown(SqlAnywhereBreakdown)"/> keeps of it.
    /// </summary>
    /// <param name="breakdown">The SQL Anywhere breakdown to convert.</param>
    /// <param name="targetDialect">The target dialect: "sqlserver", "postgresql", "snowflake", "oracle", "mysql", "mariadb", "sqlite", "bigquery", "redshift", "sapase", or "linq".</param>
    /// <returns>A new breakdown in the target dialect format. A SQL Anywhere breakdown made from another dialect's is in Watcom SQL.</returns>
    public static object ConvertToDialect(this SqlAnywhereBreakdown breakdown, string targetDialect) =>
        ConvertThroughLinq(breakdown, targetDialect, SqlAnywhereName);

    // One switch for every dialect: the breakdown itself when it is already in the target dialect,
    // otherwise its clauses copied through a LinqQueryBreakdown.
    private static QueryBreakdown ConvertThroughLinq(QueryBreakdown breakdown, string targetDialect, string dialect)
    {
        ArgumentNullException.ThrowIfNull(breakdown);

        var target = targetDialect.ToLowerInvariant() switch
        {
            "sqlserver" or "sql_server" => SqlServerName,
            "postgresql" or "postgres" => PostgreSqlName,
            "sapase" or "sap_ase" or "sybase" => SapAseName,

            // #184: "sybase" stays SAP ASE. ASA is SQL Anywhere's old name, Adaptive Server Anywhere.
            "sqlanywhere" or "sql_anywhere" or "sqla" or "asa" => SqlAnywhereName,
            var name => name,
        };

        if (target == dialect)
        {
            return breakdown;
        }

        return target switch
        {
            SqlServerName => breakdown.ToLinqQueryBreakdown().ConvertToSqlServerBreakdown(),
            PostgreSqlName => breakdown.ToLinqQueryBreakdown().ConvertToPostgreSqlBreakdown(),
            SnowflakeName => breakdown.ToLinqQueryBreakdown().ConvertToSnowflakeBreakdown(),
            OracleName => breakdown.ToLinqQueryBreakdown().ConvertToOracleBreakdown(),
            MySqlName => breakdown.ToLinqQueryBreakdown().ConvertToMySqlBreakdown(),
            MariaDbName => breakdown.ToLinqQueryBreakdown().ConvertToMariaDbBreakdown(),
            SqliteName => breakdown.ToLinqQueryBreakdown().ConvertToSqliteBreakdown(),
            BigQueryName => breakdown.ToLinqQueryBreakdown().ConvertToBigQueryBreakdown(),
            RedshiftName => breakdown.ToLinqQueryBreakdown().ConvertToRedshiftBreakdown(),
            SapAseName => breakdown.ToLinqQueryBreakdown().ConvertToSapAseBreakdown(),
            SqlAnywhereName => breakdown.ToLinqQueryBreakdown().ConvertToSqlAnywhereBreakdown(),
            "linq" => breakdown.ToLinqQueryBreakdown(),
            _ => throw new ArgumentException($"Unknown target dialect: {targetDialect}", nameof(targetDialect))
        };
    }
}
