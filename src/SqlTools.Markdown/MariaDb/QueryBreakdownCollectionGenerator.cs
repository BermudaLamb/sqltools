using SqlTools.Breakdowns.MariaDb;

namespace SqlTools.Markdown.MariaDb;

/// <summary>
/// Generates Markdown reports of a MariaDB script's queries (#254), as MySQL's generator writes them: the two have the
/// same parameters and types.
/// </summary>
public static class QueryBreakdownCollectionGenerator
{
    /// <summary>
    /// Generates the whole report: the summary, the parameter analysis and the query composition.
    /// </summary>
    public static string GenerateCollectionReport(QueryBreakdownCollection collection, string? title = null)
        => MySql.QueryBreakdownCollectionGenerator.GenerateCollectionReport(collection, title);

    /// <summary>
    /// Generates a detailed query composition report.
    /// </summary>
    public static string GenerateQueryCompositionReport(QueryBreakdownCollection collection)
        => MySql.QueryBreakdownCollectionGenerator.GenerateQueryCompositionReport(collection);

    /// <summary>
    /// Generates a table of the parameters, with a diagram of the queries using them.
    /// </summary>
    public static string GenerateParameterAnalysis(QueryBreakdownCollection collection)
        => MySql.QueryBreakdownCollectionGenerator.GenerateParameterAnalysis(collection);

    /// <summary>
    /// Generates a diagram of the queries running in order, in a transaction with <paramref name="includeTransaction"/>.
    /// </summary>
    public static string GenerateBatchFlowDiagram(QueryBreakdownCollection collection, bool includeTransaction = false)
        => MySql.QueryBreakdownCollectionGenerator.GenerateBatchFlowDiagram(collection, includeTransaction);

    /// <summary>
    /// Generates a summary section for the collection.
    /// </summary>
    public static string GenerateCollectionSummary(QueryBreakdownCollection collection)
        => MySql.QueryBreakdownCollectionGenerator.GenerateCollectionSummary(collection);

    /// <summary>
    /// Generates a Mermaid diagram showing parameter dependencies across queries.
    /// </summary>
    public static string GenerateParameterDependencyDiagram(QueryBreakdownCollection collection)
        => MySql.QueryBreakdownCollectionGenerator.GenerateParameterDependencyDiagram(collection);
}
