using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.SqlBreakdown.Interfaces.QueryEngine;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.MySql;
using Analysis = SqlTools.SqlBreakdown.Utilities.QueryCollectionAnalysisHelper;
using CollectionView = SqlTools.SqlBreakdown.Interfaces.QueryEngine.IQueryBreakdownCollectionView;
using UsageRecord = SqlTools.SqlBreakdown.Classes.ParameterUsageRecord;

namespace SqlTools.Breakdowns.MySql;

/// <summary>
/// MySQL-specific collection for the statements of a script (#178).
/// </summary>
/// <remarks>
/// <see cref="ParseScript"/> splits a script as the mysql client does: at each <c>;</c> outside strings, comments and
/// <c>BEGIN ... END</c>, and at the delimiter a <c>DELIMITER</c> line sets. Each statement is broken down by
/// <see cref="StatementBreakdown"/>, so the collection holds queries, INSERTs, UPDATEs, DELETEs, blocks, calls, and
/// the text of anything else. <see cref="QueryBreakdowns"/> are its queries.
/// </remarks>
public class QueryBreakdownCollection : SqlBreakdownCollection, CollectionView
{
    private const string BlockDelimiter = "//";

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdownCollection"/> class for MySQL.
    /// </summary>
    public QueryBreakdownCollection() : base()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdownCollection"/> class with initial breakdowns.
    /// </summary>
    /// <param name="breakdowns">The initial breakdowns; none when null.</param>
    public QueryBreakdownCollection(IEnumerable<ISqlBreakdown> breakdowns)
        : base(breakdowns ?? Enumerable.Empty<ISqlBreakdown>())
    {
    }

    /// <summary>
    /// Gets the collection's queries (SELECT statements), in order.
    /// </summary>
    public IReadOnlyList<QueryBreakdown> QueryBreakdowns => Breakdowns.OfType<QueryBreakdown>().ToList();

    /// <summary>
    /// Gets ";", which ends a statement in MySQL and MariaDB: they have no GO (#239).
    /// </summary>
    protected override string DefaultSeparator => ";";

    /// <summary>
    /// Gets MySQL's rules for strings and comments: a backslash in a string takes the next character with it, and
    /// <c>#</c> starts a comment.
    /// </summary>
    protected override SqlTextRules TextRules => SqlTextRules.BackslashEscapes | SqlTextRules.HashComments;

    int CollectionView.QueryCount => QueryBreakdowns.Count;

    int CollectionView.UniqueParameterCount => GetAllUniqueParameters().Count();

    int CollectionView.TotalSelectedColumns => GetTotalSelectedColumns();

    int CollectionView.UniqueTableCount => GetUniqueTableReferences().Count();

    IReadOnlyList<IQueryBreakdown> CollectionView.QueriesForReport => QueryBreakdowns;

    IEnumerable<UsageRecord> CollectionView.ParameterUsageRecords => GetParameterUsageReport();

    /// <summary>
    /// Splits a MySQL script into its statements, trimmed, without their delimiters and the <c>DELIMITER</c> lines.
    /// </summary>
    /// <param name="script">The script.</param>
    /// <returns>The statements, in order.</returns>
    public static IReadOnlyList<string> SplitStatements(string script) => ScriptSplitter.Split(script);

    /// <summary>
    /// Replaces the collection's breakdowns with the statements of <paramref name="script"/>, each broken down by
    /// <see cref="StatementBreakdown"/>.
    /// </summary>
    /// <param name="script">The script.</param>
    public void ParseScript(string script)
    {
        var statements = ReadScript(script);
        Clear();
        AddRange(statements);
    }

    /// <summary>The statements of <paramref name="script"/>, each broken down. MariaDB reads its own (#179).</summary>
    internal virtual List<ISqlBreakdown> ReadScript(string script)
        => ScriptSplitter.Split(script).ConvertAll(statement => StatementBreakdown.Parse(statement));

    /// <summary>
    /// Gets the collection as a script for the mysql client: each statement ends with <c>;</c>, and one with
    /// semicolons of its own, such as a block or a stored procedure, is written between <c>DELIMITER //</c> and
    /// <c>DELIMITER ;</c> lines and ends with <c>//</c>.
    /// </summary>
    /// <returns>The script.</returns>
    public string GetMySqlScript()
    {
        var sb = new StringBuilder();
        foreach (var sql in Breakdowns.Select(breakdown => TopLevelSql.TrimTrailingSemicolons(breakdown.GetSql().Trim())))
        {
            if (sql.Length == 0) continue;

            if (ScriptSplitter.NeedsDelimiter(sql))
            {
                sb.AppendLine($"DELIMITER {BlockDelimiter}").AppendLine($"{sql}{BlockDelimiter}").AppendLine("DELIMITER ;");
            }
            else
            {
                sb.AppendLine($"{sql};");
            }
        }

        return sb.ToString().TrimEnd();
    }

    /// <summary>
    /// Gets the total number of selected columns across all queries.
    /// </summary>
    /// <returns>Total column count.</returns>
    public int GetTotalSelectedColumns() => Analysis.GetTotalSelectedColumns(QueryBreakdowns);

    /// <summary>
    /// Gets the table names the queries' FROM clauses name, each once. This is a best-effort reading.
    /// </summary>
    /// <returns>The table names.</returns>
    public IEnumerable<string> GetUniqueTableReferences() => Analysis.GetUniqueTableReferences(QueryBreakdowns);

    /// <summary>
    /// Gets a summary of each query: its type and basic composition.
    /// </summary>
    /// <returns>Summary information for each query.</returns>
    public IEnumerable<QuerySummary> GetQuerySummaries() => Analysis.GetQuerySummaries(QueryBreakdowns);

    /// <summary>
    /// Gets how the queries use each parameter, named as written (<c>?</c>, <c>@name</c>).
    /// </summary>
    /// <returns>Parameter usage information.</returns>
    public IEnumerable<UsageRecord> GetParameterUsageReport()
    {
        var queries = QueryBreakdowns;
        return Analysis.GetParameterUsage(queries).Select(usage =>
            new UsageRecord(usage.Name, usage.Value, usage.UsedInQueryCount, queries.Count, usage.UsedInQueryCount == queries.Count));
    }
}
