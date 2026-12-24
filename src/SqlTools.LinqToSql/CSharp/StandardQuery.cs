using SqlTools.SqlBreakdown.Classes;
using BigQueryBreakdown = SqlTools.Breakdowns.BigQuery.QueryBreakdown;
using MariaDbBreakdown = SqlTools.Breakdowns.MariaDb.QueryBreakdown;
using MySqlBreakdown = SqlTools.Breakdowns.MySql.QueryBreakdown;
using RedshiftBreakdown = SqlTools.Breakdowns.Redshift.QueryBreakdown;
using SapAseBreakdown = SqlTools.Breakdowns.SapAse.QueryBreakdown;
using SqlAnywhereBreakdown = SqlTools.Breakdowns.SqlAnywhere.QueryBreakdown;
using SqliteBreakdown = SqlTools.Breakdowns.Sqlite.QueryBreakdown;
using SqlServerQueryBreakdown = SqlTools.Breakdowns.SqlServer.QueryBreakdown;

namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>Makes a query's breakdown one the LINQ and entity writers can read, whatever its dialect (#178, #179, #180, #181, #182, #183, #184).</summary>
internal static class StandardQuery
{
    /// <summary>
    /// A copy of a MySQL, MariaDB, SQLite, BigQuery, Redshift or SQL Anywhere (#184) query in plain SQL. Any other
    /// dialect's query is given back as it is: a SAP ASE query's clauses are SQL Server's, and its TOP n and ROWS LIMIT
    /// are its row count and offset already (#183).
    /// </summary>
    internal static SqlServerQueryBreakdown Of(SqlServerQueryBreakdown query) => query switch
    {
        MariaDbBreakdown mariaDb => MySqlQuery.AsStandard(MariaDbQuery.ForLinq(mariaDb)),
        MySqlBreakdown => MySqlQuery.AsStandard(WithSetOperations(query)),
        SqliteBreakdown => SqliteQuery.AsStandard(WithSetOperations(query)),
        BigQueryBreakdown bigQuery => BigQueryQuery.AsStandard(bigQuery),
        RedshiftBreakdown redshift => RedshiftQuery.AsStandard(redshift),
        SqlAnywhereBreakdown sqlAnywhere => SqlAnywhereQuery.AsStandard(sqlAnywhere),
        _ => WithSetOperations(query),
    };

    /// <summary>
    /// A copy with the other queries of a UNION, INTERSECT or EXCEPT after the last clause before the ORDER BY, where
    /// the writers read them (#179, #219). The query itself when it has none.
    /// </summary>
    internal static T WithSetOperations<T>(T query) where T : SqlServerQueryBreakdown
    {
        if (!query.IsUsingSetOperationClause) return query;

        var copy = (T)query.Clone();
        ISqlClause[] clauses = [copy.HavingClause, copy.GroupByClause, copy.WhereClause, copy.FromClause, copy.SelectClause];
        var last = Array.Find(clauses, c => !string.IsNullOrWhiteSpace(c.Clause)) ?? copy.SelectClause;
        last.Clause = $"{last.Clause}\n{copy.SetOperationClause.Clause}";
        copy.SetOperationClause = new SqlClause();
        return copy;
    }

    /// <summary>What LINQ can't say of the clauses that only the query's dialect has, each with why.</summary>
    internal static List<string> NotInLinq(SqlServerQueryBreakdown query) => query switch
    {
        MariaDbBreakdown mariaDb => MariaDbQuery.NotInLinq(mariaDb),
        BigQueryBreakdown bigQuery => BigQueryQuery.NotInLinq(bigQuery),
        SapAseBreakdown sapAse => SapAseQuery.NotInLinq(sapAse),
        SqlAnywhereBreakdown sqlAnywhere => SqlAnywhereQuery.NotInLinq(sqlAnywhere),
        _ => [],
    };

    /// <summary>The query's clauses, each read in the order they come in the SQL. Its parameters are left to the caller.</summary>
    internal static SqlServerQueryBreakdown Copy(
        SqlServerQueryBreakdown query, Func<string, string> read, Func<string, string> skip, Func<string, string> take)
    {
        static string? Read(string? sql, Func<string, string> reader) => string.IsNullOrWhiteSpace(sql) ? sql : reader(sql);

        var standard = new SqlServerQueryBreakdown();
        standard.SetWithClauseValue(Read(With(query), read));
        foreach (var (from, to) in Clauses(query).Zip(Clauses(standard)))
        {
            to.Clause = Read(from.Clause, read);
        }

        standard.FetchClause.Clause = Read(query.FetchClause.Clause, take);
        standard.OffsetClause.Clause = Read(query.OffsetClause.Clause, skip);
        return standard;
    }

    /// <summary>A name that's nowhere in the query's text: <paramref name="name"/>, with Value after it when it's taken.</summary>
    internal static string Free(string name, string text) =>
        text.Contains(name, StringComparison.OrdinalIgnoreCase) ? Free(name + "Value", text) : name;

    /// <summary>The query's text but for its paging, to look for names in.</summary>
    internal static string Text(SqlServerQueryBreakdown query) =>
        string.Join('\n', Clauses(query).Select(c => c.Clause).Prepend(With(query)));

    private static ISqlClause[] Clauses(SqlServerQueryBreakdown query) =>
    [
        query.SelectClause, query.FromClause, query.WhereClause, query.GroupByClause, query.HavingClause, query.OrderByClause,
    ];

    // The WITH text as it was parsed, or one with the CTEs that were added in code. MySQL, SQLite and BigQuery all read backticks.
    private static string? With(SqlServerQueryBreakdown query) => query.AddedWithClauses.Count == 0
        ? query.GetWithClauseValue()
        : string.Join(", ", LinqWriter.Ctes(query).Select(c => $"`{c.Name}`{Columns(c.Columns)} AS ({c.Text})"));

    private static string Columns(IReadOnlyList<string>? columns) =>
        columns is { Count: > 0 } ? $" ({string.Join(", ", columns)})" : string.Empty;
}
