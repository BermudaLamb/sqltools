using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.SqlBreakdown.Interfaces.QueryEngine;

/// <summary>
/// Dialect-neutral view of a query breakdown collection. Exposes the metrics and the per-query
/// access surface that the Markdown report generators need — implemented by each dialect's
/// <c>QueryBreakdownCollection</c> so the Markdown layer can operate without dialect-specific
/// adapters.
/// </summary>
/// <remarks>
/// <see cref="QueriesForReport"/> is typed against <see cref="IQueryBreakdown"/>, so any dialect's
/// queries satisfy it through <see cref="IReadOnlyList{T}"/> covariance (#327).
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

    /// <summary>The queries, as <see cref="IQueryBreakdown"/>.</summary>
    IReadOnlyList<IQueryBreakdown> QueriesForReport { get; }

    /// <summary>Per-parameter usage records, mapped to the dialect-neutral
    /// <see cref="ParameterUsageRecord"/> type.</summary>
    IEnumerable<ParameterUsageRecord> ParameterUsageRecords { get; }
}
