using System.Globalization;
using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces.QueryEngine;

namespace SqlTools.Markdown.Common;

/// <summary>
/// Describes the dialect-specific formatting choices used when rendering a collection report.
/// </summary>
/// <remarks>
/// The structural Markdown is identical across dialects; only these hooks differ (parameter syntax,
/// data-type names, and Mermaid node colors), so the per-dialect generators supply an instance of this
/// type and delegate the heavy lifting to <see cref="CollectionReportWriter"/>.
/// </remarks>
internal sealed class MarkdownDialectFormat
{
    /// <summary>Formats a parameter name as it appears in tables and bullet lists (e.g. <c>@id</c>).</summary>
    public required Func<string, string> ParameterTableLabel { get; init; }

    /// <summary>Formats a parameter name as it appears inside a Mermaid node (e.g. <c>:id</c>).</summary>
    public required Func<string, string> ParameterNodeLabel { get; init; }

    /// <summary>Maps a parameter value to the dialect's data-type name.</summary>
    public required Func<object?, string> ParameterTypeName { get; init; }

    /// <summary>Mermaid fill color for parameter nodes.</summary>
    public required string ParameterNodeFill { get; init; }

    /// <summary>Mermaid fill color for query nodes.</summary>
    public required string QueryNodeFill { get; init; }

    /// <summary>Whether the query-composition table includes a HAVING clause row.</summary>
    public required bool IncludeHavingRow { get; init; }
}

/// <summary>
/// Renders the dialect-agnostic Markdown for query breakdown collection reports. The per-dialect
/// generators supply a <see cref="MarkdownDialectFormat"/> and precomputed data; this writer produces
/// the identical structural Markdown that previously lived in each dialect generator.
/// </summary>
internal static class CollectionReportWriter
{
    /// <summary>
    /// Assembles a full collection report from a title and the already-rendered sections, separating
    /// sections with a blank line.
    /// </summary>
    public static string CollectionReport(string? title, IEnumerable<string> sections)
    {
        var sb = new StringBuilder();

        if (!string.IsNullOrWhiteSpace(title))
        {
            sb.AppendLine($"# {title}");
            sb.AppendLine();
        }

        var first = true;
        foreach (var section in sections)
        {
            if (!first)
            {
                sb.AppendLine();
            }

            sb.Append(section);
            first = false;
        }

        return sb.ToString();
    }

    /// <summary>
    /// Renders the collection summary table.
    /// </summary>
    public static string CollectionSummary(int queryCount, int uniqueParameterCount, int totalSelectedColumns, int uniqueTableCount)
    {
        var sb = new StringBuilder();
        sb.AppendLine("## Collection Summary");
        sb.AppendLine();

        sb.AppendLine("| Metric | Value |");
        sb.AppendLine("|--------|-------|");
        sb.AppendLine($"| Total Queries | {queryCount} |");
        sb.AppendLine($"| Total Parameters | {uniqueParameterCount} |");
        sb.AppendLine($"| Total Columns Selected | {totalSelectedColumns} |");
        sb.AppendLine($"| Unique Tables | {uniqueTableCount} |");

        return sb.ToString();
    }

