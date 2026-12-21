using SqlTools.SqlBreakdown.Classes;
using BigQueryBreakdown = SqlTools.Breakdowns.BigQuery.QueryBreakdown;
using SqlServerQueryBreakdown = SqlTools.Breakdowns.SqlServer.QueryBreakdown;

namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>What a BigQuery query's breakdown has of its own, for the C# writers and the code reader (#181).</summary>
internal static class BigQueryQuery
{
    /// <summary>The clauses of its own, by their names in C#.</summary>
    internal static readonly IReadOnlyDictionary<string, Func<BigQueryBreakdown, ISqlClause>> Clauses =
        new Dictionary<string, Func<BigQueryBreakdown, ISqlClause>>(StringComparer.Ordinal)
        {
            ["QualifyClause"] = q => q.QualifyClause,
            ["WindowClause"] = q => q.WindowClause,
            ["SetOperationClause"] = q => q.SetOperationClause,
        };

    /// <summary>
    /// A copy of a BigQuery query in plain SQL, as <see cref="BigQuerySource"/> writes it, with a name for each <c>?</c>
    /// that C# can use: <c>@p1</c>, <c>@p2</c> … in order, and <c>@skip</c> and <c>@take</c> in its paging. Its UNION
    /// and the like go after its last clause before the ORDER BY. QUALIFY and WINDOW are left out:
    /// <see cref="NotInLinq"/> lists them.
    /// </summary>
    internal static SqlServerQueryBreakdown AsStandard(BigQueryBreakdown query) =>
        MySqlQuery.WithNamedPlaceholders(StandardQuery.WithSetOperations(query), placeholder => new BigQuerySource(placeholder).Read);

    /// <summary>What LINQ can't say of the clauses that only BigQuery's breakdown has, each with why.</summary>
    internal static List<string> NotInLinq(BigQueryBreakdown query)
    {
        var notes = new List<string>();
        if (!string.IsNullOrWhiteSpace(query.QualifyClause.Clause))
        {
            notes.Add($"QUALIFY {SqlText.Tidy(query.QualifyClause.Clause)} (LINQ has no window functions)");
        }

        if (!string.IsNullOrWhiteSpace(query.WindowClause.Clause))
        {
            notes.Add($"WINDOW {SqlText.Tidy(query.WindowClause.Clause)} (LINQ has no window functions)");
        }

        return notes;
    }
}
