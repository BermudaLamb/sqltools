using SqlTools.Breakdowns.SqlAnywhere;

namespace SqlTools.Markdown.SqlAnywhere;

/// <summary>
/// Generates Mermaid flowcharts of SAP SQL Anywhere queries (#184), in Watcom SQL or Transact-SQL.
/// </summary>
public static class QueryBreakdownGenerator
{
    /// <summary>
    /// Generates a Mermaid flowchart of a SQL Anywhere query, as SQL Server's generator draws it. The count of
    /// <c>TOP n</c>, <c>FIRST</c> or <c>LIMIT n</c> is the query's FETCH and the offset of <c>START AT m</c> or
    /// <c>OFFSET m</c> its OFFSET, the queries a UNION, INTERSECT or EXCEPT adds come before ORDER BY, and the options
    /// (<c>FOR UPDATE</c>, <c>FOR READ ONLY</c>, <c>FOR XML</c>, <c>FOR JSON</c> and <c>OPTION (...)</c>) come after the paging.
    /// </summary>
    /// <param name="queryBreakdown">The SQL Anywhere query.</param>
    /// <param name="title">Optional title for the diagram.</param>
    /// <returns>The diagram, as Markdown.</returns>
    public static string GenerateMermaidDiagram(QueryBreakdown queryBreakdown, string? title = null)
    {
        ArgumentNullException.ThrowIfNull(queryBreakdown);
        return SqlServer.QueryBreakdownGenerator.GenerateMermaidDiagram(
            queryBreakdown,
            title,
            beforeOrderBy: [("SET OPERATION", queryBreakdown.SetOperationClause.Clause)],
            afterPaging: [("OPTIONS", queryBreakdown.OptionsClause.Clause)]);
    }
}
