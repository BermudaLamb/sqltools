using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.Markdown.Sqlite;

/// <summary>
/// Generates Mermaid sequence and entity-relationship diagrams of SQLite statements (#225), as SQL Server's generator draws them.
/// </summary>
public static class SqlStatementGenerator
{
    /// <summary>
    /// Generates a Mermaid entity-relationship diagram from table names. Their quotes are left out, since Mermaid
    /// can't read them.
    /// </summary>
    /// <param name="tables">The table names.</param>
    /// <param name="title">Optional title for the diagram.</param>
    /// <returns>The diagram, as Markdown.</returns>
    public static string GenerateEntityRelationshipDiagram(IEnumerable<string> tables, string? title = null)
        => SqlServer.SqlStatementGenerator.GenerateEntityRelationshipDiagram(tables.Select(WithoutQuotes), title);

    /// <summary>
    /// Generates a Mermaid sequence diagram of a statement's execution.
    /// </summary>
    /// <param name="sqlBreakdown">The SQLite statement: a query, an upsert or a trigger, say.</param>
    /// <param name="title">Optional title for the diagram.</param>
    /// <returns>The diagram, as Markdown.</returns>
    public static string GenerateSequenceDiagram(SqlBreakdownBase sqlBreakdown, string? title = null)
        => SqlServer.SqlStatementGenerator.GenerateSequenceDiagram(sqlBreakdown, title);

    // SQL Server's generator takes brackets out itself.
    private static string WithoutQuotes(string table) => string.Concat(table.Where(c => c is not ('"' or '`')));
}
