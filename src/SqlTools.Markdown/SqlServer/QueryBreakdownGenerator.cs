using System.Text;
using SqlTools.Breakdowns.SqlServer;
using SqlTools.SqlBreakdown.Interfaces;
using static SqlTools.Markdown.Internal.MarkdownTextHelpers;

namespace SqlTools.Markdown.SqlServer;

/// <summary>
/// Generates Mermaid diagram markdown from SQL QueryBreakdown objects.
/// Creates flowchart visualizations showing the query structure and flow.
/// </summary>
public static class QueryBreakdownGenerator
{
    /// <summary>
    /// Generates a Mermaid flowchart diagram from a QueryBreakdown. The other queries of a UNION, INTERSECT or EXCEPT
    /// come before ORDER BY (#219).
    /// </summary>
    /// <param name="queryBreakdown">The QueryBreakdown to visualize.</param>
    /// <param name="title">Optional title for the diagram.</param>
    /// <returns>A string containing the Mermaid markdown diagram.</returns>
    public static string GenerateMermaidDiagram(QueryBreakdown queryBreakdown, string? title = null)
        => GenerateMermaidDiagram(
            queryBreakdown, title, beforeOrderBy: [("SET OPERATION", queryBreakdown?.SetOperationClause.Clause)], afterPaging: []);

    /// <summary>
    /// As above, with the clauses a dialect has of its own (#254): each a label and its text, which is null or empty for none.
    /// </summary>
    internal static string GenerateMermaidDiagram(
        QueryBreakdown queryBreakdown,
        string? title,
        IReadOnlyList<(string Label, string? Text)> beforeOrderBy,
        IReadOnlyList<(string Label, string? Text)> afterPaging)
    {
        var sb = new StringBuilder();

        // Add title if provided
        if (!string.IsNullOrWhiteSpace(title))
        {
            sb.AppendLine($"### {title}");
            sb.AppendLine();
        }

        // Start Mermaid flowchart
        sb.AppendLine("```mermaid");
        sb.AppendLine("flowchart TD");
        sb.AppendLine();

        int nodeId = 1;

        // Start node
        sb.AppendLine($"    Start([Query Start]) --> Node{nodeId}");
        sb.AppendLine();

        // WITH clause (CTE)
        if (queryBreakdown.IsUsingWithClause)
        {
            sb.AppendLine($"    Node{nodeId}[\"WITH Clause<br/>Common Table Expressions\"]");
            var cteId = 1;
            foreach (var withClause in queryBreakdown.WithClauses)
            {
                sb.AppendLine($"    Node{nodeId} --> CTE{cteId++}[\"{EscapeMermaidText(withClause.TableName)}\"]");
            }

            sb.AppendLine();
            nodeId++;
        }

        // SELECT clause
        if (!string.IsNullOrEmpty(queryBreakdown.SelectClause.Clause))
        {
            var selectText = TruncateText(queryBreakdown.SelectClause.Clause, 50);
            sb.AppendLine($"    Node{nodeId}[\"SELECT<br/>{EscapeMermaidText(selectText)}\"]");
            sb.AppendLine($"    Node{nodeId - 1} --> Node{nodeId}");
            sb.AppendLine();
            nodeId++;
        }

        // FROM clause
        if (queryBreakdown.IsUsingFromClause && !string.IsNullOrWhiteSpace(queryBreakdown.FromClause?.Clause))
        {
            var fromText = TruncateText(queryBreakdown.FromClause.Clause, 50);
            sb.AppendLine($"    Node{nodeId}[\"FROM<br/>{EscapeMermaidText(fromText)}\"]");
            sb.AppendLine($"    Node{nodeId - 1} --> Node{nodeId}");
            sb.AppendLine();
            nodeId++;
        }

        // WHERE and HAVING are decisions, drawn as diamonds.
        AppendClauseNode(sb, ref nodeId, queryBreakdown.IsUsingWhereClause, queryBreakdown.WhereClause?.Clause, "WHERE", decision: true);
        AppendClauseNode(sb, ref nodeId, queryBreakdown.IsUsingGroupByClause, queryBreakdown.GroupByClause?.Clause, "GROUP BY");
        AppendClauseNode(sb, ref nodeId, queryBreakdown.IsUsingHavingClause, queryBreakdown.HavingClause?.Clause, "HAVING", decision: true);

        AppendOwnClauses(sb, ref nodeId, beforeOrderBy);
        AppendClauseNode(sb, ref nodeId, queryBreakdown.IsUsingOrderByClause, queryBreakdown.OrderByClause?.Clause, "ORDER BY");

        // #190, #191: paging is its own step after the ordering; FETCH is LIMIT in PostgreSQL, Snowflake, MySQL, MariaDB and SQLite.
        AppendClauseNode(sb, ref nodeId, queryBreakdown.IsUsingOffsetClause, queryBreakdown.OffsetClause?.Clause, "OFFSET");
        AppendClauseNode(sb, ref nodeId, queryBreakdown.IsUsingFetchClause, queryBreakdown.FetchClause?.Clause, "FETCH");
        AppendOwnClauses(sb, ref nodeId, afterPaging);

        // End node
        sb.AppendLine($"    Node{nodeId - 1} --> End([Query End])");

        // End Mermaid diagram
        sb.AppendLine("```");

        return sb.ToString();
    }

