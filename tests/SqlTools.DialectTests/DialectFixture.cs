using SqlTools.Breakdowns.SqlServer;

namespace SqlTools.DialectTests;

/// <summary>The setup the shared tests have in common (#248). Queries are used through the base type (#244).</summary>
/// <typeparam name="TDialect">The dialect tested.</typeparam>
[Category("Unit")]
public abstract class DialectFixture<TDialect>
    where TDialect : Dialect, new()
{
    /// <summary>The dialect tested.</summary>
    protected static TDialect Dialect => new();

    /// <summary>A new query that selects id from t.</summary>
    protected static QueryBreakdown SelectIdFromT()
    {
        var query = Dialect.Create();
        query.SelectClause = "id";
        query.FromClause = "t";
        return query;
    }

    /// <summary>A new query with the clauses given, as the dialect's (select, from[, where]) constructor makes it.</summary>
    protected static QueryBreakdown Query(string select, string from, string? where = null)
    {
        var query = Dialect.Create();
        query.SelectClause.Clause = select;
        query.FromClause.Clause = from;
        if (!string.IsNullOrEmpty(where))
        {
            query.WhereClause.Clause = where;
        }

        return query;
    }

    /// <summary>The SQL on one line, with single spaces.</summary>
    protected static string OneLine(string sql) => string.Join(' ', sql.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>The SQL's lines, with no indentation.</summary>
    protected static string[] Lines(string sql) => sql.Split('\n', StringSplitOptions.TrimEntries);
}
