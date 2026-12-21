using SqlTools.Breakdowns.BigQuery;

namespace SqlTools.Markdown.BigQuery;

/// <summary>
/// Generates Mermaid flowcharts of BigQuery (GoogleSQL) queries (#285).
/// </summary>
public static class QueryBreakdownGenerator
{
    /// <summary>
    /// Generates a Mermaid flowchart of a BigQuery query, as SQL Server's generator draws it, with BigQuery's own clauses
    /// after HAVING: QUALIFY, WINDOW, and the queries a UNION, INTERSECT or EXCEPT adds, before the whole query's ORDER BY.
    /// </summary>
    /// <param name="queryBreakdown">The BigQuery query.</param>
    /// <param name="title">Optional title for the diagram.</param>
    /// <returns>The diagram, as Markdown.</returns>
    public static string GenerateMermaidDiagram(QueryBreakdown queryBreakdown, string? title = null)
    {
        ArgumentNullException.ThrowIfNull(queryBreakdown);
        return SqlServer.QueryBreakdownGenerator.GenerateMermaidDiagram(
            queryBreakdown,
            title,
            beforeOrderBy:
            [
                ("QUALIFY", queryBreakdown.QualifyClause.Clause),
                ("WINDOW", queryBreakdown.WindowClause.Clause),
                ("SET OPERATION", queryBreakdown.SetOperationClause.Clause),
            ],
            afterPaging: []);
    }
}
