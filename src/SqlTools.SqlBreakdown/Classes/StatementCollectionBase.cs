using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.SqlBreakdown.Interfaces.QueryEngine;
using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.SqlBreakdown.Classes;

/// <summary>
/// Base for a dialect's collection of the statements of a script (#327): its queries, INSERTs, UPDATEs, blocks and
/// the text of anything else, each an <see cref="ISqlBreakdown"/>. The breakdowns that are
/// <typeparamref name="TQuery"/> are its queries, which the analysis methods and the
/// <see cref="IQueryBreakdownCollectionView"/> members cover.
/// </summary>
/// <typeparam name="TQuery">The dialect's query breakdown type.</typeparam>
/// <remarks>
/// A dialect says how a script is split and broken down (<see cref="ReadScript"/>) and how its statements are written
/// back (<see cref="GetScript"/>); the rest is the same for every dialect.
/// </remarks>
public abstract class StatementCollectionBase<TQuery> : SqlBreakdownCollection, IQueryBreakdownCollectionView
    where TQuery : class, IQueryBreakdown
{
    /// <summary>
    /// Initializes a new, empty instance.
    /// </summary>
    protected StatementCollectionBase() : base()
    {
    }

    /// <summary>
    /// Initializes a new instance with breakdowns.
    /// </summary>
    /// <param name="breakdowns">The breakdowns, in order; none when null.</param>
    protected StatementCollectionBase(IEnumerable<ISqlBreakdown> breakdowns)
        : base(breakdowns ?? Enumerable.Empty<ISqlBreakdown>())
    {
    }

    /// <summary>
    /// Gets the collection's queries, in order: the breakdowns that are <typeparamref name="TQuery"/>. Those inside
    /// blocks aren't among them.
    /// </summary>
    public IReadOnlyList<TQuery> QueryBreakdowns => [.. Breakdowns.OfType<TQuery>()];

    /// <inheritdoc />
    public int QueryCount => QueryBreakdowns.Count;

    /// <inheritdoc />
    public int UniqueParameterCount => GetAllUniqueParameters().Count();

    /// <inheritdoc />
    public int TotalSelectedColumns => GetTotalSelectedColumns();

    /// <inheritdoc />
    public int UniqueTableCount => GetUniqueTableReferences().Count();

    /// <inheritdoc />
    public IReadOnlyList<IQueryBreakdown> QueriesForReport => QueryBreakdowns;

    /// <inheritdoc />
    public IEnumerable<ParameterUsageRecord> ParameterUsageRecords => GetParameterUsageReport();

    /// <summary>
    /// Replaces the collection's breakdowns with those of a script's statements. The script is read before the
    /// breakdowns are cleared, so one that can't be read leaves them as they were.
    /// </summary>
    /// <param name="script">The script.</param>
    public virtual void ParseScript(string script)
    {
        var breakdowns = ReadScript(script).ToList();
        Clear();
        AddRange(breakdowns);
    }

    /// <summary>
    /// Gets the collection as a script in the dialect, each statement written as its tools want it.
    /// </summary>
    /// <returns>The script.</returns>
    public abstract string GetScript();

    /// <summary>
    /// Gets the number of columns the queries select.
    /// </summary>
    /// <returns>The total.</returns>
    public int GetTotalSelectedColumns() => QueryCollectionAnalysisHelper.GetTotalSelectedColumns(QueryBreakdowns);

    /// <summary>
    /// Gets the name of every table in the queries' FROM clauses, each once, as far as their text shows.
    /// </summary>
    /// <returns>The table names.</returns>
    public IEnumerable<string> GetUniqueTableReferences()
        => QueryCollectionAnalysisHelper.GetUniqueTableReferences(QueryBreakdowns);

    /// <summary>
    /// Gets a summary of each query: which clauses it has, and how many columns and parameters.
    /// </summary>
    /// <returns>The summaries, in order.</returns>
    public IEnumerable<QuerySummary> GetQuerySummaries() => QueryCollectionAnalysisHelper.GetQuerySummaries(QueryBreakdowns);

    /// <summary>
    /// Gets the parameters the queries use, named as written, and how many queries use each.
    /// </summary>
    /// <returns>One record per parameter.</returns>
    public IEnumerable<ParameterUsageRecord> GetParameterUsageReport()
        => from usage in QueryCollectionAnalysisHelper.GetParameterUsage(QueryBreakdowns)
           select new ParameterUsageRecord(
               usage.Name, usage.Value, usage.UsedInQueryCount, usage.TotalQueries, usage.UsedInQueryCount == usage.TotalQueries);

    /// <summary>
    /// Splits a script into its statements as the dialect's tools do, and breaks each down.
    /// </summary>
    /// <param name="script">The script.</param>
    /// <returns>The breakdowns, in order.</returns>
    protected abstract IEnumerable<ISqlBreakdown> ReadScript(string script);
}
