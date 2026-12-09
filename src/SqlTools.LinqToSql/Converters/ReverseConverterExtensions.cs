using SqlTools.Breakdowns.LinqToSql;
using SqlTools.Breakdowns.SqlServer;
using PostgreSqlBreakdown = SqlTools.Breakdowns.PostgreSql.QueryBreakdown;
using SnowflakeBreakdown = SqlTools.Breakdowns.Snowflake.QueryBreakdown;

namespace SqlTools.Converters.LinqToSql;

/// <summary>
/// Converts dialect-specific QueryBreakdown instances back to the generic LinqQueryBreakdown format.
/// Enables parsing from any dialect and converting between all supported dialects.
/// </summary>
public static class ReverseConverterExtensions
{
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

    // Shared body — PostgreSql/Snowflake QueryBreakdown derive from SqlServer.QueryBreakdown,
    // so all three public overloads can flow through this single helper.
    private static LinqQueryBreakdown BuildLinqBreakdownFrom(QueryBreakdown breakdown)
    {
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

        return linq;
    }

    /// <summary>
    /// Converts a SQL Server QueryBreakdown to a different dialect.
    /// </summary>
    /// <param name="breakdown">The SQL Server breakdown to convert.</param>
    /// <param name="targetDialect">The target dialect: "postgresql", "snowflake", or "linq".</param>
    /// <returns>A new breakdown in the target dialect format.</returns>
    public static object ConvertToDialect(this QueryBreakdown breakdown, string targetDialect)
    {
        ArgumentNullException.ThrowIfNull(breakdown);

        return targetDialect.ToLowerInvariant() switch
        {
            "postgresql" or "postgres" => breakdown.ToLinqQueryBreakdown().ConvertToPostgreSqlBreakdown(),
            "snowflake" => breakdown.ToLinqQueryBreakdown().ConvertToSnowflakeBreakdown(),
            "linq" => breakdown.ToLinqQueryBreakdown(),
            "sqlserver" or "sql_server" => breakdown,
            _ => throw new ArgumentException($"Unknown target dialect: {targetDialect}", nameof(targetDialect))
        };
    }

    /// <summary>
    /// Converts a PostgreSQL QueryBreakdown to a different dialect.
    /// </summary>
    /// <param name="breakdown">The PostgreSQL breakdown to convert.</param>
    /// <param name="targetDialect">The target dialect: "sqlserver", "snowflake", or "linq".</param>
    /// <returns>A new breakdown in the target dialect format.</returns>
    public static object ConvertToDialect(this PostgreSqlBreakdown breakdown, string targetDialect)
    {
        ArgumentNullException.ThrowIfNull(breakdown);

        return targetDialect.ToLowerInvariant() switch
        {
            "sqlserver" or "sql_server" => breakdown.ToLinqQueryBreakdown().ConvertToSqlServerBreakdown(),
            "snowflake" => breakdown.ToLinqQueryBreakdown().ConvertToSnowflakeBreakdown(),
            "linq" => breakdown.ToLinqQueryBreakdown(),
            "postgresql" or "postgres" => breakdown,
            _ => throw new ArgumentException($"Unknown target dialect: {targetDialect}", nameof(targetDialect))
        };
    }

    /// <summary>
    /// Converts a Snowflake QueryBreakdown to a different dialect.
    /// </summary>
    /// <param name="breakdown">The Snowflake breakdown to convert.</param>
    /// <param name="targetDialect">The target dialect: "sqlserver", "postgresql", or "linq".</param>
    /// <returns>A new breakdown in the target dialect format.</returns>
    public static object ConvertToDialect(this SnowflakeBreakdown breakdown, string targetDialect)
    {
        ArgumentNullException.ThrowIfNull(breakdown);

        return targetDialect.ToLowerInvariant() switch
        {
            "sqlserver" or "sql_server" => breakdown.ToLinqQueryBreakdown().ConvertToSqlServerBreakdown(),
            "postgresql" or "postgres" => breakdown.ToLinqQueryBreakdown().ConvertToPostgreSqlBreakdown(),
            "linq" => breakdown.ToLinqQueryBreakdown(),
            "snowflake" => breakdown,
            _ => throw new ArgumentException($"Unknown target dialect: {targetDialect}", nameof(targetDialect))
        };
    }
}
