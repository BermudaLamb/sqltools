using SqlTools.SqlBreakdown.Classes;
using MariaDbBreakdown = SqlTools.Breakdowns.MariaDb.QueryBreakdown;

namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>What a MariaDB query's breakdown has that MySQL's doesn't, for the C# writers and the code reader (#179).</summary>
internal static class MariaDbQuery
{
    /// <summary>A property that's true or false.</summary>
    internal sealed record Switch(Func<MariaDbBreakdown, bool> Get, Action<MariaDbBreakdown, bool> Set);

    /// <summary>The clauses of its own, by their names in C#. Every dialect's breakdown has the set operations (#219).</summary>
    internal static readonly IReadOnlyDictionary<string, Func<MariaDbBreakdown, ISqlClause>> Clauses =
        new Dictionary<string, Func<MariaDbBreakdown, ISqlClause>>(StringComparer.Ordinal)
        {
            ["RowsExaminedClause"] = q => q.RowsExaminedClause,
            ["LockClause"] = q => q.LockClause,
        };

    /// <summary>How its paging is written, by the properties' names in C#. MySQL's IsOffsetFirst is there too (#251).</summary>
    internal static readonly IReadOnlyDictionary<string, Switch> Switches =
        new Dictionary<string, Switch>(StringComparer.Ordinal)
        {
            ["IsOffsetFetchPaging"] = new(q => q.IsOffsetFetchPaging, (q, on) => q.IsOffsetFetchPaging = on),
            ["IsWithTies"] = new(q => q.IsWithTies, (q, on) => q.IsWithTies = on),
        };

    /// <summary>The query for the LINQ and entity writers, without a row count that <see cref="NotInLinq"/> says is left out.</summary>
    internal static MariaDbBreakdown ForLinq(MariaDbBreakdown query)
    {
        if (!query.IsWithTies) return StandardQuery.WithSetOperations(query);

        var copy = (MariaDbBreakdown)query.Clone();
        copy.FetchClause = new RowCountClause();
        return StandardQuery.WithSetOperations(copy);
    }

    /// <summary>What LINQ can't say of the clauses that only MariaDB's breakdown has, each with why.</summary>
    internal static List<string> NotInLinq(MariaDbBreakdown query)
    {
        var notes = new List<string>();
        if (query is { IsWithTies: true, IsUsingFetchClause: true })
        {
            notes.Add($"FETCH FIRST {query.FetchClause.Clause} ROWS WITH TIES (LINQ's Take counts rows)");
        }

        if (!string.IsNullOrWhiteSpace(query.RowsExaminedClause.Clause))
        {
            notes.Add($"ROWS EXAMINED {query.RowsExaminedClause.Clause} (LINQ can't limit the rows a query reads)");
        }

        if (!string.IsNullOrWhiteSpace(query.LockClause.Clause))
        {
            notes.Add($"{SqlText.Tidy(query.LockClause.Clause)} (LINQ can't lock rows)");
        }

        return notes;
    }
}
