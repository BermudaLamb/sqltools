using MySqlBreakdown = SqlTools.Breakdowns.MySql.QueryBreakdown;
using SqlServerQueryBreakdown = SqlTools.Breakdowns.SqlServer.QueryBreakdown;

namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>Makes a MySQL query's breakdown one the LINQ and entity writers can read (#178).</summary>
internal static class MySqlQuery
{
    /// <summary>MySQL's positional parameter, and its one key in <c>Parameters</c> however often it's there.</summary>
    internal const string Placeholder = "?";

    /// <summary>
    /// A copy of a MySQL query in plain SQL, with a name for each <c>?</c> that C# can use: <c>@p1</c>, <c>@p2</c> …
    /// in order, and <c>@skip</c> and <c>@take</c> in its LIMIT. Any other dialect's query is given back as it is.
    /// </summary>
    internal static SqlServerQueryBreakdown AsStandard(SqlServerQueryBreakdown query)
    {
        if (query is not MySqlBreakdown)
        {
            return query;
        }

        var with = With(query);
        var all = string.Join('\n', with, query.SelectClause.Clause, query.FromClause.Clause, query.WhereClause.Clause,
            query.GroupByClause.Clause, query.HavingClause.Clause, query.OrderByClause.Clause);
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

        string Free(string name) => all.Contains(name, StringComparison.OrdinalIgnoreCase) ? Free(name + "Value") : name;

        string? Read(string? sql, Func<string> placeholder) =>
            string.IsNullOrWhiteSpace(sql) ? sql : new MySqlSource(placeholder).Read(sql);

        var standard = new SqlServerQueryBreakdown();
        standard.SetWithClauseValue(Read(with, Next));
        standard.SelectClause.Clause = Read(query.SelectClause.Clause, Next);
        standard.FromClause.Clause = Read(query.FromClause.Clause, Next);
        standard.WhereClause.Clause = Read(query.WhereClause.Clause, Next);
        standard.GroupByClause.Clause = Read(query.GroupByClause.Clause, Next);
        standard.HavingClause.Clause = Read(query.HavingClause.Clause, Next);
        standard.OrderByClause.Clause = Read(query.OrderByClause.Clause, Next);
        standard.OffsetClause.Clause = Read(query.OffsetClause.Clause, () => "@" + Free("skip"));
        standard.FetchClause.Clause = Read(query.FetchClause.Clause, () => "@" + Free("take"));
        foreach (var (name, value) in query.GetMergedParameters().Where(p => p.Key.TrimStart('@') != Placeholder))
        {
            standard.Parameters[name] = value;
        }

        return standard;
    }

    // The WITH text as it was parsed, or one with the CTEs that were added in code.
    private static string? With(SqlServerQueryBreakdown query) => query.WithClauses.Count == 0
        ? query.GetWithClauseValue()
        : string.Join(", ", LinqWriter.Ctes(query).Select(c => $"`{c.Name}`{Columns(c.Columns)} AS ({c.Text})"));

    private static string Columns(IReadOnlyList<string>? columns) =>
        columns is { Count: > 0 } ? $" ({string.Join(", ", columns)})" : string.Empty;
}
