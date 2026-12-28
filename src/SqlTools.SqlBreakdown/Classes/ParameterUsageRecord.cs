namespace SqlTools.SqlBreakdown.Classes;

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
