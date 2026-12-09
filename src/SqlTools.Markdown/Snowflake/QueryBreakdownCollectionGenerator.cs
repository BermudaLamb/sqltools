using System.Text;
using SqlTools.Breakdowns.Snowflake;
using SqlTools.Markdown.Common;

namespace SqlTools.Markdown.Snowflake;

/// <summary>
/// Generates Markdown documentation from QueryBreakdownCollection objects for Snowflake.
/// Creates comprehensive reports including collection summaries, parameter analysis, and batch flow visualization
/// with Snowflake-specific features.
/// </summary>
public static class QueryBreakdownCollectionGenerator
{
    private static readonly MarkdownDialectFormat Format = new()
    {
        ParameterTableLabel = name => $":{Bare(name)} / @{Bare(name)}",
        ParameterNodeLabel = name => $":{Bare(name)}",
        ParameterTypeName = GetParameterType,
        ParameterNodeFill = "#e0f2f1",
        QueryNodeFill = "#f1f8e9",
        IncludeHavingRow = false
    };

    /// <summary>
    /// Generates a comprehensive collection report in Markdown format with Snowflake-specific information.
    /// </summary>
    public static string GenerateCollectionReport(QueryBreakdownCollection collection, string? title = null)
        => CollectionReportWriter.CollectionReport(title, new[]
        {
            GenerateCollectionSummary(collection),
            GenerateSnowflakeFeaturesAnalysis(collection),
            GenerateParameterAnalysis(collection),
            GenerateQueryCompositionReport(collection)
        });

    /// <summary>
    /// Generates a summary section for the collection.
    /// </summary>
    public static string GenerateCollectionSummary(QueryBreakdownCollection collection)
        => CollectionMarkdownGenerator.GenerateCollectionSummary(collection);

    /// <summary>
    /// Generates a Snowflake-specific features analysis section.
    /// </summary>
    public static string GenerateSnowflakeFeaturesAnalysis(QueryBreakdownCollection collection)
    {
        var sb = new StringBuilder();
        sb.AppendLine("## Snowflake Features");
        sb.AppendLine();

        var queriesWithStages = collection.WhereUseStageReference().ToList();
        var queriesWithSemiStructured = collection.WhereUseSemiStructuredData().ToList();

        sb.AppendLine("| Feature | Used | Count |");
        sb.AppendLine("|---------|------|-------|");
        sb.AppendLine($"| Stage References | {FormatFeaturePresence(queriesWithStages.Count > 0)} | {queriesWithStages.Count} |");
        sb.AppendLine($"| Semi-Structured Data | {FormatFeaturePresence(queriesWithSemiStructured.Count > 0)} | {queriesWithSemiStructured.Count} |");

        return sb.ToString();
    }

    /// <summary>
    /// Generates a parameter analysis report with Snowflake parameter syntax support.
    /// </summary>
    public static string GenerateParameterAnalysis(QueryBreakdownCollection collection)
        => CollectionMarkdownGenerator.GenerateParameterAnalysis(collection, Format);

    /// <summary>
    /// Generates a Mermaid diagram showing parameter dependencies across queries.
    /// </summary>
    public static string GenerateParameterDependencyDiagram(QueryBreakdownCollection collection)
        => CollectionMarkdownGenerator.GenerateParameterDependencyDiagram(collection, Format);

    /// <summary>
    /// Generates a detailed query composition report with Snowflake-specific information.
    /// </summary>
    public static string GenerateQueryCompositionReport(QueryBreakdownCollection collection)
    {
        var stageQueries = collection.WhereUseStageReference().ToList();
        var semiStructured = collection.WhereUseSemiStructuredData().ToList();

        return CollectionReportWriter.QueryCompositionReport(
            collection.QueryBreakdowns,
            Format,
            (sb, query) => AppendSnowflakeFeatures(sb, query, stageQueries, semiStructured));
    }

    /// <summary>
    /// Generates a batch execution flow diagram for Snowflake.
    /// </summary>
    public static string GenerateBatchFlowDiagram(QueryBreakdownCollection collection, bool includeSessionSetup = false)
        => CollectionMarkdownGenerator.GenerateBatchFlowDiagram(
            collection,
            includeSessionSetup ? "Session Setup" : null,
            closeLabel: null);

    /// <summary>
    /// Appends Snowflake-specific feature information for a query.
    /// </summary>
    private static void AppendSnowflakeFeatures(StringBuilder sb, QueryBreakdown query, List<QueryBreakdown> stageQueries, List<QueryBreakdown> semiStructured)
    {
        if (stageQueries.Contains(query))
        {
            sb.AppendLine("**Snowflake Features:** Stage References");
            sb.AppendLine();
        }

        if (semiStructured.Contains(query))
        {
            sb.AppendLine("**Snowflake Features:** Semi-Structured Data");
            sb.AppendLine();
        }
    }

    /// <summary>
    /// Formats feature presence as Yes/No with checkmark/cross.
    /// </summary>
    private static string FormatFeaturePresence(bool isPresent)
        => isPresent ? "✓ Yes" : "✗ No";

    /// <summary>
    /// A parameter name without its <c>:</c> or <c>@</c>, which parsed names carry, so a label adds exactly one.
    /// </summary>
    internal static string Bare(string name)
        => name.TrimStart(':', '@');

    /// <summary>
    /// Gets the parameter type name from a parameter value using Snowflake types.
    /// </summary>
    private static string GetParameterType(object? value)
    {
        return value switch
        {
            null => "NULL",
            bool => "BOOLEAN",
            byte or short or int or long => "NUMBER",
            float or double or decimal => "FLOAT",
            string => "VARCHAR",
            DateTime => "TIMESTAMP",
            _ => "VARIANT"
        };
    }
}
