using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.Markdown.PostgreSql;

/// <summary>
/// Generates Mermaid diagrams for PostgreSQL SQL statements, including sequence diagrams
/// for statement execution flow and entity-relationship diagrams.
/// </summary>
public static class SqlStatementGenerator
{
    /// <summary>
    /// Generates a Mermaid sequence diagram showing PostgreSQL SQL statement execution flow.
    /// </summary>
    /// <param name="sqlBreakdown">The PostgreSQL SQL breakdown object.</param>
    /// <param name="title">Optional title for the diagram.</param>
    /// <returns>A string containing the Mermaid sequence diagram markdown.</returns>
    public static string GenerateSequenceDiagram(SqlBreakdownBase sqlBreakdown, string? title = null)
    {
        return SqlServer.SqlStatementGenerator.GenerateSequenceDiagram(sqlBreakdown, title);
    }

    /// <summary>
    /// Generates a Mermaid entity-relationship diagram from table names.
    /// </summary>
    /// <param name="tables">Collection of table names to include in the diagram.</param>
    /// <param name="title">Optional title for the diagram.</param>
    /// <returns>A string containing the Mermaid ER diagram markdown.</returns>
    public static string GenerateEntityRelationshipDiagram(IEnumerable<string> tables, string? title = null)
    {
        return SqlServer.SqlStatementGenerator.GenerateEntityRelationshipDiagram(tables, title);
    }
}
