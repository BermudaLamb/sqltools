using SqlTools.SqlBreakdown.Classes;
using SapAseBreakdown = SqlTools.Breakdowns.SapAse.QueryBreakdown;

namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>What a SAP ASE query's breakdown has of its own, for the C# writers and the code reader (#183).</summary>
internal static class SapAseQuery
{
    /// <summary>The clauses of its own, by their names in C#.</summary>
    internal static readonly IReadOnlyDictionary<string, Func<SapAseBreakdown, ISqlClause>> Clauses =
        new Dictionary<string, Func<SapAseBreakdown, ISqlClause>>(StringComparer.Ordinal)
        {
            ["ComputeClause"] = q => q.ComputeClause,
            ["OptionsClause"] = q => q.OptionsClause,
        };

    /// <summary>
    /// What LINQ can't say of a SAP ASE query, each with why: its COMPUTE clauses, its locking, isolation, browse and
    /// plan options, and an old outer join (<c>*=</c> or <c>=*</c>) in its WHERE clause, which LINQ would write as a
    /// join of its own.
    /// </summary>
    internal static List<string> NotInLinq(SapAseBreakdown query)
    {
        var notes = new List<string>();
        if (query.IsUsingComputeClause)
        {
            notes.Add($"{SqlText.Tidy(query.ComputeClause.Clause!)} (LINQ has no summary rows: a GroupBy query of its own would give the totals)");
        }

        if (query.IsUsingOptionsClause)
        {
            notes.Add($"{SqlText.Tidy(query.OptionsClause.Clause!)} (LINQ can't lock rows, set the isolation level or give a plan)");
        }

        if (HasOldOuterJoin(query.WhereClause.Clause))
        {
            notes.Add($"{SqlText.Tidy(query.WhereClause.Clause!)} (it has SAP ASE's old outer join, *= or =*: LINQ would use GroupJoin and DefaultIfEmpty)");
        }

        return notes;
    }

    // Whether the text has *= or =* outside its strings and names.
    private static bool HasOldOuterJoin(string? where)
    {
        if (string.IsNullOrWhiteSpace(where)) return false;

        var tokens = SqlText.Tokens(where);
        for (var k = 0; k + 1 < tokens.Count; k++)
        {
            var (t, next) = (tokens[k], tokens[k + 1]);
            if (next.Start != t.End) continue;
            if ((t.IsSymbol("*") && next.IsSymbol("=")) || (t.IsSymbol("=") && next.IsSymbol("*"))) return true;
        }

        return false;
    }
}
