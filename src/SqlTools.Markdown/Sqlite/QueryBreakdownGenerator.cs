using SqlTools.Breakdowns.Sqlite;

namespace SqlTools.Markdown.Sqlite;

/// <summary>
/// Generates Mermaid flowcharts of SQLite queries (#225).
/// </summary>
public static class QueryBreakdownGenerator
{
    /// <summary>
    /// Generates a Mermaid flowchart of a SQLite query. SQLite's breakdown derives from SQL Server's, so its generator draws it.
    /// </summary>
    /// <param name="queryBreakdown">The SQLite query.</param>
    /// <param name="title">Optional title for the diagram.</param>
    /// <returns>The diagram, as Markdown.</returns>
    public static string GenerateMermaidDiagram(QueryBreakdown queryBreakdown, string? title = null)
        => SqlServer.QueryBreakdownGenerator.GenerateMermaidDiagram(queryBreakdown, title);
}
