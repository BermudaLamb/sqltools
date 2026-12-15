using SqlTools.Breakdowns.Oracle;

namespace SqlTools.Markdown.Oracle;

/// <summary>
/// Generates Mermaid flowcharts of Oracle queries (#204).
/// </summary>
public static class QueryBreakdownGenerator
{
    /// <summary>
    /// Generates a Mermaid flowchart of an Oracle query. Oracle's breakdown derives from SQL Server's, so its generator draws it.
    /// </summary>
    /// <param name="queryBreakdown">The Oracle query.</param>
    /// <param name="title">Optional title for the diagram.</param>
    /// <returns>The diagram, as Markdown.</returns>
    public static string GenerateMermaidDiagram(QueryBreakdown queryBreakdown, string? title = null)
        => SqlServer.QueryBreakdownGenerator.GenerateMermaidDiagram(queryBreakdown, title);
}
