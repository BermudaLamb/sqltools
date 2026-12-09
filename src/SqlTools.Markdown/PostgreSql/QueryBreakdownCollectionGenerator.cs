using SqlTools.Breakdowns.PostgreSql;
using SqlTools.Markdown.Common;

namespace SqlTools.Markdown.PostgreSql;

/// <summary>
/// Generates Markdown documentation from QueryBreakdownCollection objects for PostgreSQL.
/// Creates comprehensive reports including collection summaries, parameter analysis, and batch flow visualization
/// with PostgreSQL-specific features.
/// </summary>
public static class QueryBreakdownCollectionGenerator
{
    private static readonly MarkdownDialectFormat Format = new()
    {
        ParameterTableLabel = FormatParameter,
        ParameterNodeLabel = FormatParameter,
        ParameterTypeName = GetParameterType,
        ParameterNodeFill = "#e8f5e9",
        QueryNodeFill = "#fff3e0",
        IncludeHavingRow = true
    };

    /// <summary>
    /// Generates a comprehensive collection report in Markdown format with PostgreSQL-specific information.
    /// </summary>
    public static string GenerateCollectionReport(QueryBreakdownCollection collection, string? title = null)
        => CollectionMarkdownGenerator.GenerateCollectionReport(collection, Format, title);

    /// <summary>
    /// Generates a summary section for the collection.
    /// </summary>
    public static string GenerateCollectionSummary(QueryBreakdownCollection collection)
        => CollectionMarkdownGenerator.GenerateCollectionSummary(collection);

    /// <summary>
    /// Generates a parameter analysis report with PostgreSQL parameter syntax support.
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
    /// Generates a batch execution flow diagram for PostgreSQL.
    /// </summary>
    public static string GenerateBatchFlowDiagram(QueryBreakdownCollection collection, bool includeTransaction = false)
        => CollectionMarkdownGenerator.GenerateBatchFlowDiagram(
            collection,
            includeTransaction ? "BEGIN" : null,
            includeTransaction ? "COMMIT" : null);

    /// <summary>
    /// Formats a parameter using PostgreSQL syntax: <c>$n</c> for positional, <c>:name</c> for named.
    /// Parsed names already carry their prefix (<c>$1</c>, <c>:name</c>, <c>@name</c>) and are shown as they are.
    /// </summary>
    internal static string FormatParameter(string name)
    {
        if (name.Length > 0 && name[0] is '$' or ':' or '@')
        {
            return name;
        }
        return int.TryParse(name, out _) ? $"${name}" : $":{name}";
    }

    /// <summary>
    /// Gets the parameter type name from a parameter value using PostgreSQL types.
    /// </summary>
    private static string GetParameterType(object? value)
    {
        return value switch
        {
            null => "NULL",
            bool => "BOOLEAN",
            byte or short => "SMALLINT",
            int => "INTEGER",
            long => "BIGINT",
            float => "REAL",
            double => "DOUBLE PRECISION",
            decimal => "NUMERIC",
            string => "TEXT",
            DateTime => "TIMESTAMP",
            _ => "UNKNOWN"
        };
    }
}
