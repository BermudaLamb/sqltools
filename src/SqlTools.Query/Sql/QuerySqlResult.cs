namespace SqlTools.Query;

/// <summary>#256: a <see cref="QueryConfig"/> written as SQL, with what's worth knowing about it.</summary>
public sealed class QuerySqlResult
{
    internal QuerySqlResult(string sql, string? where, string? having, IReadOnlyList<string> parameters, IReadOnlyList<string> notes)
    {
        Sql = sql;
        Where = where;
        Having = having;
        Parameters = parameters;
        Notes = notes;
    }

    /// <summary>The whole SELECT.</summary>
    public string Sql { get; }

    /// <summary>The WHERE clause's condition on its own; null when there are no filters.</summary>
    public string? Where { get; }

    /// <summary>The HAVING clause's condition on its own; null when there's none.</summary>
    public string? Having { get; }

    /// <summary>The parameters the SQL uses, by name, in the order they first come. PostgreSQL and Redshift number them in this order.</summary>
    public IReadOnlyList<string> Parameters { get; }

    /// <summary>What the SQL leaves out or needs, such as a version of the database, in words a person can act on.</summary>
    public IReadOnlyList<string> Notes { get; }
}
