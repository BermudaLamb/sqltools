namespace SqlTools.Breakdowns.SqlServer;

/// <summary>
/// Dialect-neutral view of a query breakdown collection. Exposes the metrics and the per-query
/// access surface that the Markdown report generators need — implemented by each dialect's
/// <c>QueryBreakdownCollection</c> so the Markdown layer can operate without dialect-specific
/// adapters.
/// </summary>
/// <remarks>
/// <see cref="QueriesForReport"/> is typed against the SqlServer <see cref="QueryBreakdown"/>
/// base; PostgreSQL and Snowflake collections satisfy this via <see cref="IReadOnlyList{T}"/>
/// covariance because their dialect-specific <c>QueryBreakdown</c> classes derive from this one.
/// </remarks>
public interface IQueryBreakdownCollectionView
{
    /// <summary>Number of queries in the collection.</summary>
    int QueryCount { get; }

    /// <summary>Number of unique parameter names across all queries.</summary>
    int UniqueParameterCount { get; }

    /// <summary>Number of columns selected across all queries.</summary>
    int TotalSelectedColumns { get; }

    /// <summary>Number of distinct table references across all queries.</summary>
    int UniqueTableCount { get; }

    /// <summary>The queries, as the shared <see cref="QueryBreakdown"/> base type.</summary>
    IReadOnlyList<QueryBreakdown> QueriesForReport { get; }

    /// <summary>Per-parameter usage records, mapped to the dialect-neutral
    /// <see cref="ParameterUsageRecord"/> type.</summary>
    IEnumerable<ParameterUsageRecord> ParameterUsageRecords { get; }
}

/// <summary>
/// Dialect-neutral, immutable record describing how often a parameter is used across the queries
/// in a collection. Each dialect's <c>ParameterUsageReport</c> projects into this type so the
/// Markdown layer can present usage tables without knowing about dialect-specific shapes.
/// </summary>
/// <param name="ParameterName">The parameter name (no dialect prefix).</param>
/// <param name="Value">The parameter's last-seen value.</param>
/// <param name="UsedInQueryCount">How many queries reference this parameter.</param>
/// <param name="TotalQueries">Total queries in the collection.</param>
/// <param name="IsUsedInAllQueries">Whether every query uses the parameter.</param>
public sealed record ParameterUsageRecord(
    string ParameterName,
    object? Value,
    int UsedInQueryCount,
    int TotalQueries,
    bool IsUsedInAllQueries);
