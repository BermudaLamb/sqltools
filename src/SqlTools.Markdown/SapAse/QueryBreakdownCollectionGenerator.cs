using System.Text;
using SqlTools.Breakdowns.SapAse;
using SqlTools.Markdown.Common;

namespace SqlTools.Markdown.SapAse;

/// <summary>
/// Generates Markdown reports of a SAP ASE script's queries (#183): a summary, the SAP ASE features they use, the
/// parameters and what each query has. INSERT, UPDATE, DELETE, EXEC, blocks, transactions and the script's other
/// statements aren't queries, so they aren't in it.
/// </summary>
public static class QueryBreakdownCollectionGenerator
{
    private static readonly MarkdownDialectFormat Format = new()
    {
        ParameterTableLabel = SqlServer.QueryBreakdownCollectionGenerator.Label,
        ParameterNodeLabel = SqlServer.QueryBreakdownCollectionGenerator.Label,
        ParameterTypeName = GetParameterType,
        ParameterNodeFill = "#fff3e0",
        QueryNodeFill = "#e8eaf6",
        IncludeHavingRow = true
    };

    // What SAP ASE has of its own in a query, each with whether a query has it.
    private static readonly (string Feature, Func<QueryBreakdown, bool> Has)[] Features =
    [
        ("TOP", query => query.IsUsingFetchClause && !query.IsRowsLimitPaging && !query.IsUsingOffsetClause),
        ("ROWS LIMIT", query => query.IsUsingFetchClause && (query.IsRowsLimitPaging || query.IsUsingOffsetClause)),
        ("COMPUTE", query => query.IsUsingComputeClause),
        ("Old Outer Joins (*= and =*)", query => query.Notes.Any(note => note.Contains("*=", StringComparison.Ordinal))),
        ("Query Options", query => query.IsUsingOptionsClause),
        ("Set Operations", query => query.IsUsingSetOperationClause),
    ];

    /// <summary>
    /// Generates the whole report: the summary, the SAP ASE features, the parameter analysis and the query composition.
    /// </summary>
    public static string GenerateCollectionReport(QueryBreakdownCollection collection, string? title = null)
        => CollectionReportWriter.CollectionReport(title, new[]
        {
            GenerateCollectionSummary(collection),
            GenerateSapAseFeaturesAnalysis(collection),
            GenerateParameterAnalysis(collection),
            GenerateQueryCompositionReport(collection)
        });

    /// <summary>
    /// Generates a summary section for the collection.
    /// </summary>
    public static string GenerateCollectionSummary(QueryBreakdownCollection collection)
        => CollectionMarkdownGenerator.GenerateCollectionSummary(collection);

    /// <summary>
    /// Generates a table of what SAP ASE has of its own in a query, and how many queries use each: TOP and ROWS LIMIT
    /// paging, COMPUTE, the old outer joins, the options (such as FOR UPDATE, AT ISOLATION or PLAN) and set operations.
    /// </summary>
    public static string GenerateSapAseFeaturesAnalysis(QueryBreakdownCollection collection)
    {
        ArgumentNullException.ThrowIfNull(collection);

        var sb = new StringBuilder();
        sb.AppendLine("## SAP ASE Features");
        sb.AppendLine();
        sb.AppendLine("| Feature | Used | Count |");
        sb.AppendLine("|---------|------|-------|");
        foreach (var (feature, has) in Features)
        {
            var count = collection.QueryBreakdowns.Count(has);
            sb.AppendLine($"| {feature} | {(count > 0 ? "✓ Yes" : "✗ No")} | {count} |");
        }

        return sb.ToString();
    }

    /// <summary>
    /// Generates a table of the parameters, with a diagram of the queries using them.
    /// </summary>
    public static string GenerateParameterAnalysis(QueryBreakdownCollection collection)
        => CollectionMarkdownGenerator.GenerateParameterAnalysis(collection, Format);

    /// <summary>
    /// Generates a Mermaid diagram showing parameter dependencies across queries.
    /// </summary>
    public static string GenerateParameterDependencyDiagram(QueryBreakdownCollection collection)
        => CollectionMarkdownGenerator.GenerateParameterDependencyDiagram(collection, Format);

    /// <summary>
    /// Generates a detailed query composition report, with the SAP ASE features each query uses.
    /// </summary>
    public static string GenerateQueryCompositionReport(QueryBreakdownCollection collection)
    {
        ArgumentNullException.ThrowIfNull(collection);
        return CollectionReportWriter.QueryCompositionReport(collection.QueryBreakdowns, Format, AppendFeatures);
    }

    /// <summary>
    /// Generates a diagram of the queries running in order, in a transaction with <paramref name="includeTransaction"/>.
    /// </summary>
    public static string GenerateBatchFlowDiagram(QueryBreakdownCollection collection, bool includeTransaction = false)
    {
        var (open, close) = includeTransaction ? ("BEGIN TRAN", "COMMIT TRAN") : (null, null);
        return CollectionMarkdownGenerator.GenerateBatchFlowDiagram(collection, open, close);
    }

    private static void AppendFeatures(StringBuilder sb, QueryBreakdown query)
    {
        var used = Features.Where(feature => feature.Has(query)).Select(feature => feature.Feature).ToList();
        if (used.Count == 0) return;

        sb.AppendLine($"**SAP ASE Features:** {string.Join(", ", used)}");
        sb.AppendLine();
    }

    // The SAP ASE type a parameter's value has.
    private static string GetParameterType(object? value) => value switch
    {
        null => "NULL",
        bool => "BIT",
        byte => "TINYINT",
        short => "SMALLINT",
        int => "INT",
        long => "BIGINT",
        float => "REAL",
        double => "FLOAT",
        decimal => "DECIMAL",
        string => "VARCHAR",
        DateTime => "DATETIME",
        _ => "UNKNOWN"
    };
}
