using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.Statements.Oracle;

namespace SqlTools.Breakdowns.Oracle;

/// <summary>
/// Oracle-specific collection for the statements of a script (#170).
/// </summary>
/// <remarks>
/// <see cref="ParseScript"/> splits a script as SQL*Plus does: at each semicolon outside strings, comments and
/// BEGIN ... END blocks, and at each line holding only <c>/</c>. Each statement is broken down by
/// <see cref="StatementBreakdown"/>, so the collection holds queries, INSERTs, UPDATEs, DELETEs, blocks, calls,
/// and the text of anything else. <see cref="QueryBreakdowns"/> are its queries.
/// </remarks>
public class QueryBreakdownCollection : SqlBreakdownCollection, SqlServer.IQueryBreakdownCollectionView
{
    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdownCollection"/> class for Oracle.
    /// </summary>
    public QueryBreakdownCollection() : base()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdownCollection"/> class with initial breakdowns.
    /// </summary>
    /// <param name="breakdowns">The initial collection of breakdowns.</param>
    public QueryBreakdownCollection(IEnumerable<ISqlBreakdown> breakdowns)
        : base(breakdowns ?? Enumerable.Empty<ISqlBreakdown>())
    {
    }

    /// <summary>
    /// Gets the collection's queries (SELECT statements), in order.
    /// </summary>
    public IReadOnlyList<QueryBreakdown> QueryBreakdowns => Breakdowns.OfType<QueryBreakdown>().ToList().AsReadOnly();

    /// <summary>
    /// Gets ";", which ends a statement in Oracle: it has no GO (#239).
    /// </summary>
    protected override string DefaultSeparator => ";";

    /// <summary>
    /// Splits an Oracle script into its statements, trimmed and without the <c>;</c> or <c>/</c> line that ends them.
    /// A stored PL/SQL unit (<c>CREATE PROCEDURE</c> and the like) ends only at a <c>/</c> line or the script's end.
    /// </summary>
    /// <param name="script">The script.</param>
    /// <returns>The statements, in order.</returns>
    public static IReadOnlyList<string> SplitStatements(string script)
    {
        ArgumentNullException.ThrowIfNull(script);
        return ScriptSplitter.Split(script).AsReadOnly();
    }

    /// <summary>
    /// Replaces the collection's breakdowns with the statements of <paramref name="script"/>, each broken down by
    /// <see cref="StatementBreakdown"/>.
    /// </summary>
    /// <param name="script">The script.</param>
    public void ParseScript(string script)
    {
        ArgumentNullException.ThrowIfNull(script);
        Clear();
        foreach (var statement in ScriptSplitter.Split(script))
        {
            Add(StatementBreakdown.Parse(statement));
        }
    }

    /// <summary>
    /// Gets the collection as an Oracle script: each statement ends with a semicolon, and a block or a stored
    /// PL/SQL unit is followed by a <c>/</c> line, as SQL*Plus and SQLcl want.
    /// </summary>
    /// <returns>The script.</returns>
    public string GetOracleScript()
    {
        var sb = new StringBuilder();
        foreach (var breakdown in Breakdowns)
        {
            var sql = breakdown.GetSql().Trim();
            if (sql.Length == 0) continue;

            sb.AppendLine(sql.EndsWith(';') ? sql : $"{sql};");
            if (breakdown is BlockBreakdown || ScriptSplitter.IsPlSqlUnit(sql))
            {
                sb.AppendLine("/");
            }
        }

        return sb.ToString().TrimEnd();
    }

    /// <summary>
    /// Gets a summary of all queries including their types and basic composition.
    /// </summary>
    /// <returns>Summary information for each query.</returns>
    public IEnumerable<SqlServer.QuerySummary> GetQuerySummaries()
        => SqlServer.QueryCollectionAnalysisHelper.GetQuerySummaries(QueryBreakdowns);

    /// <summary>
    /// Gets the total number of selected columns across all queries.
    /// </summary>
    /// <returns>Total column count.</returns>
    public int GetTotalSelectedColumns()
        => SqlServer.QueryCollectionAnalysisHelper.GetTotalSelectedColumns(QueryBreakdowns);

    /// <summary>
    /// Gets all unique table names referenced across all queries.
    /// </summary>
    /// <remarks>
    /// This is a best-effort extraction and may not capture all table references,
    /// especially in complex subqueries or with aliasing.
    /// </remarks>
    /// <returns>List of unique table names.</returns>
    public IEnumerable<string> GetUniqueTableReferences()
        => SqlServer.QueryCollectionAnalysisHelper.GetUniqueTableReferences(QueryBreakdowns);

    /// <summary>
    /// Gets parameter usage information across all queries, with bind parameters as written (<c>:name</c>, <c>:1</c>).
    /// </summary>
    /// <returns>Parameter usage information.</returns>
    public IEnumerable<SqlServer.ParameterUsageRecord> GetParameterUsageReport()
        => SqlServer.QueryCollectionAnalysisHelper.GetParameterUsage(QueryBreakdowns)
            .Select(usage => new SqlServer.ParameterUsageRecord(
                usage.Name, usage.Value, usage.UsedInQueryCount, usage.TotalQueries, usage.UsedInQueryCount == usage.TotalQueries));

    // --- IQueryBreakdownCollectionView ---

    int SqlServer.IQueryBreakdownCollectionView.QueryCount => QueryBreakdowns.Count;
    int SqlServer.IQueryBreakdownCollectionView.UniqueParameterCount => GetAllUniqueParameters().Count();
    int SqlServer.IQueryBreakdownCollectionView.TotalSelectedColumns => GetTotalSelectedColumns();
    int SqlServer.IQueryBreakdownCollectionView.UniqueTableCount => GetUniqueTableReferences().Count();
    IReadOnlyList<SqlServer.QueryBreakdown> SqlServer.IQueryBreakdownCollectionView.QueriesForReport => QueryBreakdowns;
    IEnumerable<SqlServer.ParameterUsageRecord> SqlServer.IQueryBreakdownCollectionView.ParameterUsageRecords => GetParameterUsageReport();
}
