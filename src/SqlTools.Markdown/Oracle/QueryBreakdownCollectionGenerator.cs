using SqlTools.Breakdowns.Oracle;
using SqlTools.Markdown.Common;

namespace SqlTools.Markdown.Oracle;

/// <summary>
/// Generates Markdown reports of an Oracle script's queries (#204): a summary, the bind parameters and what each query has.
/// </summary>
public static class QueryBreakdownCollectionGenerator
{
    private static readonly MarkdownDialectFormat Format = new()
    {
        ParameterTableLabel = FormatParameter,
        ParameterNodeLabel = FormatParameter,
        ParameterTypeName = GetParameterType,
        ParameterNodeFill = "#fce4ec",
        QueryNodeFill = "#fff8e1",
        IncludeHavingRow = true
    };

    /// <summary>
    /// Generates the whole report: the summary, the parameter analysis and the query composition.
    /// </summary>
    public static string GenerateCollectionReport(QueryBreakdownCollection collection, string? title = null)
        => CollectionMarkdownGenerator.GenerateCollectionReport(collection, Format, title);

    /// <summary>
    /// Generates a summary section for the collection.
    /// </summary>
    public static string GenerateCollectionSummary(QueryBreakdownCollection collection)
        => CollectionMarkdownGenerator.GenerateCollectionSummary(collection);

    /// <summary>
    /// Generates a diagram of the queries running in order. Oracle starts a transaction by itself, so
    /// <paramref name="includeCommit"/> adds only the COMMIT that ends it.
    /// </summary>
    public static string GenerateBatchFlowDiagram(QueryBreakdownCollection collection, bool includeCommit = false)
        => CollectionMarkdownGenerator.GenerateBatchFlowDiagram(collection, openLabel: null, closeLabel: includeCommit ? "COMMIT" : null);

    /// <summary>
    /// Generates a table of the bind parameters, with a diagram of the queries using them.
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
    /// A parameter as Oracle binds it, <c>:name</c> or <c>:1</c>, whether or not the name has its prefix.
    /// </summary>
    internal static string FormatParameter(string name) => $":{name.TrimStart(':', '@')}";

    // The Oracle type a parameter's value binds as. Oracle SQL before 23ai has no BOOLEAN.
    private static string GetParameterType(object? value) => value switch
    {
        null => "NULL",
        bool => "NUMBER(1)",
        byte or short or int or long or decimal => "NUMBER",
        float => "BINARY_FLOAT",
        double => "BINARY_DOUBLE",
        string => "VARCHAR2",
        DateTime => "TIMESTAMP",
        _ => "UNKNOWN"
    };
}
