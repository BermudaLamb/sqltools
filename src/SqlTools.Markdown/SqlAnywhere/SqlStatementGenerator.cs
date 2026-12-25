using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.Markdown.SqlAnywhere;

/// <summary>
/// Generates Mermaid sequence and entity-relationship diagrams of SAP SQL Anywhere statements (#184), as SQL Server's
/// generator draws them.
/// </summary>
public static class SqlStatementGenerator
{
    /// <summary>
    /// Generates a Mermaid sequence diagram of a statement's execution.
    /// </summary>
    /// <param name="sqlBreakdown">The SQL Anywhere statement.</param>
    /// <param name="title">Optional title for the diagram.</param>
    /// <returns>The diagram, as Markdown.</returns>
    public static string GenerateSequenceDiagram(SqlBreakdownBase sqlBreakdown, string? title = null)
        => SqlServer.SqlStatementGenerator.GenerateSequenceDiagram(sqlBreakdown, title);

    /// <summary>
    /// Generates a Mermaid entity-relationship diagram from table names. Their square brackets and double quotes are
    /// left out, since Mermaid can't read them.
    /// </summary>
    /// <param name="tables">The table names.</param>
    /// <param name="title">Optional title for the diagram.</param>
    /// <returns>The diagram, as Markdown.</returns>
    public static string GenerateEntityRelationshipDiagram(IEnumerable<string> tables, string? title = null)
        => SqlServer.SqlStatementGenerator.GenerateEntityRelationshipDiagram(
            tables.Select(table => table
                .Replace("[", string.Empty, StringComparison.Ordinal)
                .Replace("]", string.Empty, StringComparison.Ordinal)
                .Replace("\"", string.Empty, StringComparison.Ordinal)),
            title);
}
