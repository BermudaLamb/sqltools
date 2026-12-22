using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.Redshift;
using Analysis = SqlTools.Breakdowns.SqlServer.QueryCollectionAnalysisHelper;
using UsageRecord = SqlTools.Breakdowns.SqlServer.ParameterUsageRecord;

namespace SqlTools.Breakdowns.Redshift;

/// <summary>
/// The statements of a Redshift script (#182), each broken down by <see cref="StatementBreakdown"/>. The analysis
/// methods cover its queries, which are in <see cref="QueryBreakdowns"/>; those inside blocks aren't among them.
/// </summary>
public class QueryBreakdownCollection : SqlBreakdownCollection, SqlServer.IQueryBreakdownCollectionView
{
    /// <summary>
    /// Initializes a new, empty instance of the <see cref="QueryBreakdownCollection"/> class.
    /// </summary>
    public QueryBreakdownCollection() : base()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdownCollection"/> class with breakdowns.
    /// </summary>
    /// <param name="breakdowns">The breakdowns, in order.</param>
    public QueryBreakdownCollection(IEnumerable<ISqlBreakdown> breakdowns) : base(breakdowns)
    {
    }

    /// <summary>
    /// Gets the collection's queries, in order.
    /// </summary>
    public IReadOnlyList<QueryBreakdown> QueryBreakdowns => [.. Breakdowns.OfType<QueryBreakdown>()];

    /// <summary>
    /// Gets ";", which ends a statement in Redshift: it has no GO (#239).
    /// </summary>
    protected override string DefaultSeparator => ";";

    /// <summary>
    /// Gets Redshift's rules for strings and comments, which are standard SQL's.
    /// </summary>
    protected override SqlTextRules TextRules => RedshiftText.Rules;

    /// <inheritdoc />
    public int QueryCount => QueryBreakdowns.Count;

    /// <inheritdoc />
    public int UniqueParameterCount => GetAllUniqueParameters().Count();

    /// <inheritdoc />
    public int TotalSelectedColumns => Analysis.GetTotalSelectedColumns(QueryBreakdowns);

    /// <inheritdoc />
    public int UniqueTableCount => GetUniqueTableReferences().Count();

    /// <inheritdoc />
    public IReadOnlyList<SqlServer.QueryBreakdown> QueriesForReport => QueryBreakdowns;

    /// <inheritdoc />
    public IEnumerable<UsageRecord> ParameterUsageRecords
        => from usage in Analysis.GetParameterUsage(QueryBreakdowns)
           let isInAll = usage.UsedInQueryCount == QueryCount
           select new UsageRecord(usage.Name, usage.Value, usage.UsedInQueryCount, QueryCount, isInAll);

    /// <summary>
    /// Splits a script into its statements, trimmed and without the semicolons that end them. A semicolon in a string,
    /// a comment, a $$ body or a PL/pgSQL block ends none.
    /// </summary>
    /// <param name="script">The script.</param>
    /// <returns>The statements, in order.</returns>
    public static IReadOnlyList<string> SplitStatements(string script) => ScriptSplitter.Split(script);

    /// <summary>
    /// Replaces the collection's breakdowns with those of a script's statements.
    /// </summary>
    /// <param name="script">The script.</param>
    public void ParseScript(string script)
    {
        var breakdowns = ScriptSplitter.Split(script).ConvertAll(StatementBreakdown.Parse);
        Clear();
        AddRange(breakdowns);
    }

    /// <summary>
    /// Gets the collection as a Redshift script, each statement ending with a semicolon.
    /// </summary>
    /// <returns>The script.</returns>
    public string GetRedshiftScript()
        => string.Join(Environment.NewLine, Breakdowns.Select(breakdown => RedshiftText.Terminated(breakdown.GetSql().Trim())));

    /// <summary>
    /// Gets the name of every table in the queries' FROM clauses, each once, as far as their text shows.
    /// </summary>
    /// <returns>The table names.</returns>
    public IEnumerable<string> GetUniqueTableReferences() => Analysis.GetUniqueTableReferences(QueryBreakdowns);

    /// <summary>
    /// Gets a summary of each query: which clauses it has, and how many columns and parameters.
    /// </summary>
    /// <returns>The summaries, in order.</returns>
    public IEnumerable<SqlServer.QuerySummary> GetQuerySummaries() => Analysis.GetQuerySummaries(QueryBreakdowns);
}
