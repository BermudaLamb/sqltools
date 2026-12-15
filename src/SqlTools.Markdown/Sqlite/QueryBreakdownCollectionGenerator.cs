using SqlTools.Breakdowns.Sqlite;
using SqlTools.Markdown.Common;

namespace SqlTools.Markdown.Sqlite;

/// <summary>
/// Generates Markdown reports of a SQLite script's queries (#225): a summary, the parameters and what each query has.
/// </summary>
public static class QueryBreakdownCollectionGenerator
{
    private static readonly MarkdownDialectFormat Format = new()
    {
        ParameterNodeLabel = FormatParameter,
        ParameterTableLabel = FormatParameter,
        ParameterTypeName = GetParameterType,
        QueryNodeFill = "#e8eaf6",
        ParameterNodeFill = "#f1f8e9",
        IncludeHavingRow = true
    };

    /// <summary>
    /// Generates a diagram of the queries running in order, in a transaction with <paramref name="includeTransaction"/>.
    /// </summary>
    public static string GenerateBatchFlowDiagram(QueryBreakdownCollection collection, bool includeTransaction = false)
    {
        var (open, close) = includeTransaction ? ("BEGIN", "COMMIT") : (null, null);
        return CollectionMarkdownGenerator.GenerateBatchFlowDiagram(collection, open, close);
    }

    /// <summary>
    /// Generates a Mermaid diagram showing parameter dependencies across queries.
    /// </summary>
    public static string GenerateParameterDependencyDiagram(QueryBreakdownCollection collection)
        => CollectionMarkdownGenerator.GenerateParameterDependencyDiagram(collection, Format);

    /// <summary>
    /// Generates a table of the parameters, with a diagram of the queries using them.
    /// </summary>
    public static string GenerateParameterAnalysis(QueryBreakdownCollection collection)
        => CollectionMarkdownGenerator.GenerateParameterAnalysis(collection, Format);

    /// <summary>
    /// Generates a detailed query composition report.
    /// </summary>
    public static string GenerateQueryCompositionReport(QueryBreakdownCollection collection)
        => CollectionMarkdownGenerator.GenerateQueryCompositionReport(collection, Format);

    /// <summary>
    /// Generates a summary section for the collection.
    /// </summary>
    public static string GenerateCollectionSummary(QueryBreakdownCollection collection)
        => CollectionMarkdownGenerator.GenerateCollectionSummary(collection);

    /// <summary>
    /// Generates the whole report: the summary, the parameter analysis and the query composition.
    /// </summary>
    public static string GenerateCollectionReport(QueryBreakdownCollection collection, string? title = null)
        => CollectionMarkdownGenerator.GenerateCollectionReport(collection, Format, title);

    /// <summary>
    /// A parameter as SQLite writes it: as it is when it starts with <c>?</c>, <c>:</c>, <c>@</c> or <c>$</c>, and
    /// otherwise with an <c>@</c> in front.
    /// </summary>
    internal static string FormatParameter(string name) => name is ['?' or ':' or '@' or '$', ..] ? name : $"@{name}";

    // The storage class SQLite keeps a parameter's value in. It has none for dates or exact decimals, which .NET's
    // providers store as text.
    private static string GetParameterType(object? value) => value switch
    {
        null => "NULL",
        bool or sbyte or byte or short or int or long => "INTEGER",
        float or double => "REAL",
        string or decimal or DateTime => "TEXT",
        byte[] => "BLOB",
        _ => "UNKNOWN"
    };
}