    /// <summary>
    /// Renders the parameter analysis section, including the dependency diagram.
    /// </summary>
    public static string ParameterAnalysis(
        IReadOnlyList<ParameterUsageRecord> parameters,
        IEnumerable<IQueryBreakdown> queries,
        MarkdownDialectFormat format)
    {
        var sb = new StringBuilder();
        sb.AppendLine("## Parameter Analysis");
        sb.AppendLine();

        if (parameters.Count == 0)
        {
            sb.AppendLine("### Parameters");
            sb.AppendLine();
            sb.AppendLine("No parameters are used in this collection.");
            return sb.ToString();
        }

        sb.AppendLine("### Parameters");
        sb.AppendLine();
        sb.AppendLine("| Parameter | Type | Used In | Value |");
        sb.AppendLine("|-----------|------|---------|-------|");

        foreach (var param in parameters.OrderBy(p => p.ParameterName))
        {
            var usageIndicator = param.IsUsedInAllQueries ? "✓ All" : $"{param.UsedInQueryCount}/{param.TotalQueries}";
            var value = param.Value is null ? "NULL" : Convert.ToString(param.Value, CultureInfo.InvariantCulture) ?? "NULL";

            sb.AppendLine($"| {format.ParameterTableLabel(param.ParameterName)} | {format.ParameterTypeName(param.Value)} | {usageIndicator} | `{EscapeMarkdown(value)}` |");
        }

        sb.AppendLine();
        sb.AppendLine("### Parameter Dependency Diagram");
        sb.AppendLine();
        sb.Append(ParameterDependencyDiagram(queries, format));

        return sb.ToString();
    }

    /// <summary>
    /// Renders the Mermaid diagram showing parameter dependencies across queries.
    /// </summary>
    public static string ParameterDependencyDiagram(IEnumerable<IQueryBreakdown> queries, MarkdownDialectFormat format)
    {
        var queryBreakdowns = queries as IReadOnlyList<IQueryBreakdown> ?? queries.ToList();

        var sb = new StringBuilder();
        sb.AppendLine("```mermaid");
        sb.AppendLine("graph TD");
        sb.AppendLine();

        // Collect all unique parameter names from both ParameterList and Parameters dictionary
        var allParamNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var query in queryBreakdowns)
        {
            allParamNames.UnionWith(GetAllParameterNames(query));
        }

        var parameters = allParamNames.OrderBy(p => p).ToList();

        // Create parameter nodes
        for (int i = 0; i < parameters.Count; i++)
        {
            var paramNode = $"param{i}";
            sb.AppendLine($"    {paramNode}[\"{format.ParameterNodeLabel(parameters[i])}\"]");
            sb.AppendLine($"    style {paramNode} fill:{format.ParameterNodeFill}");
        }

        sb.AppendLine();

        // Create query nodes and connections
        for (int i = 0; i < queryBreakdowns.Count; i++)
        {
            var query = queryBreakdowns[i];
            var queryNode = $"query{i}";
            var queryType = DetermineQueryType(query);

            sb.AppendLine($"    {queryNode}[\"Query #{i}: {queryType}\"]");
            sb.AppendLine($"    style {queryNode} fill:{format.QueryNodeFill}");

            // Collect all parameter names used by this query
            var queryParamNames = new HashSet<string>(GetAllParameterNames(query), StringComparer.OrdinalIgnoreCase);

            // Connect parameters to this query
            foreach (var paramName in queryParamNames)
            {
                var paramIndex = parameters.FindIndex(p => p.Equals(paramName, StringComparison.OrdinalIgnoreCase));
                if (paramIndex >= 0)
                {
                    var paramNode = $"param{paramIndex}";
                    sb.AppendLine($"    {paramNode} --> {queryNode}");
                }
            }

            sb.AppendLine();
        }

        sb.AppendLine("```");
        sb.AppendLine();

