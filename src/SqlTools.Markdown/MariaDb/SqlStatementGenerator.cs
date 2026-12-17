using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.Markdown.MariaDb;

/// <summary>
/// Generates Mermaid sequence and entity-relationship diagrams of MariaDB statements (#254), as MySQL's generator draws them.
/// </summary>
public static class SqlStatementGenerator
{
    /// <summary>
    /// Generates a Mermaid sequence diagram of a statement's execution.
    /// </summary>
    /// <param name="sqlBreakdown">The MariaDB statement.</param>
    /// <param name="title">Optional title for the diagram.</param>
    /// <returns>The diagram, as Markdown.</returns>
    public static string GenerateSequenceDiagram(SqlBreakdownBase sqlBreakdown, string? title = null)
        => MySql.SqlStatementGenerator.GenerateSequenceDiagram(sqlBreakdown, title);

    /// <summary>
    /// Generates a Mermaid entity-relationship diagram from table names, without their backticks.
    /// </summary>
    /// <param name="tables">The table names.</param>
    /// <param name="title">Optional title for the diagram.</param>
    /// <returns>The diagram, as Markdown.</returns>
    public static string GenerateEntityRelationshipDiagram(IEnumerable<string> tables, string? title = null)
        => MySql.SqlStatementGenerator.GenerateEntityRelationshipDiagram(tables, title);
}
