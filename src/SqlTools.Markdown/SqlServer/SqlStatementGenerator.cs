using System.Text;
using SqlTools.SqlBreakdown.Interfaces;
using static SqlTools.Markdown.Internal.MarkdownTextHelpers;

namespace SqlTools.Markdown.SqlServer;

/// <summary>
/// Generates Mermaid sequence diagrams from SQL statements to visualize statement execution flow.
/// </summary>
public static class SqlStatementGenerator
{
    /// <summary>
    /// Generates a Mermaid sequence diagram showing SQL statement execution.
    /// </summary>
    /// <param name="sqlBreakdown">The SQL breakdown to visualize.</param>
    /// <param name="title">Optional title for the diagram.</param>
    /// <returns>A string containing the Mermaid markdown sequence diagram.</returns>
    public static string GenerateSequenceDiagram(ISqlBreakdown sqlBreakdown, string? title = null)
    {
        var sb = new StringBuilder();

        if (!string.IsNullOrWhiteSpace(title))
        {
            sb.AppendLine($"### {title}");
            sb.AppendLine();
        }

        sb.AppendLine("```mermaid");
        sb.AppendLine("sequenceDiagram");
        sb.AppendLine("    participant App as Application");
        sb.AppendLine("    participant DB as Database");
        sb.AppendLine();

        // Setup clauses
        if (sqlBreakdown.IsUsingSetupClause)
        {
            sb.AppendLine("    App->>DB: Execute Setup Clauses");
            foreach (var setupClause in sqlBreakdown.SetupClauses)
            {
                var setupText = TruncateText(setupClause, 40);
                sb.AppendLine($"    activate DB");
                sb.AppendLine($"    Note right of DB: {EscapeMermaidText(setupText)}");
                sb.AppendLine($"    DB-->>App: Setup Complete");
                sb.AppendLine($"    deactivate DB");
            }
            sb.AppendLine();
        }

        // Main statement
        sb.AppendLine("    App->>DB: Execute Main Statement");
        sb.AppendLine("    activate DB");
        sb.AppendLine($"    Note right of DB: Process SQL Statement");
        sb.AppendLine("    DB-->>App: Return Results");
        sb.AppendLine("    deactivate DB");
        sb.AppendLine();

        // Finish clauses
        if (sqlBreakdown.IsUsingFinishClause)
        {
            sb.AppendLine("    App->>DB: Execute Finish Clauses");
            sb.AppendLine("    activate DB");
            sb.AppendLine($"    Note right of DB: Cleanup Operations");
            sb.AppendLine("    DB-->>App: Cleanup Complete");
            sb.AppendLine("    deactivate DB");
        }

        sb.AppendLine("```");

        return sb.ToString();
    }

    /// <summary>
    /// Generates an entity-relationship diagram for tables referenced in the SQL statement.
    /// </summary>
    /// <param name="tableNames">List of table names referenced in the query.</param>
    /// <param name="title">Optional title for the diagram.</param>
    /// <returns>A string containing the Mermaid markdown ER diagram.</returns>
    public static string GenerateEntityRelationshipDiagram(IEnumerable<string> tableNames, string? title = null)
    {
        var sb = new StringBuilder();

        if (!string.IsNullOrWhiteSpace(title))
        {
            sb.AppendLine($"### {title}");
            sb.AppendLine();
        }

        sb.AppendLine("```mermaid");
        sb.AppendLine("erDiagram");
        sb.AppendLine();

        foreach (var tableName in tableNames)
        {
            var cleanName = CleanTableName(tableName);
            sb.AppendLine($"    {cleanName} {{");
            sb.AppendLine($"        string columns \"Referenced in query\"");
            sb.AppendLine($"    }}");
        }

        sb.AppendLine("```");

        return sb.ToString();
    }

    /// <summary>
    /// Escapes text for Mermaid diagram labels.
    /// </summary>
    private static string EscapeMermaidText(string text)
    {
        return Internal.MermaidText.EscapeLabel(text
            .Replace("\n", " ")
            .Replace("\r", ""));
    }

    /// <summary>
    /// Cleans table name for use in Mermaid diagrams.
    /// </summary>
    private static string CleanTableName(string tableName)
    {
        return tableName
            .Replace("[", "")
            .Replace("]", "")
            .Replace(".", "_")
            .Replace(" ", "_");
    }
}

