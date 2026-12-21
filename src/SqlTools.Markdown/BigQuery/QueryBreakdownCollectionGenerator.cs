using System.Text;
using SqlTools.Breakdowns.BigQuery;
using SqlTools.Markdown.Common;

namespace SqlTools.Markdown.BigQuery;

/// <summary>
/// Generates Markdown reports of a BigQuery script's queries (#285): a summary, the BigQuery features they use, the
/// parameters and what each query has. Blocks, transactions and the other statements of a script aren't queries, so
/// they aren't in it.
/// </summary>
public static class QueryBreakdownCollectionGenerator
{
    private static readonly MarkdownDialectFormat Format = new()
    {
        ParameterNodeLabel = FormatParameter,
        ParameterTableLabel = FormatParameter,
        ParameterTypeName = GetParameterType,
        QueryNodeFill = "#e3f2fd",
        ParameterNodeFill = "#fffde7",
        IncludeHavingRow = true
    };

    // BigQuery's own clauses, each with whether a query has it.
    private static readonly (string Feature, Func<QueryBreakdown, bool> Has)[] Features =
    [
        ("QUALIFY", query => Has(query.QualifyClause.Clause)),
        ("WINDOW", query => Has(query.WindowClause.Clause)),
        ("Set Operations", query => Has(query.SetOperationClause.Clause)),
    ];

    /// <summary>
    /// Generates the whole report: the summary, the BigQuery features, the parameter analysis and the query composition.
    /// </summary>
    public static string GenerateCollectionReport(QueryBreakdownCollection collection, string? title = null)
        => CollectionReportWriter.CollectionReport(title, new[]
        {
            GenerateCollectionSummary(collection),
            GenerateBigQueryFeaturesAnalysis(collection),
            GenerateParameterAnalysis(collection),
            GenerateQueryCompositionReport(collection)
        });

    /// <summary>
    /// Generates a summary section for the collection.
    /// </summary>
    public static string GenerateCollectionSummary(QueryBreakdownCollection collection)
        => CollectionMarkdownGenerator.GenerateCollectionSummary(collection);

    /// <summary>
    /// Generates a table of the clauses BigQuery has of its own, and how many queries use each.
    /// </summary>
    public static string GenerateBigQueryFeaturesAnalysis(QueryBreakdownCollection collection)
    {
        ArgumentNullException.ThrowIfNull(collection);

        var sb = new StringBuilder();
        sb.AppendLine("## BigQuery Features");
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
    /// Generates a detailed query composition report, with the BigQuery features each query uses.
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
        var (open, close) = includeTransaction ? ("BEGIN TRANSACTION", "COMMIT TRANSACTION") : (null, null);
        return CollectionMarkdownGenerator.GenerateBatchFlowDiagram(collection, open, close);
    }

    /// <summary>
    /// A parameter as GoogleSQL writes it: <c>@name</c>, whether or not the name has its prefix, or <c>?</c>, which has
    /// no name.
    /// </summary>
    internal static string FormatParameter(string name)
    {
        var bare = name.TrimStart('@');
        return bare == "?" ? bare : $"@{bare}";
    }

    private static bool Has(string? clause) => !string.IsNullOrWhiteSpace(clause);

    private static void AppendFeatures(StringBuilder sb, QueryBreakdown query)
    {
        var used = Features.Where(feature => feature.Has(query)).Select(feature => feature.Feature).ToList();
        if (used.Count == 0) return;

        sb.AppendLine($"**BigQuery Features:** {string.Join(", ", used)}");
        sb.AppendLine();
    }

    // The GoogleSQL type a parameter's value has.
    private static string GetParameterType(object? value) => value switch
    {
        null => "NULL",
        bool => "BOOL",
        sbyte or byte or short or int or long => "INT64",
        decimal => "NUMERIC",
        float or double => "FLOAT64",
        string => "STRING",
        DateTime => "DATETIME",
        DateTimeOffset => "TIMESTAMP",
        byte[] => "BYTES",
        _ => "UNKNOWN"
    };
}
