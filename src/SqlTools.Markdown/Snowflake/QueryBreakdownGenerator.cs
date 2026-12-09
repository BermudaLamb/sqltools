using SqlTools.Breakdowns.Snowflake;

namespace SqlTools.Markdown.Snowflake;

/// <summary>
/// Generates Mermaid diagram markdown from Snowflake SQL QueryBreakdown objects.
/// Creates flowchart visualizations showing the query structure and flow.
/// </summary>
public static class QueryBreakdownGenerator
{
    /// <summary>
    /// Generates a Mermaid flowchart diagram from a Snowflake QueryBreakdown.
    /// </summary>
    /// <param name="queryBreakdown">The Snowflake QueryBreakdown to visualize.</param>
    /// <param name="title">Optional title for the diagram.</param>
    /// <returns>A string containing the Mermaid markdown diagram.</returns>
    public static string GenerateMermaidDiagram(QueryBreakdown queryBreakdown, string? title = null)
    {
        // Since Snowflake.QueryBreakdown inherits from SqlServer.QueryBreakdown,
        // we can use the base generator which works with the shared properties
        return SqlServer.QueryBreakdownGenerator.GenerateMermaidDiagram(queryBreakdown, title);
    }
}
