using SqlTools.SqlBreakdown.Interfaces.QueryEngine;

namespace SqlTools.Markdown.Common;

/// <summary>
/// Shared method bodies for the per-dialect <c>QueryBreakdownCollectionGenerator</c> classes.
/// Operates against the dialect-neutral <see cref="IQueryBreakdownCollectionView"/> contract
/// that every dialect's <c>QueryBreakdownCollection</c> implements, so the dialect wrappers
/// can pass their collection straight through with no per-dialect adapter required.
/// </summary>
internal static class CollectionMarkdownGenerator
{
    public static string GenerateCollectionReport(IQueryBreakdownCollectionView view, MarkdownDialectFormat format, string? title)
        => CollectionReportWriter.CollectionReport(title, new[]
        {
            GenerateCollectionSummary(view),
            GenerateParameterAnalysis(view, format),
            GenerateQueryCompositionReport(view, format)
        });

    public static string GenerateCollectionSummary(IQueryBreakdownCollectionView view)
        => CollectionReportWriter.CollectionSummary(
            view.QueryCount,
            view.UniqueParameterCount,
            view.TotalSelectedColumns,
            view.UniqueTableCount);

    public static string GenerateParameterAnalysis(IQueryBreakdownCollectionView view, MarkdownDialectFormat format)
        => CollectionReportWriter.ParameterAnalysis(view.ParameterUsageRecords.ToList(), view.QueriesForReport, format);

    public static string GenerateParameterDependencyDiagram(IQueryBreakdownCollectionView view, MarkdownDialectFormat format)
        => CollectionReportWriter.ParameterDependencyDiagram(view.QueriesForReport, format);

    public static string GenerateQueryCompositionReport(IQueryBreakdownCollectionView view, MarkdownDialectFormat format)
        => CollectionReportWriter.QueryCompositionReport(view.QueriesForReport, format);

    public static string GenerateBatchFlowDiagram(IQueryBreakdownCollectionView view, string? openLabel, string? closeLabel)
        => CollectionReportWriter.BatchFlowDiagram(view.QueryCount, openLabel, closeLabel);
}
