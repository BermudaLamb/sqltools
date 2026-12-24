using SqlTools.Breakdowns.SapAse;

namespace SqlTools.Markdown.SapAse;

/// <summary>
/// Generates Mermaid flowcharts of SAP ASE (formerly Sybase ASE) queries (#183).
/// </summary>
public static class QueryBreakdownGenerator
{
    /// <summary>
    /// Generates a Mermaid flowchart of a SAP ASE query, as SQL Server's generator draws it. A <c>SELECT TOP n</c>'s
    /// count is the query's FETCH, as <c>ROWS LIMIT n</c>'s is, and ASE's own clauses come after the paging: COMPUTE,
    /// then the options, such as <c>FOR UPDATE</c>, <c>AT ISOLATION</c> or <c>PLAN '...'</c>.
    /// </summary>
    /// <param name="queryBreakdown">The SAP ASE query.</param>
    /// <param name="title">Optional title for the diagram.</param>
    /// <returns>The diagram, as Markdown.</returns>
    public static string GenerateMermaidDiagram(QueryBreakdown queryBreakdown, string? title = null)
    {
        ArgumentNullException.ThrowIfNull(queryBreakdown);
        return SqlServer.QueryBreakdownGenerator.GenerateMermaidDiagram(
            queryBreakdown,
            title,
            beforeOrderBy: [("SET OPERATION", queryBreakdown.SetOperationClause.Clause)],
            afterPaging:
            [
                ("COMPUTE", queryBreakdown.ComputeClause.Clause),
                ("OPTIONS", queryBreakdown.OptionsClause.Clause),
            ]);
    }
}
