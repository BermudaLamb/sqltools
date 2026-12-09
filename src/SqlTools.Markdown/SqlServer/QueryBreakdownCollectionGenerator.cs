using SqlTools.Breakdowns.SqlServer;
using SqlTools.Markdown.Common;

namespace SqlTools.Markdown.SqlServer;

/// <summary>
/// Generates Markdown documentation from QueryBreakdownCollection objects.
/// Creates comprehensive reports including collection summaries, parameter analysis, and batch flow visualization.
/// </summary>
public static class QueryBreakdownCollectionGenerator
{
    private static readonly MarkdownDialectFormat Format = new()
    {
        ParameterTableLabel = Label,
        ParameterNodeLabel = Label,
        ParameterTypeName = GetParameterType,
        ParameterNodeFill = "#e1f5ff",
        QueryNodeFill = "#f3e5f5",
        IncludeHavingRow = true
    };

    /// <summary>
    /// Generates a comprehensive collection report in Markdown format.
    /// </summary>
    public static string GenerateCollectionReport(QueryBreakdownCollection collection, string? title = null)
        => CollectionMarkdownGenerator.GenerateCollectionReport(collection, Format, title);

    /// <summary>
    /// Generates a summary section for the collection.
    /// </summary>
    public static string GenerateCollectionSummary(QueryBreakdownCollection collection)
        => CollectionMarkdownGenerator.GenerateCollectionSummary(collection);

    /// <summary>
    /// Generates a parameter analysis report.
    /// </summary>
    public static string GenerateParameterAnalysis(QueryBreakdownCollection collection)
        => CollectionMarkdownGenerator.GenerateParameterAnalysis(collection, Format);

    /// <summary>
    /// Generates a Mermaid diagram showing parameter dependencies across queries.
    /// </summary>
    public static string GenerateParameterDependencyDiagram(QueryBreakdownCollection collection)
        => CollectionMarkdownGenerator.GenerateParameterDependencyDiagram(collection, Format);

    /// <summary>
    /// Generates a detailed query composition report.
    /// </summary>
    public static string GenerateQueryCompositionReport(QueryBreakdownCollection collection)
        => CollectionMarkdownGenerator.GenerateQueryCompositionReport(collection, Format);

    /// <summary>
    /// Generates a batch execution flow diagram.
    /// </summary>
    public static string GenerateBatchFlowDiagram(QueryBreakdownCollection collection, bool includeTransaction = false)
        => CollectionMarkdownGenerator.GenerateBatchFlowDiagram(
            collection,
            includeTransaction ? "BEGIN TRANSACTION" : null,
            includeTransaction ? "COMMIT TRANSACTION" : null);

    /// <summary>
    /// Shows a parameter as <c>@name</c>. Parsed names already carry the <c>@</c>, so it is added only when missing.
    /// </summary>
    internal static string Label(string name)
        => name.StartsWith('@') ? name : $"@{name}";

    /// <summary>
    /// Gets the parameter type name from a parameter value.
    /// </summary>
    private static string GetParameterType(object? value)
    {
        return value switch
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
            string => "NVARCHAR",
            DateTime => "DATETIME2",
            _ => "VARIANT"
        };
    }
}
