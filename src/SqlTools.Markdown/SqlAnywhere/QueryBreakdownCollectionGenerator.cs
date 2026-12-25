using System.Text;
using System.Text.RegularExpressions;
using SqlTools.Breakdowns.SqlAnywhere;
using SqlTools.Markdown.Common;

namespace SqlTools.Markdown.SqlAnywhere;

/// <summary>
/// Generates Markdown reports of a SAP SQL Anywhere script's queries (#184): a summary, the SQL Anywhere features they
/// use, the parameters and what each query has. INSERT, UPDATE, DELETE, CALL, EXEC, blocks, transactions and the
/// script's other statements aren't queries, so they aren't in it.
/// </summary>
public static class QueryBreakdownCollectionGenerator
{
    private static readonly MarkdownDialectFormat Format = new()
    {
        ParameterTableLabel = FormatParameter,
        ParameterNodeLabel = FormatParameter,
        ParameterTypeName = GetParameterType,
        ParameterNodeFill = "#e3f2fd",
        QueryNodeFill = "#fce4ec",
        IncludeHavingRow = true
    };

    private static readonly Regex KeyJoin = new(
        @"\bKEY\s+(?:(?:LEFT|RIGHT|FULL)\s+(?:OUTER\s+)?|INNER\s+)?JOIN\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    private static readonly Regex NaturalJoin = new(
        @"\bNATURAL\s+(?:(?:LEFT|RIGHT|FULL)\s+(?:OUTER\s+)?|INNER\s+)?JOIN\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    // What SQL Anywhere has of its own in a query, each with whether a query has it.
    private static readonly (string Feature, Func<QueryBreakdown, bool> Has)[] Features =
    [
        ("TOP", query => query.RowLimit == SqlAnywhereRowLimit.Top && query.IsUsingFetchClause),
        ("START AT", query => query.RowLimit == SqlAnywhereRowLimit.Top && query.IsUsingOffsetClause),
        ("FIRST", query => query.RowLimit == SqlAnywhereRowLimit.First && query.IsUsingFetchClause),
        ("LIMIT", query => query.RowLimit == SqlAnywhereRowLimit.Limit && (query.IsUsingFetchClause || query.IsUsingOffsetClause)),
        ("KEY JOIN", query => KeyJoin.IsMatch(query.FromClause.Clause ?? string.Empty)),
        ("NATURAL JOIN", query => NaturalJoin.IsMatch(query.FromClause.Clause ?? string.Empty)),
        ("Query Options", query => query.IsUsingOptionsClause),
        ("Set Operations", query => query.IsUsingSetOperationClause),
    ];

    /// <summary>
    /// Generates the whole report: the summary, the SQL Anywhere features, the parameter analysis and the query composition.
    /// </summary>
    public static string GenerateCollectionReport(QueryBreakdownCollection collection, string? title = null)
        => CollectionReportWriter.CollectionReport(title, new[]
        {
            GenerateCollectionSummary(collection),
            GenerateSqlAnywhereFeaturesAnalysis(collection),
            GenerateParameterAnalysis(collection),
            GenerateQueryCompositionReport(collection)
        });

    /// <summary>
    /// Generates a summary section for the collection.
    /// </summary>
    public static string GenerateCollectionSummary(QueryBreakdownCollection collection)
        => CollectionMarkdownGenerator.GenerateCollectionSummary(collection);

    /// <summary>
    /// Generates a table of what SQL Anywhere has of its own in a query, and how many queries use each: the row limits
    /// (<c>TOP</c>, <c>START AT</c>, <c>FIRST</c> and <c>LIMIT</c>), <c>KEY JOIN</c> and <c>NATURAL JOIN</c>, the options
    /// (such as <c>FOR UPDATE</c> or <c>FOR XML</c>) and set operations.
    /// </summary>
    public static string GenerateSqlAnywhereFeaturesAnalysis(QueryBreakdownCollection collection)
    {
        ArgumentNullException.ThrowIfNull(collection);

        var sb = new StringBuilder();
        sb.AppendLine("## SQL Anywhere Features");
        sb.AppendLine();
        sb.AppendLine("| Feature | Used | Count |");
        sb.AppendLine("|---------|------|-------|");
        foreach (var (feature, has) in Features)
        {
            var count = collection.QueryBreakdowns.Count(has);
            sb.AppendLine($"| {feature} | {(count > 0 ? "✓ Yes" : "✗ No")} | {count} |");
        }

        return sb.ToString();
    }

    /// <summary>
    /// Generates a table of the parameters, with a diagram of the queries using them.
    /// </summary>
    public static string GenerateParameterAnalysis(QueryBreakdownCollection collection)
        => CollectionMarkdownGenerator.GenerateParameterAnalysis(collection, Format);

    /// <summary>
    /// Generates a Mermaid diagram showing parameter dependencies across queries.
    /// </summary>
    public static string GenerateParameterDependencyDiagram(QueryBreakdownCollection collection)
        => CollectionMarkdownGenerator.GenerateParameterDependencyDiagram(collection, Format);

    /// <summary>
    /// Generates a detailed query composition report, with the SQL Anywhere features each query uses.
    /// </summary>
    public static string GenerateQueryCompositionReport(QueryBreakdownCollection collection)
    {
        ArgumentNullException.ThrowIfNull(collection);
        return CollectionReportWriter.QueryCompositionReport(collection.QueryBreakdowns, Format, AppendFeatures);
    }

    /// <summary>
    /// Generates a diagram of the queries running in order, in a transaction with <paramref name="includeTransaction"/>.
    /// </summary>
    public static string GenerateBatchFlowDiagram(QueryBreakdownCollection collection, bool includeTransaction = false)
    {
        ArgumentNullException.ThrowIfNull(collection);
        var (open, close) = includeTransaction ? ("BEGIN TRANSACTION", "COMMIT") : (null, null);
        return CollectionMarkdownGenerator.GenerateBatchFlowDiagram(collection, open, close);
    }

    private static void AppendFeatures(StringBuilder sb, QueryBreakdown query)
    {
        var used = Features.Where(feature => feature.Has(query)).Select(feature => feature.Feature).ToList();
        if (used.Count == 0) return;

        sb.AppendLine($"**SQL Anywhere Features:** {string.Join(", ", used)}");
        sb.AppendLine();
    }

    /// <summary>
    /// Shows a parameter as it was written: <c>:name</c> or <c>?</c> in Watcom SQL, <c>@name</c> in Transact-SQL. A
    /// name without a prefix is a Watcom SQL host variable, <c>:name</c>.
    /// </summary>
    internal static string FormatParameter(string name)
        => name.Length > 0 && name[0] is ':' or '@' or '?' ? name : $":{name}";

    // The SQL Anywhere type a parameter's value has.
    private static string GetParameterType(object? value) => value switch
    {
        null => "NULL",
        bool => "BIT",
        byte => "TINYINT",
        short => "SMALLINT",
        int => "INTEGER",
        long => "BIGINT",
        float => "REAL",
        double => "DOUBLE",
        decimal => "DECIMAL",
        string => "VARCHAR",
        DateTime => "TIMESTAMP",
        _ => "UNKNOWN"
    };
}
