using SqlTools.Breakdowns.MySql;
using SqlTools.Markdown.Common;

namespace SqlTools.Markdown.MySql;

/// <summary>
/// Generates Markdown reports of a MySQL script's queries (#214): a summary, the parameters and what each query has.
/// </summary>
public static class QueryBreakdownCollectionGenerator
{
    private static readonly MarkdownDialectFormat Format = new()
    {
        IncludeHavingRow = true,
        QueryNodeFill = "#fff3e0",
        ParameterNodeFill = "#e0f7fa",
        ParameterTypeName = GetParameterType,
        ParameterNodeLabel = FormatParameter,
        ParameterTableLabel = FormatParameter
    };

    /// <summary>
    /// Generates the whole report: the summary, the parameter analysis and the query composition.
    /// </summary>
    public static string GenerateCollectionReport(QueryBreakdownCollection collection, string? title = null)
        => CollectionMarkdownGenerator.GenerateCollectionReport(collection, Format, title);

    /// <summary>
    /// Generates a detailed query composition report.
    /// </summary>
    public static string GenerateQueryCompositionReport(QueryBreakdownCollection collection)
        => CollectionMarkdownGenerator.GenerateQueryCompositionReport(collection, Format);

    /// <summary>
    /// Generates a table of the parameters, with a diagram of the queries using them.
    /// </summary>
    public static string GenerateParameterAnalysis(QueryBreakdownCollection collection)
        => CollectionMarkdownGenerator.GenerateParameterAnalysis(collection, Format);

    /// <summary>
    /// Generates a diagram of the queries running in order, in a transaction with <paramref name="includeTransaction"/>.
    /// </summary>
    public static string GenerateBatchFlowDiagram(QueryBreakdownCollection collection, bool includeTransaction = false)
        => includeTransaction
            ? CollectionMarkdownGenerator.GenerateBatchFlowDiagram(collection, "START TRANSACTION", "COMMIT")
            : CollectionMarkdownGenerator.GenerateBatchFlowDiagram(collection, openLabel: null, closeLabel: null);

    /// <summary>
    /// Generates a summary section for the collection.
    /// </summary>
    public static string GenerateCollectionSummary(QueryBreakdownCollection collection)
        => CollectionMarkdownGenerator.GenerateCollectionSummary(collection);

    /// <summary>
    /// Generates a Mermaid diagram showing parameter dependencies across queries.
    /// </summary>
    public static string GenerateParameterDependencyDiagram(QueryBreakdownCollection collection)
        => CollectionMarkdownGenerator.GenerateParameterDependencyDiagram(collection, Format);

    /// <summary>
    /// A parameter as MySQL writes it: <c>@name</c>, whether or not the name has its prefix, or <c>?</c>, which has no name.
    /// </summary>
    internal static string FormatParameter(string name)
    {
        var bare = name.TrimStart('@', ':');
        return bare == "?" ? bare : $"@{bare}";
    }

    // The MySQL type a parameter's value has.
    private static string GetParameterType(object? value) => value switch
    {
        string => "VARCHAR",
        bool => "TINYINT(1)",
        sbyte or byte => "TINYINT",
        short => "SMALLINT",
        int => "INT",
        long => "BIGINT",
        decimal => "DECIMAL",
        double => "DOUBLE",
        float => "FLOAT",
        DateTime => "DATETIME",
        null => "NULL",
        _ => "UNKNOWN"
    };
}
