using SqlServerQueryBreakdown = SqlTools.Breakdowns.SqlServer.QueryBreakdown;

namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>Makes a MySQL query's breakdown one the LINQ and entity writers can read (#178).</summary>
internal static class MySqlQuery
{
    /// <summary>MySQL's positional parameter, and its one key in <c>Parameters</c> however often it's there.</summary>
    internal const string Placeholder = "?";

    /// <summary>
    /// A copy of a MySQL query in plain SQL, with a name for each <c>?</c> that C# can use: <c>@p1</c>, <c>@p2</c> …
    /// in order, and <c>@skip</c> and <c>@take</c> in its LIMIT.
    /// </summary>
    internal static SqlServerQueryBreakdown AsStandard(SqlServerQueryBreakdown query) =>
        WithNamedPlaceholders(query, placeholder => new MySqlSource(placeholder).Read);

    /// <summary>
    /// A copy of a query whose parameters include <c>?</c>, MySQL's or BigQuery's (#181), in the plain SQL that
    /// <paramref name="reader"/> writes with the <c>?</c> it's given: <c>@p1</c>, <c>@p2</c> … in order, and
    /// <c>@skip</c> and <c>@take</c> in its paging.
    /// </summary>
    internal static SqlServerQueryBreakdown WithNamedPlaceholders(SqlServerQueryBreakdown query, Func<Func<string>, Func<string, string>> reader)
    {
        var all = StandardQuery.Text(query);
        var last = 0;

        // The next p1, p2 … that the query doesn't already use for something else.
        string Next()
        {
            do
            {
                last++;
            }
            while (all.Contains($"p{last}", StringComparison.OrdinalIgnoreCase));
            return $"@p{last}";
        }

        var standard = StandardQuery.Copy(
            query,
            reader(Next),
            reader(() => "@" + StandardQuery.Free("skip", all)),
            reader(() => "@" + StandardQuery.Free("take", all)));
        foreach (var (name, value) in query.GetMergedParameters().Where(p => p.Key.TrimStart('@') != Placeholder))
        {
            standard.Parameters[name] = value;
        }

        return standard;
    }
}
