using SqlTools.Breakdowns.Redshift;

namespace SqlTools.Markdown.Redshift;

/// <summary>
/// Generates Mermaid flowcharts of Amazon Redshift queries (#182).
/// </summary>
public static class QueryBreakdownGenerator
{
    /// <summary>
    /// Generates a Mermaid flowchart of a Redshift query, as SQL Server's generator draws it. A <c>SELECT TOP n</c>'s
    /// count is the query's FETCH, as LIMIT's is, and the queries a UNION, INTERSECT or EXCEPT adds come before the whole
    /// query's ORDER BY.
    /// </summary>
    /// <param name="queryBreakdown">The Redshift query.</param>
    /// <param name="title">Optional title for the diagram.</param>
    /// <returns>The diagram, as Markdown.</returns>
    public static string GenerateMermaidDiagram(QueryBreakdown queryBreakdown, string? title = null)
    {
        ArgumentNullException.ThrowIfNull(queryBreakdown);
        return SqlServer.QueryBreakdownGenerator.GenerateMermaidDiagram(queryBreakdown, title);
    }
}
