using SqlTools.Breakdowns.MySql;

namespace SqlTools.Markdown.MySql;

/// <summary>
/// Generates Mermaid flowcharts of MySQL queries (#214).
/// </summary>
public static class QueryBreakdownGenerator
{
    /// <summary>
    /// Generates a Mermaid flowchart of a MySQL query. MySQL's breakdown derives from SQL Server's, so its generator draws it.
    /// </summary>
    /// <param name="queryBreakdown">The MySQL query.</param>
    /// <param name="title">Optional title for the diagram.</param>
    /// <returns>The diagram, as Markdown.</returns>
    public static string GenerateMermaidDiagram(QueryBreakdown queryBreakdown, string? title = null)
        => SqlServer.QueryBreakdownGenerator.GenerateMermaidDiagram(queryBreakdown, title);
}
