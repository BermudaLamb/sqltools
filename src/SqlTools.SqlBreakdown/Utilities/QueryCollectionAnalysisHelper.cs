using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces.QueryEngine;

namespace SqlTools.SqlBreakdown.Utilities;

/// <summary>
/// Provides dialect-agnostic analysis routines shared by the query breakdown collections.
/// </summary>
/// <remarks>
/// These operations depend only on members exposed by <see cref="IQueryBreakdown"/>, so every dialect's
/// collection reuses this logic through <see cref="IEnumerable{T}"/> covariance instead of duplicating it.
/// </remarks>
public static class QueryCollectionAnalysisHelper
{
    /// <summary>
    /// Gets the total number of columns selected across all queries.
    /// </summary>
    /// <param name="queries">The queries to inspect.</param>
    /// <returns>Total column count.</returns>
    public static int GetTotalSelectedColumns(IEnumerable<IQueryBreakdown> queries)
    {
        return queries.Sum(q =>
            !string.IsNullOrWhiteSpace(q.SelectClause?.Clause)
                ? q.SelectClause.Clause.Split(',').Length
                : 0);
    }

    /// <summary>
    /// Gets all unique table names referenced across all queries.
    /// </summary>
    /// <remarks>
    /// This provides a quick overview of which tables are being queried: those in each query's FROM, as
    /// <see cref="IQueryBreakdown.GetTableNames"/> gives them. A table that's only in a WHERE or SELECT subquery isn't there.
    /// </remarks>
    /// <param name="queries">The queries to inspect.</param>
    /// <returns>List of unique table names.</returns>
    public static IEnumerable<string> GetUniqueTableReferences(IEnumerable<IQueryBreakdown> queries)
    {
        return new HashSet<string>(queries.SelectMany(q => q.GetTableNames()), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Gets a summary of all queries including their types and basic composition.
    /// </summary>
    /// <param name="queries">The queries to summarize.</param>
    /// <returns>Summary information for each query.</returns>
    public static IEnumerable<QuerySummary> GetQuerySummaries(IEnumerable<IQueryBreakdown> queries)
    {
        return queries.Select((q, index) => new QuerySummary
        {
            Index = index,
            HasSelectClause = !string.IsNullOrWhiteSpace(q.SelectClause?.Clause),
            HasFromClause = !string.IsNullOrWhiteSpace(q.FromClause?.Clause),
            HasWhereClause = !string.IsNullOrWhiteSpace(q.WhereClause?.Clause),
            HasGroupByClause = !string.IsNullOrWhiteSpace(q.GroupByClause?.Clause),
            HasHavingClause = !string.IsNullOrWhiteSpace(q.HavingClause?.Clause),
            HasOrderByClause = !string.IsNullOrWhiteSpace(q.OrderByClause?.Clause),
            HasJoins = false,
            HasCTE = q.WithClauses.Count > 0,
            ColumnCount = !string.IsNullOrWhiteSpace(q.SelectClause?.Clause) ? q.SelectClause.Clause.Split(',').Length : 0,
            ParameterCount = q.ParameterList.Count(),
            JoinCount = 0
        });
    }

    /// <summary>
    /// Synchronizes parameter values across all queries in the collection.
    /// </summary>
    /// <remarks>
    /// Ensures all queries share the same parameter value based on parameter name. Later parameter
    /// values override earlier ones if there are conflicts. Only parameters a query already defines
    /// are synchronized, to avoid adding unused parameters.
    /// </remarks>
    /// <param name="queries">The queries whose parameters should be synchronized.</param>
    public static void SynchronizeParameters(IEnumerable<IQueryBreakdown> queries)
    {
        var queryList = queries as IReadOnlyList<IQueryBreakdown> ?? queries.ToList();

        // Get all unique parameter names across all queries
        var allParameterNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var query in queryList)
        {
            foreach (var paramName in query.Parameters.Keys)
            {
                allParameterNames.Add(paramName);
            }
        }

        // For each parameter, use the last query's value and sync to all queries that have it
        foreach (var paramName in allParameterNames)
        {
            object? lastValue = null;
            bool parameterFound = false;

            // Find the last query that has this parameter and get its value
            for (int i = queryList.Count - 1; i >= 0; i--)
            {
                if (queryList[i].Parameters.TryGetValue(paramName, out var value))
                {
                    lastValue = value;
                    parameterFound = true;
                    break;
                }
            }

            // Synchronize the parameter value to all queries that have it
            if (parameterFound)
            {
                foreach (var query in queryList.Where(q => q.Parameters.ContainsKey(paramName)))
                {
                    query.Parameters[paramName] = lastValue!;
                }
            }
        }
    }

    /// <summary>
    /// Gets all unique parameters from all queries in the collection as a combined dictionary.
    /// </summary>
    /// <remarks>
    /// Parameters parsed into <c>ParameterList</c> are added first; values from the manually managed
    /// <c>Parameters</c> dictionary override them when names collide.
    /// </remarks>
    /// <param name="queries">The queries to inspect.</param>
    /// <returns>A dictionary containing all unique parameters across all queries.</returns>
    public static Dictionary<string, object?> GetCombinedParameters(IEnumerable<IQueryBreakdown> queries)
    {
        var combinedParams = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

        foreach (var query in queries)
        {
            // Add from ParameterList (parsed parameters)
            foreach (var param in query.ParameterList)
            {
                combinedParams[param.Name] = param.Value;
            }

            // Add/override from Parameters dictionary (manually added parameters)
            foreach (var param in query.Parameters)
            {
                combinedParams[param.Key] = param.Value;
            }
        }

        return combinedParams;
    }

    /// <summary>
    /// Computes parameter usage statistics across all queries in the collection.
    /// </summary>
    /// <remarks>
    /// Callers project each tuple into their dialect-specific parameter usage report type so that
    /// dialect-specific formatting (for example, <c>@</c> versus <c>:</c> parameter prefixes) is preserved.
    /// </remarks>
    /// <param name="queries">The queries to inspect.</param>
    /// <returns>
    /// One entry per unique parameter, carrying the parameter name, its last-seen value, the number of
    /// queries using it, and the total query count.
    /// </returns>
    public static IEnumerable<(string Name, object? Value, int UsedInQueryCount, int TotalQueries)> GetParameterUsage(
        IEnumerable<IQueryBreakdown> queries)
    {
        var queryList = queries as IReadOnlyList<IQueryBreakdown> ?? queries.ToList();

        // Collect all unique parameter names from both ParameterList and Parameters dictionary
        var allParamNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var query in queryList)
        {
            foreach (var param in query.ParameterList)
            {
                allParamNames.Add(param.Name);
            }

            foreach (var paramName in query.Parameters.Keys)
            {
                allParamNames.Add(paramName);
            }
        }

        foreach (var paramName in allParamNames)
        {
            var queriesUsing = 0;
            object? lastValue = null;

            foreach (var query in queryList)
            {
                // Check ParameterList first (parsed)
                var param = query.ParameterList.FirstOrDefault(p => p.Name.Equals(paramName, StringComparison.OrdinalIgnoreCase));
                if (param != null)
                {
                    queriesUsing++;
                    lastValue = param.Value;
                }
                // Also check Parameters dictionary (manually added)
                else if (query.Parameters.TryGetValue(paramName, out var dictValue))
                {
                    queriesUsing++;
                    lastValue = dictValue;
                }
            }

            yield return (paramName, lastValue, queriesUsing, queryList.Count);
        }
    }
}
