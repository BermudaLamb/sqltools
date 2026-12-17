using SqlTools.Breakdowns.MariaDb;

namespace SqlTools.Markdown.MariaDb;

/// <summary>
/// Generates Mermaid flowcharts of MariaDB queries (#254).
/// </summary>
public static class QueryBreakdownGenerator
{
    /// <summary>
    /// Generates a Mermaid flowchart of a MariaDB query, as SQL Server's generator draws it, with MariaDB's own clauses:
    /// the set operations before ORDER BY, and ROWS EXAMINED and the lock after the paging.
    /// </summary>
    /// <param name="queryBreakdown">The MariaDB query.</param>
    /// <param name="title">Optional title for the diagram.</param>
    /// <returns>The diagram, as Markdown.</returns>
    public static string GenerateMermaidDiagram(QueryBreakdown queryBreakdown, string? title = null)
    {
        ArgumentNullException.ThrowIfNull(queryBreakdown);
        return SqlServer.QueryBreakdownGenerator.GenerateMermaidDiagram(
            queryBreakdown,
            title,
            beforeOrderBy: [("SET OPERATION", queryBreakdown.SetOperationClause.Clause)],
            afterPaging: [("ROWS EXAMINED", queryBreakdown.RowsExaminedClause.Clause), ("LOCK", queryBreakdown.LockClause.Clause)]);
    }
}
