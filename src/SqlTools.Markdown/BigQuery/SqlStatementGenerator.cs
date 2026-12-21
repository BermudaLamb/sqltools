using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.Markdown.BigQuery;

/// <summary>
/// Generates Mermaid sequence and entity-relationship diagrams of BigQuery statements (#285), as SQL Server's generator
/// draws them.
/// </summary>
public static class SqlStatementGenerator
{
    /// <summary>
    /// Generates a Mermaid sequence diagram of a statement's execution.
    /// </summary>
    /// <param name="sqlBreakdown">The BigQuery statement.</param>
    /// <param name="title">Optional title for the diagram.</param>
    /// <returns>The diagram, as Markdown.</returns>
    public static string GenerateSequenceDiagram(SqlBreakdownBase sqlBreakdown, string? title = null)
        => SqlServer.SqlStatementGenerator.GenerateSequenceDiagram(sqlBreakdown, title);

    /// <summary>
    /// Generates a Mermaid entity-relationship diagram from table names. Their backticks are left out and the dashes of
    /// a project's name, as in <c>my-project.sales.orders</c>, become underscores, since Mermaid can't read either.
    /// </summary>
    /// <param name="tables">The table names.</param>
    /// <param name="title">Optional title for the diagram.</param>
    /// <returns>The diagram, as Markdown.</returns>
    public static string GenerateEntityRelationshipDiagram(IEnumerable<string> tables, string? title = null)
        => SqlServer.SqlStatementGenerator.GenerateEntityRelationshipDiagram(
            tables.Select(table => table.Replace("`", string.Empty, StringComparison.Ordinal).Replace('-', '_')), title);
}
