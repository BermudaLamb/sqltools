using SqlTools.Breakdowns.SqlServer;
using SqlTools.Markdown.Common;

namespace SqlTools.Markdown.Tests.Common;

/// <summary>
/// Builders shared by the Common tests. The format's labels differ between the table
/// (<c>@</c>) and the diagram (<c>:</c>), so a test can tell which one a line came from.
/// </summary>
internal static class TestFormats
{
    public static MarkdownDialectFormat Format(bool includeHavingRow = true) => new()
    {
        ParameterTableLabel = name => $"@{name}",
        ParameterNodeLabel = name => $":{name}",
        ParameterTypeName = value => value?.GetType().Name ?? "Unknown",
        ParameterNodeFill = "#param",
        QueryNodeFill = "#query",
        IncludeHavingRow = includeHavingRow,
    };

    /// <summary>A query with SELECT and FROM and the given manually added parameters.</summary>
    public static QueryBreakdown MakeQuery(string select, string from, params (string Name, object? Value)[] parameters)
    {
        var query = new QueryBreakdown(select, from);
        foreach (var (name, value) in parameters)
        {
            query.Parameters[name] = value!;
        }
        return query;
    }

    public static string Lines(params string[] lines) => string.Concat(lines.Select(l => l + Environment.NewLine));
}
