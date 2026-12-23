using System.Text;
using System.Text.RegularExpressions;
using SqlTools.Breakdowns.Redshift;
using SqlTools.Markdown.Common;

namespace SqlTools.Markdown.Redshift;

/// <summary>
/// Generates Markdown reports of an Amazon Redshift script's queries (#182): a summary, the Redshift features they use,
/// the parameters and what each query has. COPY, UNLOAD, blocks, transactions and the script's other statements aren't
/// queries, so they aren't in it.
/// </summary>
public static class QueryBreakdownCollectionGenerator
{
    private static readonly MarkdownDialectFormat Format = new()
    {
        ParameterTableLabel = PostgreSql.QueryBreakdownCollectionGenerator.FormatParameter,
        ParameterNodeLabel = PostgreSql.QueryBreakdownCollectionGenerator.FormatParameter,
        ParameterTypeName = GetParameterType,
        ParameterNodeFill = "#ede7f6",
        QueryNodeFill = "#e0f2f1",
        IncludeHavingRow = true
    };

    private static readonly Regex ListAgg = new(
        @"\bLISTAGG\s*\(.*?\)\s*WITHIN\s+GROUP\b",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    private static readonly Regex Approximate = new(
        @"\bAPPROXIMATE\s+COUNT\s*\(",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    // What Redshift adds to PostgreSQL's queries, each with whether a query has it.
    private static readonly (string Feature, Func<QueryBreakdown, bool> Has)[] Features =
    [
        ("TOP", query => query.IsTopPaging && query.IsUsingFetchClause),
        ("LISTAGG … WITHIN GROUP", query => ListAgg.IsMatch(query.SelectClause.Clause ?? string.Empty)),
        ("APPROXIMATE COUNT", query => Approximate.IsMatch(query.SelectClause.Clause ?? string.Empty)),
        ("Recursive CTE", query => query.WithClauses.Any(clause => clause.IsRecursive)),
        ("Set Operations", query => query.IsUsingSetOperationClause),
    ];

    /// <summary>
    /// Generates the whole report: the summary, the Redshift features, the parameter analysis and the query composition.
    /// </summary>
    public static string GenerateCollectionReport(QueryBreakdownCollection collection, string? title = null)
        => CollectionReportWriter.CollectionReport(title, new[]
        {
            GenerateCollectionSummary(collection),
            GenerateRedshiftFeaturesAnalysis(collection),
            GenerateParameterAnalysis(collection),
            GenerateQueryCompositionReport(collection)
        });

    /// <summary>
    /// Generates a summary section for the collection.
    /// </summary>
    public static string GenerateCollectionSummary(QueryBreakdownCollection collection)
        => CollectionMarkdownGenerator.GenerateCollectionSummary(collection);

    /// <summary>
    /// Generates a table of what Redshift adds to PostgreSQL's queries, and how many queries use each.
    /// </summary>
    public static string GenerateRedshiftFeaturesAnalysis(QueryBreakdownCollection collection)
    {
        ArgumentNullException.ThrowIfNull(collection);

        var sb = new StringBuilder();
        sb.AppendLine("## Redshift Features");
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
    /// Generates a detailed query composition report, with the Redshift features each query uses.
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
        var (open, close) = includeTransaction ? ("BEGIN", "COMMIT") : (null, null);
        return CollectionMarkdownGenerator.GenerateBatchFlowDiagram(collection, open, close);
    }

    private static void AppendFeatures(StringBuilder sb, QueryBreakdown query)
    {
        var used = Features.Where(feature => feature.Has(query)).Select(feature => feature.Feature).ToList();
        if (used.Count == 0) return;

        sb.AppendLine($"**Redshift Features:** {string.Join(", ", used)}");
        sb.AppendLine();
    }

    // The Redshift type a parameter's value has.
    private static string GetParameterType(object? value) => value switch
    {
        null => "NULL",
        bool => "BOOLEAN",
        byte or short => "SMALLINT",
        int => "INTEGER",
        long => "BIGINT",
        float => "REAL",
        double => "DOUBLE PRECISION",
        decimal => "DECIMAL",
        string => "VARCHAR",
        DateTime => "TIMESTAMP",
        DateTimeOffset => "TIMESTAMPTZ",
        _ => "UNKNOWN"
    };
}
