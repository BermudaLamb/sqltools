using System.Runtime.CompilerServices;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.SqlBreakdown.Interfaces.QueryEngine;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.SapAse;
using Analysis = SqlTools.SqlBreakdown.Utilities.QueryCollectionAnalysisHelper;
using UsageRecord = SqlTools.SqlBreakdown.Classes.ParameterUsageRecord;

namespace SqlTools.Breakdowns.SapAse;

/// <summary>
/// The statements of a SAP ASE script (#183), each broken down by <see cref="StatementBreakdown"/>, and the batches
/// its <c>go</c> lines make. The analysis methods cover its queries, which are in <see cref="QueryBreakdowns"/>; those
/// inside blocks aren't among them.
/// </summary>
public class QueryBreakdownCollection : SqlBreakdownCollection, IQueryBreakdownCollectionView
{
    // The breakdowns that start a batch after the first. One added in code starts one too.
    private readonly ConditionalWeakTable<ISqlBreakdown, object> _inBatch = [];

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
    /// Gets "go", which ends a batch in isql, in the lower case SAP's documentation writes it in.
    /// </summary>
    protected override string DefaultSeparator => "go";

    /// <summary>
    /// Gets ASE's rules for strings and comments, which are standard SQL's.
    /// </summary>
    protected override SqlTextRules TextRules => AseText.Rules;

    /// <inheritdoc />
    public int QueryCount => QueryBreakdowns.Count;

    /// <inheritdoc />
    public int UniqueParameterCount => GetAllUniqueParameters().Count();

    /// <inheritdoc />
    public int TotalSelectedColumns => Analysis.GetTotalSelectedColumns(QueryBreakdowns);

    /// <inheritdoc />
    public int UniqueTableCount => GetUniqueTableReferences().Count();

    /// <inheritdoc />
    public IReadOnlyList<IQueryBreakdown> QueriesForReport => QueryBreakdowns;

    /// <inheritdoc />
    public IEnumerable<UsageRecord> ParameterUsageRecords
        => from usage in Analysis.GetParameterUsage(QueryBreakdowns)
           let isInAll = usage.UsedInQueryCount == QueryCount
           select new UsageRecord(usage.Name, usage.Value, usage.UsedInQueryCount, QueryCount, isInAll);

    /// <summary>
    /// Splits a script into its statements, trimmed and without a closing semicolon. A <c>go</c> line ends a batch,
    /// and a statement ends where the next one starts; a word in a string, a quoted name or a comment ends none.
    /// </summary>
    /// <param name="script">The script.</param>
    /// <returns>The statements, in order.</returns>
    public static IReadOnlyList<string> SplitStatements(string script) => ScriptSplitter.Split(script).ConvertAll(statement => statement.Sql);

    /// <summary>
    /// Replaces the collection's breakdowns with those of a script's statements, and remembers its batches.
    /// </summary>
    /// <param name="script">The script.</param>
    public void ParseScript(string script)
    {
        var statements = ScriptSplitter.Split(script);
        Clear();
        _inBatch.Clear();
        for (var i = 0; i < statements.Count; i++)
        {
            var breakdown = StatementBreakdown.Parse(statements[i].Sql);
            if (i > 0 && statements[i].Batch == statements[i - 1].Batch) _inBatch.AddOrUpdate(breakdown, statements[i].Batch);
            Add(breakdown);
        }
    }

    /// <summary>
    /// Gets the collection as a SAP ASE script: the statements of a batch one after another, and a <c>go</c> line
    /// after each batch. A statement added in code is a batch of its own.
    /// </summary>
    /// <returns>The script.</returns>
    public string GetAseScript()
    {
        var lines = new List<string>();
        for (var i = 0; i < Breakdowns.Count; i++)
        {
            if (i > 0 && !_inBatch.TryGetValue(Breakdowns[i], out _)) lines.Add(DefaultSeparator);
            lines.Add(Breakdowns[i].GetSql().Trim());
        }

        if (lines.Count > 0) lines.Add(DefaultSeparator);
        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>
    /// Gets the name of every table in the queries' FROM clauses, each once, as far as their text shows.
    /// </summary>
    /// <returns>The table names.</returns>
    public IEnumerable<string> GetUniqueTableReferences() => Analysis.GetUniqueTableReferences(QueryBreakdowns);

    /// <summary>
    /// Gets a summary of each query: which clauses it has, and how many columns and parameters.
    /// </summary>
    /// <returns>The summaries, in order.</returns>
    public IEnumerable<QuerySummary> GetQuerySummaries() => Analysis.GetQuerySummaries(QueryBreakdowns);
}
