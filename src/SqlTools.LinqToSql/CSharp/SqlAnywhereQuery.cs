using System.Text;
using SqlTools.Breakdowns.SqlAnywhere;
using SqlTools.SqlBreakdown.Classes;
using SqlAnywhereBreakdown = SqlTools.Breakdowns.SqlAnywhere.QueryBreakdown;
using SqlServerQueryBreakdown = SqlTools.Breakdowns.SqlServer.QueryBreakdown;

namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>What a SAP SQL Anywhere query's breakdown has of its own, for the C# writers and the code reader (#184).</summary>
internal static class SqlAnywhereQuery
{
    /// <summary>The clauses of its own, by their names in C#.</summary>
    internal static readonly IReadOnlyDictionary<string, Func<SqlAnywhereBreakdown, ISqlClause>> Clauses =
        new Dictionary<string, Func<SqlAnywhereBreakdown, ISqlClause>>(StringComparer.Ordinal)
        {
            ["OptionsClause"] = q => q.OptionsClause,
        };

    /// <summary>
    /// The properties of its own that take one of an enum's values, by their names in C#: the enum, and what sets the
    /// value of that name, false for one the enum doesn't have.
    /// </summary>
    internal static readonly IReadOnlyDictionary<string, (Type Type, Func<SqlAnywhereBreakdown, string, bool> Set)> Options =
        new Dictionary<string, (Type, Func<SqlAnywhereBreakdown, string, bool>)>(StringComparer.Ordinal)
        {
            [nameof(SqlAnywhereBreakdown.Syntax)] = (typeof(SqlAnywhereSyntax), (q, name) => Set<SqlAnywhereSyntax>(name, value => q.Syntax = value)),
            [nameof(SqlAnywhereBreakdown.RowLimit)] = (typeof(SqlAnywhereRowLimit), (q, name) => Set<SqlAnywhereRowLimit>(name, value => q.RowLimit = value)),
        };

    /// <summary>
    /// The lines that set what isn't the default: <c>query.Syntax = SqlAnywhereSyntax.TransactSql;</c> and
    /// <c>query.RowLimit = SqlAnywhereRowLimit.First;</c> or <c>Limit</c>, so the query is written back as it was read.
    /// </summary>
    internal static IEnumerable<string> OptionLines(SqlAnywhereBreakdown query)
    {
        if (query.Syntax != SqlAnywhereSyntax.Watcom)
        {
            yield return $"query.{nameof(query.Syntax)} = {nameof(SqlAnywhereSyntax)}.{query.Syntax};";
        }

        if (query.RowLimit != SqlAnywhereRowLimit.Top)
        {
            yield return $"query.{nameof(query.RowLimit)} = {nameof(SqlAnywhereRowLimit)}.{query.RowLimit};";
        }
    }

    /// <summary>
    /// The query as SQL Server's is read: its UNION and the like after its last clause before the ORDER BY, and its
    /// <c>TOP n START AT m</c>, <c>FIRST</c> and <c>LIMIT</c>, which were read into its FETCH and OFFSET clauses, as its
    /// row count and offset. When it has Watcom SQL's <c>?</c>, a copy with a name for each that C# can use:
    /// <c>@p1</c>, <c>@p2</c> … in order, and <c>@skip</c> and <c>@take</c> in its paging.
    /// </summary>
    internal static SqlServerQueryBreakdown AsStandard(SqlAnywhereBreakdown sqlAnywhere)
    {
        var query = StandardQuery.WithSetOperations(sqlAnywhere);
        var text = $"{StandardQuery.Text(query)}\n{query.FetchClause.Clause}\n{query.OffsetClause.Clause}";
        return SqlText.Tokens(text).Exists(IsPlaceholder)
            ? MySqlQuery.WithNamedPlaceholders(query, placeholder => sql => Named(sql, placeholder))
            : query;
    }

    /// <summary>
    /// What LINQ can't say of a SQL Anywhere query, each with why: its <c>FOR UPDATE</c>, <c>FOR READ ONLY</c>,
    /// <c>FOR XML</c>, <c>FOR JSON</c> and <c>OPTION (…)</c>, and a <c>KEY JOIN</c> or <c>NATURAL JOIN</c>, whose columns
    /// LINQ would name in a join of its own.
    /// </summary>
    internal static List<string> NotInLinq(SqlAnywhereBreakdown query)
    {
        var notes = new List<string>();
        if (query.IsUsingOptionsClause)
        {
            notes.Add($"{SqlText.Tidy(query.OptionsClause.Clause!)} (LINQ can't lock rows, mark a query read-only, write XML or JSON, or give options for the plan)");
        }

        var tokens = SqlText.Tokens(query.FromClause.Clause ?? string.Empty);
        foreach (var kind in new[] { "KEY", "NATURAL" })
        {
            if (tokens.Exists(t => t.Is(kind)) && tokens.Exists(t => t.Is("JOIN")))
            {
                notes.Add($"{kind} JOIN (SQL Anywhere joins on {(kind == "KEY" ? "the foreign key between the tables" : "the columns with the same names")}: LINQ would name the columns in a join of its own)");
            }
        }

        return notes;
    }

    private static bool Set<T>(string name, Action<T> set) where T : struct, Enum
    {
        if (!Enum.TryParse<T>(name, ignoreCase: false, out var value) || !Enum.IsDefined(value)) return false;

        set(value);
        return true;
    }

    private static bool IsPlaceholder(SqlToken token) => token.IsSymbol(MySqlQuery.Placeholder);

    // The SQL with each ? outside its strings, names and comments given the next name.
    private static string Named(string sql, Func<string> placeholder)
    {
        var text = new StringBuilder(sql);
        var named = SqlText.Tokens(sql).Where(IsPlaceholder).Select(token => (token, Name: placeholder())).ToList();
        for (var k = named.Count - 1; k >= 0; k--)
        {
            var (token, name) = named[k];
            text.Remove(token.Start, token.End - token.Start).Insert(token.Start, name);
        }

        return text.ToString();
    }
}
