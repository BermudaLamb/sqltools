using System.Runtime.CompilerServices;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.SqlBreakdown.Interfaces.QueryEngine;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.SqlAnywhere;
using Analysis = SqlTools.SqlBreakdown.Utilities.QueryCollectionAnalysisHelper;
using UsageRecord = SqlTools.SqlBreakdown.Classes.ParameterUsageRecord;

namespace SqlTools.Breakdowns.SqlAnywhere;

/// <summary>
/// The statements of a SQL Anywhere script (#184), each broken down by <see cref="StatementBreakdown"/>, and the
/// batches its <c>go</c> lines make. The <see cref="Syntax"/> decides how it's split: at semicolons in Watcom SQL, and
/// where each statement starts in Transact-SQL. The analysis methods cover its queries, which are in
/// <see cref="QueryBreakdowns"/>; those inside blocks aren't among them.
/// </summary>
public class QueryBreakdownCollection : SqlBreakdownCollection, IQueryBreakdownCollectionView
{
    private const string Go = "go";

    // The breakdowns that start a batch after the first. One added in code starts one too.
    private readonly ConditionalWeakTable<ISqlBreakdown, object> _inBatch = [];

    /// <summary>
    /// Initializes a new, empty instance of the <see cref="QueryBreakdownCollection"/> class, for Watcom SQL.
    /// </summary>
    public QueryBreakdownCollection() : this(SqlAnywhereSyntax.Watcom)
    {
    }

    /// <summary>
    /// Initializes a new, empty instance of the <see cref="QueryBreakdownCollection"/> class, for a dialect.
    /// </summary>
    /// <param name="syntax">Watcom SQL or Transact-SQL.</param>
    public QueryBreakdownCollection(SqlAnywhereSyntax syntax) : base()
    {
        Syntax = syntax;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdownCollection"/> class with breakdowns, for Watcom SQL.
    /// </summary>
    /// <param name="breakdowns">The breakdowns, in order.</param>
    public QueryBreakdownCollection(IEnumerable<ISqlBreakdown> breakdowns) : base(breakdowns)
    {
    }

    /// <summary>
    /// Gets the dialect the collection's scripts are read and written in.
    /// </summary>
    public SqlAnywhereSyntax Syntax { get; }

    /// <summary>
    /// Gets the collection's queries, in order.
    /// </summary>
    public IReadOnlyList<QueryBreakdown> QueryBreakdowns => [.. Breakdowns.OfType<QueryBreakdown>()];

    /// <summary>
    /// Gets what ends a statement: ";" in Watcom SQL, and "go", which ends a batch in dbisql, in Transact-SQL.
    /// </summary>
    protected override string DefaultSeparator => Syntax == SqlAnywhereSyntax.Watcom ? ";" : Go;

    /// <summary>
    /// Gets SQL Anywhere's rules for strings and comments, which are standard SQL's.
    /// </summary>
    protected override SqlTextRules TextRules => SaText.Rules;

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
    /// Splits a script into its statements, trimmed and without a closing semicolon. A <c>go</c> line ends a batch;
    /// in Watcom SQL a statement ends at a semicolon outside its blocks, and in Transact-SQL where the next one starts.
    /// A word in a string, a quoted name or a comment ends none.
    /// </summary>
    /// <param name="script">The script.</param>
    /// <param name="syntax">The dialect it's written in: Watcom SQL, the default, or Transact-SQL.</param>
    /// <returns>The statements, in order.</returns>
    public static IReadOnlyList<string> SplitStatements(string script, SqlAnywhereSyntax syntax = SqlAnywhereSyntax.Watcom)
        => ScriptSplitter.Split(script, syntax).ConvertAll(statement => statement.Sql);

    /// <summary>
    /// Replaces the collection's breakdowns with those of a script's statements, read in the collection's
    /// <see cref="Syntax"/>, and remembers its batches.
    /// </summary>
    /// <param name="script">The script.</param>
    public void ParseScript(string script)
    {
        var statements = ScriptSplitter.Split(script, Syntax);
        Clear();
        _inBatch.Clear();
        for (var i = 0; i < statements.Count; i++)
        {
            var breakdown = StatementBreakdown.Parse(statements[i].Sql, Syntax);
            if (i > 0 && statements[i].Batch == statements[i - 1].Batch) _inBatch.AddOrUpdate(breakdown, statements[i].Batch);
            Add(breakdown);
        }
    }

    /// <summary>
    /// Gets the collection as a SQL Anywhere script. In Watcom SQL each statement ends with a semicolon, and a
    /// <c>go</c> line comes between batches; in Transact-SQL the statements of a batch come one after another, and a
    /// <c>go</c> line after each batch. A statement added in code is a batch of its own.
    /// </summary>
    /// <returns>The script.</returns>
    public string GetScript()
    {
        var isWatcom = Syntax == SqlAnywhereSyntax.Watcom;
        var lines = new List<string>();
        for (var i = 0; i < Breakdowns.Count; i++)
        {
            if (i > 0 && !_inBatch.TryGetValue(Breakdowns[i], out _)) lines.Add(Go);

            var sql = Breakdowns[i].GetSql().Trim();
            lines.Add(isWatcom ? SqlUtils.TerminateStatement(sql, SaText.Rules) : sql);
        }

        if (lines.Count > 0 && !isWatcom) lines.Add(Go);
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