    /// <summary>
    /// Generates a Mermaid flowchart diagram from any SQL breakdown implementing ISqlBreakdown.
    /// </summary>
    /// <param name="sqlBreakdown">The SQL breakdown to visualize.</param>
    /// <param name="title">Optional title for the diagram.</param>
    /// <returns>A string containing the Mermaid markdown diagram.</returns>
    public static string GenerateMermaidDiagram(ISqlBreakdown sqlBreakdown, string? title = null)
    {
        // If it's a QueryBreakdown, use the specialized method
        if (sqlBreakdown is QueryBreakdown qb)
        {
            return GenerateMermaidDiagram(qb, title);
        }

        // For other SQL breakdowns, generate a simple diagram
        var sb = new StringBuilder();

        if (!string.IsNullOrWhiteSpace(title))
        {
            sb.AppendLine($"### {title}");
            sb.AppendLine();
        }

        sb.AppendLine("```mermaid");
        sb.AppendLine("flowchart TD");
        sb.AppendLine();
        sb.AppendLine("    Start([SQL Statement Start])");

        if (sqlBreakdown.IsUsingSetupClause)
        {
            sb.AppendLine("    Start --> Setup[\"Setup Clauses\"]");
            sb.AppendLine("    Setup --> Main[\"Main Statement\"]");
        }
        else
        {
            sb.AppendLine("    Start --> Main[\"Main Statement\"]");
        }

        if (sqlBreakdown.IsUsingFinishClause)
        {
            sb.AppendLine("    Main --> Finish[\"Finish Clauses\"]");
            sb.AppendLine("    Finish --> End([SQL Statement End])");
        }
        else
        {
            sb.AppendLine("    Main --> End([SQL Statement End])");
        }

        sb.AppendLine("```");

        return sb.ToString();
    }

    private static void AppendOwnClauses(StringBuilder sb, ref int nodeId, IReadOnlyList<(string Label, string? Text)> clauses)
    {
        foreach (var (label, text) in clauses)
        {
            AppendClauseNode(sb, ref nodeId, !string.IsNullOrWhiteSpace(text), text, label);
        }
    }

    /// <summary>
    /// Escapes text for Mermaid diagram labels to prevent syntax errors.
    /// </summary>
    private static string EscapeMermaidText(string text) => Internal.MermaidText.EscapeLabel(text);

    /// <summary>
    /// Adds a clause's node, linked from the one before it, when the clause is used and has text:
    /// a diamond for a decision, otherwise a box, labelled with the keyword when one is given.
    /// </summary>
    private static void AppendClauseNode(StringBuilder sb, ref int nodeId, bool used, string? clause, string? keyword, bool decision = false)
    {
        if (!used || string.IsNullOrWhiteSpace(clause))
        {
            return;
        }

        var text = EscapeMermaidText(TruncateText(clause, 50));
        var label = keyword is null ? text : $"{keyword}<br/>{text}";
        sb.AppendLine(decision ? $"    Node{nodeId}{{\"{label}\"}}" : $"    Node{nodeId}[\"{label}\"]");
        sb.AppendLine($"    Node{nodeId - 1} --> Node{nodeId}");
        sb.AppendLine();
        nodeId++;
    }

}

