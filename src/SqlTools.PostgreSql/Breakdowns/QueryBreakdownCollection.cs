using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;

namespace SqlTools.Breakdowns.PostgreSql;

/// <summary>
/// PostgreSQL-specific collection for managing multiple QueryBreakdown objects.
/// </summary>
/// <remarks>
/// This class extends SqlBreakdownCollection with PostgreSQL-specific functionality,
/// including support for PostgreSQL features like schema-qualified identifiers,
/// LIMIT/OFFSET clauses, parameterized queries using $1, $2 syntax, and CTEs.
/// </remarks>
public class QueryBreakdownCollection : SqlBreakdownCollection, SqlServer.IQueryBreakdownCollectionView
{
    private readonly List<QueryBreakdown> _queryBreakdowns;

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdownCollection"/> class for PostgreSQL.
    /// </summary>
    public QueryBreakdownCollection() : base()
    {
        _queryBreakdowns = [];
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdownCollection"/> class with initial query breakdowns.
    /// </summary>
    /// <param name="queryBreakdowns">The initial collection of query breakdowns.</param>
    public QueryBreakdownCollection(IEnumerable<QueryBreakdown> queryBreakdowns)
        : base(queryBreakdowns?.Cast<ISqlBreakdown>() ?? Enumerable.Empty<ISqlBreakdown>())
    {
        _queryBreakdowns = queryBreakdowns?.ToList() ?? [];
    }

    /// <summary>
    /// Gets the collection of QueryBreakdown objects.
    /// </summary>
    public IReadOnlyList<QueryBreakdown> QueryBreakdowns => _queryBreakdowns.AsReadOnly();

    /// <summary>
    /// Adds a QueryBreakdown to the collection.
    /// </summary>
    /// <param name="queryBreakdown">The QueryBreakdown to add.</param>
    public void Add(QueryBreakdown queryBreakdown)
    {
        if (queryBreakdown != null)
        {
            _queryBreakdowns.Add(queryBreakdown);
            base.Add(queryBreakdown);
        }
    }

    /// <summary>
    /// Adds multiple QueryBreakdowns to the collection.
    /// </summary>
    /// <param name="queryBreakdowns">The QueryBreakdowns to add.</param>
    public void AddRange(IEnumerable<QueryBreakdown> queryBreakdowns)
    {
        foreach (var qb in queryBreakdowns ?? [])
        {
            Add(qb);
        }
    }

    /// <summary>
    /// Removes a QueryBreakdown from the collection.
    /// </summary>
    /// <returns>True if removed; otherwise, false.</returns>
    public bool Remove(QueryBreakdown queryBreakdown)
    {
        base.Remove(queryBreakdown);
        return _queryBreakdowns.Remove(queryBreakdown);
    }

    /// <summary>
    /// Clears all query breakdowns from the collection.
    /// </summary>
    public new void Clear()
    {
        _queryBreakdowns.Clear();
        base.Clear();
    }

    /// <summary>
    /// Gets the PostgreSQL SQL batch representation with proper statement separation.
    /// </summary>
    /// <remarks>
    /// Generates PostgreSQL SQL with proper semi-colon separation for multiple statements.
    /// </remarks>
    /// <returns>The complete SQL batch as a single string.</returns>
    public string GetPostgreSqlBatch()
    {
        if (_queryBreakdowns.Count == 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder();

        foreach (var query in _queryBreakdowns)
        {
            var sql = query.GetSql();
            if (!string.IsNullOrEmpty(sql))
            {
                sb.AppendLine(sql);
                if (!sql.TrimEnd().EndsWith(';'))
                {
                    sb.AppendLine(";");
                }
                else
                {
                    sb.AppendLine();
                }
            }
        }

        return sb.ToString().TrimEnd();
    }

    /// <summary>
    /// Parses a batch of PostgreSQL SQL statements into a collection.
    /// </summary>
    /// <param name="sqlBatch">The SQL batch to parse.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public bool ParseBatch(string sqlBatch)
    {
        if (string.IsNullOrWhiteSpace(sqlBatch))
        {
            return true;
        }

        try
        {
            Clear();
            var statements = sqlBatch.Split(';');

            foreach (var statement in statements)
            {
                var trimmedStatement = statement.Trim();
                if (string.IsNullOrEmpty(trimmedStatement))
                {
                    continue;
                }

                if (QueryBreakdown.TryParse(statement, out var queryBreakdown, out _))
                {
                    Add(queryBreakdown);
                }
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Gets a summary of all queries including their types and basic composition.
    /// </summary>
    /// <returns>Summary information for each query.</returns>
    public IEnumerable<SqlServer.QuerySummary> GetQuerySummaries()
        => SqlServer.QueryCollectionAnalysisHelper.GetQuerySummaries(_queryBreakdowns);

    /// <summary>
    /// Gets the total number of selected columns across all queries.
    /// </summary>
    /// <returns>Total column count.</returns>
    public int GetTotalSelectedColumns()
        => SqlServer.QueryCollectionAnalysisHelper.GetTotalSelectedColumns(_queryBreakdowns);

    /// <summary>
    /// Gets all unique table names referenced across all queries.
    /// </summary>
    /// <remarks>
    /// This provides a quick overview of which tables are being queried.
    /// Note: This is a best-effort extraction and may not capture all table references,
    /// especially in complex subqueries or with aliasing.
    /// </remarks>
    /// <returns>List of unique table names.</returns>
    public IEnumerable<string> GetUniqueTableReferences()
        => SqlServer.QueryCollectionAnalysisHelper.GetUniqueTableReferences(_queryBreakdowns);

    /// <summary>
    /// Gets parameter usage information across all queries.
    /// </summary>
    /// <returns>Parameter usage information.</returns>
    public IEnumerable<ParameterUsageReport> GetParameterUsageReport()
    {
        return SqlServer.QueryCollectionAnalysisHelper.GetParameterUsage(_queryBreakdowns)
            .Select(usage => new ParameterUsageReport
            {
                ParameterName = usage.Name,
                Value = usage.Value,
                UsedInQueryCount = usage.UsedInQueryCount,
                TotalQueries = usage.TotalQueries
            });
    }

    // --- IQueryBreakdownCollectionView ---

    int SqlServer.IQueryBreakdownCollectionView.QueryCount => QueryBreakdowns.Count;
    int SqlServer.IQueryBreakdownCollectionView.UniqueParameterCount => GetAllUniqueParameters().Count();
    int SqlServer.IQueryBreakdownCollectionView.TotalSelectedColumns => GetTotalSelectedColumns();
    int SqlServer.IQueryBreakdownCollectionView.UniqueTableCount => GetUniqueTableReferences().Count();
    IReadOnlyList<SqlServer.QueryBreakdown> SqlServer.IQueryBreakdownCollectionView.QueriesForReport => QueryBreakdowns;
    IEnumerable<SqlServer.ParameterUsageRecord> SqlServer.IQueryBreakdownCollectionView.ParameterUsageRecords
        => GetParameterUsageReport().Select(p => new SqlServer.ParameterUsageRecord(
            p.ParameterName, p.Value, p.UsedInQueryCount, p.TotalQueries, p.IsUsedInAllQueries));
}

/// <summary>
/// Represents parameter usage information for a specific parameter across all queries in a collection.
/// </summary>
public class ParameterUsageReport
{
    /// <summary>
    /// Gets or sets the parameter name.
    /// </summary>
    public string ParameterName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the parameter value.
    /// </summary>
    public object? Value { get; set; }

    /// <summary>
    /// Gets or sets the number of queries using this parameter.
    /// </summary>
    public int UsedInQueryCount { get; set; }

    /// <summary>
    /// Gets or sets the total number of queries in the collection.
    /// </summary>
    public int TotalQueries { get; set; }

    /// <summary>
    /// Gets whether the parameter is used in all queries.
    /// </summary>
    public bool IsUsedInAllQueries => UsedInQueryCount == TotalQueries;

    /// <summary>
    /// Returns a string representation of the parameter usage report for PostgreSQL parameters.
    /// </summary>
    public override string ToString()
    {
        var usagePercentage = TotalQueries > 0 ? (UsedInQueryCount / (decimal)TotalQueries * 100) : 0;
        var paramSyntax = int.TryParse(ParameterName, out _) ? $"${ParameterName}" : $":{ParameterName}";
        return $"{paramSyntax}: {UsedInQueryCount}/{TotalQueries} queries ({usagePercentage:F1}%) - Value: {Value?.ToString() ?? "NULL"}";
    }
}