        return sb.ToString();
    }

    /// <summary>
    /// Yields every parameter name referenced by a query, combining parsed parameters
    /// (<see cref="IQueryBreakdown.ParameterList"/>) and manually added ones (<c>Parameters</c> dictionary).
    /// </summary>
    private static IEnumerable<string> GetAllParameterNames(IQueryBreakdown query)
    {
        foreach (var param in query.ParameterList)
        {
            yield return param.Name;
        }

        foreach (var paramName in query.Parameters.Keys)
        {
            yield return paramName;
        }
    }

    /// <summary>
    /// Renders the per-query composition report. The optional <paramref name="appendExtra"/> hook lets a
    /// dialect append additional per-query sections (for example, Snowflake feature notes).
    /// </summary>
    public static string QueryCompositionReport<TQuery>(
        IReadOnlyList<TQuery> queries,
        MarkdownDialectFormat format,
        Action<StringBuilder, TQuery>? appendExtra = null)
        where TQuery : IQueryBreakdown
    {
        var sb = new StringBuilder();
        sb.AppendLine("## Query Composition Report");
        sb.AppendLine();

        for (int i = 0; i < queries.Count; i++)
        {
            var query = queries[i];

            AppendQueryCompositionTable(sb, i, query, format.IncludeHavingRow);
            AppendQueryParameters(sb, query, format);
            AppendQueryCteSections(sb, query);
            appendExtra?.Invoke(sb, query);
        }

        return sb.ToString();
    }

    /// <summary>
    /// Renders a batch execution flow diagram. <paramref name="openLabel"/> and <paramref name="closeLabel"/>
    /// are the optional opening/closing node labels (for example, transaction or session-setup statements);
    /// pass null to omit either.
    /// </summary>
    public static string BatchFlowDiagram(int queryCount, string? openLabel, string? closeLabel)
    {
        var sb = new StringBuilder();
        sb.AppendLine("```mermaid");
        sb.AppendLine("flowchart TD");
        sb.AppendLine();

        // Handle empty collection
        if (queryCount == 0)
        {
            if (openLabel != null)
            {
                sb.AppendLine($"    Start([Batch Start]) --> node0[\"{openLabel}\"]");
                if (closeLabel != null)
                {
                    sb.AppendLine($"    node0 --> node1[\"{closeLabel}\"]");
                    sb.AppendLine($"    node1 --> End([Batch Complete])");
                }
                else
                {
                    sb.AppendLine($"    node0 --> End([Batch Complete])");
                }
            }
            else
            {
                sb.AppendLine($"    Start([Batch Start]) --> End([Batch Complete])");
            }
            sb.AppendLine("```");
            sb.AppendLine();
            return sb.ToString();
        }

        int nodeId = 0;

        // Start node
        if (openLabel != null)
        {
            sb.AppendLine($"    node{nodeId}[\"{openLabel}\"]");
            sb.AppendLine($"    Start([Batch Start]) --> node{nodeId}");
            nodeId++;
            sb.AppendLine($"    node{nodeId - 1} --> node{nodeId}");
        }
        else
        {
            sb.AppendLine($"    Start([Batch Start]) --> node{nodeId}");
        }

        // Query nodes
        for (int i = 0; i < queryCount; i++)
        {
            if (i < queryCount - 1)
            {
                // Not the last query - connect to next
                sb.AppendLine($"    node{nodeId}[\"Query {i}\"] --> node{nodeId + 1}");
                nodeId++;
            }
            else if (closeLabel != null)
            {
                // Last query - connect to the closing node
                sb.AppendLine($"    node{nodeId}[\"Query {i}\"] --> node{nodeId + 1}");
                nodeId++;
                sb.AppendLine($"    node{nodeId}[\"{closeLabel}\"]");
                sb.AppendLine($"    node{nodeId} --> End([Batch Complete])");
            }
            else
            {
                // Last query - connect straight to the end
                sb.AppendLine($"    node{nodeId}[\"Query {i}\"] --> End([Batch Complete])");
            }
        }

        sb.AppendLine("```");
        sb.AppendLine();

        return sb.ToString();
    }

    /// <summary>
    /// Appends the query composition table for a single query.
    /// </summary>
    private static void AppendQueryCompositionTable(StringBuilder sb, int queryIndex, IQueryBreakdown query, bool includeHavingRow)
    {
        var hasSelect = !string.IsNullOrWhiteSpace(query.SelectClause?.Clause);

        sb.AppendLine($"### Query #{queryIndex}");
        sb.AppendLine();
        sb.AppendLine("| Aspect | Present |");
        sb.AppendLine("|--------|---------|");
        sb.AppendLine($"| SELECT Clause | {FormatClausePresence(hasSelect)} |");
        sb.AppendLine($"| FROM Clause | {FormatClausePresence(!string.IsNullOrWhiteSpace(query.FromClause?.Clause))} |");
        sb.AppendLine($"| WHERE Clause | {FormatClausePresence(!string.IsNullOrWhiteSpace(query.WhereClause?.Clause))} |");
        sb.AppendLine($"| GROUP BY Clause | {FormatClausePresence(!string.IsNullOrWhiteSpace(query.GroupByClause?.Clause))} |");
        if (includeHavingRow)
        {
            sb.AppendLine($"| HAVING Clause | {FormatClausePresence(!string.IsNullOrWhiteSpace(query.HavingClause?.Clause))} |");
        }
        sb.AppendLine($"| ORDER BY Clause | {FormatClausePresence(!string.IsNullOrWhiteSpace(query.OrderByClause?.Clause))} |");
        sb.AppendLine($"| CTE (WITH) | {FormatClausePresence(query.WithClauses.Count > 0)} |");
        sb.AppendLine($"| Columns | {(hasSelect ? query.SelectClause!.Clause!.Split(',').Length : 0)} |");
        sb.AppendLine($"| Parameters | {query.ParameterList.Count()} |");
        sb.AppendLine();
    }

    /// <summary>
    /// Appends parameter information for a query.
    /// </summary>
    private static void AppendQueryParameters(StringBuilder sb, IQueryBreakdown query, MarkdownDialectFormat format)
    {
        // Collect all unique parameters from both ParameterList and Parameters dictionary
        var allParams = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

        // Add from ParameterList (parsed parameters)
        foreach (var param in query.ParameterList)
        {
            allParams[param.Name] = param.Value;
        }

        // Add from Parameters dictionary (manually added parameters)
        foreach (var param in query.Parameters)
        {
            allParams[param.Key] = param.Value;
        }

        if (allParams.Count == 0)
        {
            return;
        }

        sb.AppendLine("**Parameters Used:**");
        sb.AppendLine();
        foreach (var paramName in allParams.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase))
        {
            var value = allParams[paramName];
            sb.AppendLine($"- `{format.ParameterNodeLabel(paramName)}` = `{(value is null ? "NULL" : Convert.ToString(value, CultureInfo.InvariantCulture) ?? "NULL")}`");
        }
        sb.AppendLine();
    }

    /// <summary>
    /// Appends the CTE section for a query when it defines any.
    /// </summary>
    private static void AppendQueryCteSections(StringBuilder sb, IQueryBreakdown query)
    {
        if (query.WithClauses.Count == 0)
        {
            return;
        }

        sb.AppendLine("**CTEs Defined:**");
        sb.AppendLine();
        foreach (var cte in query.WithClauses)
        {
            sb.AppendLine($"- `{cte.TableName}`");
        }
        sb.AppendLine();
    }

    /// <summary>
    /// Escapes special Markdown characters.
    /// </summary>
    private static string EscapeMarkdown(string text)
    {
        return text
            .Replace("\\", "\\\\")
            .Replace("|", "\\|")
            .Replace("\n", "\\n");
    }

    /// <summary>
    /// Formats clause presence as Yes/No with checkmark/cross.
    /// </summary>
    private static string FormatClausePresence(bool isPresent)
        => isPresent ? "✓ Yes" : "✗ No";

    /// <summary>
    /// Determines the query type from an IQueryBreakdown.
    /// </summary>
    private static string DetermineQueryType(IQueryBreakdown query)
    {
        var hasSelect = !string.IsNullOrWhiteSpace(query.SelectClause?.Clause);
        if (hasSelect)
        {
            return "SELECT";
        }

        var hasFrom = !string.IsNullOrWhiteSpace(query.FromClause?.Clause);
        return hasFrom ? "FROM" : "QUERY";
    }
}
