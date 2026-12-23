using RedshiftBreakdown = SqlTools.Breakdowns.Redshift.QueryBreakdown;
using SqlServerQueryBreakdown = SqlTools.Breakdowns.SqlServer.QueryBreakdown;

namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>Makes a Redshift query's breakdown one the LINQ and entity writers can read (#182).</summary>
internal static class RedshiftQuery
{
    /// <summary>
    /// The Redshift query as PostgreSQL's is read: its UNION and the like after its last clause before the ORDER BY, and
    /// <c>TOP n</c>, which was read into its FETCH clause, as its row count. When its text has a backslash, a copy in
    /// plain SQL, as <see cref="RedshiftSource"/> writes it, with each string's escapes read, as in <c>'it\'s'</c>. Its
    /// <c>$1</c> parameters stay as they are.
    /// </summary>
    internal static SqlServerQueryBreakdown AsStandard(RedshiftBreakdown redshift)
    {
        var query = StandardQuery.WithSetOperations(redshift);
        if (!StandardQuery.Text(query).Contains('\\', StringComparison.Ordinal)) return query;

        var read = new RedshiftSource().Read;
        var standard = StandardQuery.Copy(query, read, read, read);
        foreach (var (name, value) in redshift.GetMergedParameters())
        {
            standard.Parameters[name] = value;
        }

        return standard;
    }
}
