using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.Statements.Sqlite;
using Analysis = SqlTools.Breakdowns.SqlServer.QueryCollectionAnalysisHelper;
using IView = SqlTools.Breakdowns.SqlServer.IQueryBreakdownCollectionView;
using ParameterUsage = SqlTools.Breakdowns.SqlServer.ParameterUsageRecord;

namespace SqlTools.Breakdowns.Sqlite;

/// <summary>
/// The statements of a SQLite script (#180), each broken down by <see cref="StatementBreakdown"/>.
/// <see cref="QueryBreakdowns"/> are its queries, which the analysis methods cover.
/// </summary>
public class QueryBreakdownCollection : SqlBreakdownCollection, IView
{
    /// <summary>
    /// Initializes a new, empty instance of the <see cref="QueryBreakdownCollection"/> class.
    /// </summary>
    public QueryBreakdownCollection() : base()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdownCollection"/> class with initial breakdowns.
    /// </summary>
    /// <param name="breakdowns">The breakdowns, or null for none.</param>
    public QueryBreakdownCollection(IEnumerable<ISqlBreakdown> breakdowns)
        : base(breakdowns ?? Enumerable.Empty<ISqlBreakdown>())
    {
    }

    /// <summary>
    /// Gets the collection's queries, in order.
    /// </summary>
    public IReadOnlyList<QueryBreakdown> QueryBreakdowns => Breakdowns.OfType<QueryBreakdown>().ToList();

    /// <summary>
    /// Gets ";", which ends a statement in SQLite: it has no GO (#239).
    /// </summary>
    protected override string DefaultSeparator => ";";

    /// <summary>
    /// Splits a script into its statements, trimmed and without the semicolons that end them. A semicolon in a
    /// string, a comment or a trigger's body ends none.
    /// </summary>
    /// <param name="script">The script.</param>
    /// <returns>The statements, in order.</returns>
    public static IReadOnlyList<string> SplitStatements(string script) => ScriptSplitter.Split(script);

    /// <summary>
    /// Replaces the collection's breakdowns with those of the script's statements.
    /// </summary>
    /// <param name="script">The script.</param>
    public void ParseScript(string script)
    {
        var statements = SplitStatements(script);
        Clear();
        AddRange(statements.Select(StatementBreakdown.Parse));
    }

    /// <summary>
    /// Gets the collection as a SQLite script, each statement ending with a semicolon.
    /// </summary>
    /// <returns>The script.</returns>
    public string GetSqliteScript()
        => string.Join(
            Environment.NewLine,
            Breakdowns.Select(breakdown => breakdown.GetSql().Trim()).Where(SqliteText.HasCode).Select(SqliteParsing.Terminated));

    /// <summary>
    /// Gets the parameters the queries use, named as written, and how many queries use each.
    /// </summary>
    /// <returns>One record per parameter.</returns>
    public IEnumerable<ParameterUsage> GetParameterUsageReport()
    {
        foreach (var (name, value, used, total) in Analysis.GetParameterUsage(QueryBreakdowns))
        {
            yield return new ParameterUsage(name, value, used, total, used == total);
        }
    }

    /// <summary>
    /// Gets the name of every table the queries read, each once, as far as their FROM clauses show.
    /// </summary>
    /// <returns>The table names.</returns>
    public IEnumerable<string> GetUniqueTableReferences() => Analysis.GetUniqueTableReferences(QueryBreakdowns);

    /// <summary>
    /// Gets the number of columns the queries select.
    /// </summary>
    /// <returns>The total.</returns>
    public int GetTotalSelectedColumns() => Analysis.GetTotalSelectedColumns(QueryBreakdowns);

    /// <summary>
    /// Gets a summary of each query: which clauses it has, and how many columns and parameters.
    /// </summary>
    /// <returns>The summaries, in order.</returns>
    public IEnumerable<SqlServer.QuerySummary> GetQuerySummaries() => Analysis.GetQuerySummaries(QueryBreakdowns);

    IReadOnlyList<SqlServer.QueryBreakdown> IView.QueriesForReport => QueryBreakdowns;

    IEnumerable<ParameterUsage> IView.ParameterUsageRecords => GetParameterUsageReport();

    int IView.UniqueTableCount => GetUniqueTableReferences().Count();

    int IView.TotalSelectedColumns => GetTotalSelectedColumns();

    int IView.UniqueParameterCount => GetAllUniqueParameters().Count();

    int IView.QueryCount => QueryBreakdowns.Count;
}
