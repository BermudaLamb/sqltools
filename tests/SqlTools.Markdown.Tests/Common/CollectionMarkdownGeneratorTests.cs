using SqlTools.Breakdowns.SqlServer;
using SqlTools.Markdown.Common;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces.QueryEngine;
using static SqlTools.Markdown.Tests.Common.TestFormats;

namespace SqlTools.Markdown.Tests.Common;

[TestFixture]
public class CollectionMarkdownGeneratorTests
{
    /// <summary>A hand-set view, so each method's output can be traced to one field.</summary>
    private sealed class StubView : IQueryBreakdownCollectionView
    {
        public int QueryCount { get; init; }
        public int UniqueParameterCount { get; init; }
        public int TotalSelectedColumns { get; init; }
        public int UniqueTableCount { get; init; }
        public IReadOnlyList<IQueryBreakdown> QueriesForReport { get; init; } = [];
        public IEnumerable<ParameterUsageRecord> ParameterUsageRecords { get; init; } = [];
    }

    private static StubView View() => new()
    {
        QueryCount = 2,
        UniqueParameterCount = 1,
        TotalSelectedColumns = 5,
        UniqueTableCount = 3,
        QueriesForReport = [MakeQuery("id, name", "Users", ("@id", 1)), MakeQuery("id", "Orders", ("@id", 1))],
        ParameterUsageRecords = [new ParameterUsageRecord("id", 1, 2, 2, true)],
    };

    [Test]
    public void GenerateCollectionReport_HasTheTitleAndAllThreeSections()
    {
        var report = CollectionMarkdownGenerator.GenerateCollectionReport(View(), Format(), "Batch");

        Assert.Multiple(() =>
        {
            Assert.That(report, Does.StartWith("# Batch"));
            Assert.That(report, Does.Contain("## Collection Summary"));
            Assert.That(report, Does.Contain("## Parameter Analysis"));
            Assert.That(report, Does.Contain("## Query Composition Report"));
            Assert.That(report.IndexOf("## Collection Summary", StringComparison.Ordinal),
                Is.LessThan(report.IndexOf("## Query Composition Report", StringComparison.Ordinal)));
        });
    }

    [Test]
    public void GenerateCollectionSummary_UsesTheViewCounts()
    {
        var summary = CollectionMarkdownGenerator.GenerateCollectionSummary(View());

        Assert.That(summary, Is.EqualTo(CollectionReportWriter.CollectionSummary(2, 1, 5, 3)));
    }

    [Test]
    public void GenerateParameterAnalysis_UsesTheUsageRecords()
    {
        var analysis = CollectionMarkdownGenerator.GenerateParameterAnalysis(View(), Format());

        Assert.Multiple(() =>
        {
            Assert.That(analysis, Does.Contain("| @id | Int32 | ✓ All | `1` |"));
            Assert.That(analysis, Does.Contain("param0 --> query1"));
        });
    }

    [Test]
    public void GenerateParameterAnalysis_EmptyView_HasNoParameters() =>
        Assert.That(
            CollectionMarkdownGenerator.GenerateParameterAnalysis(new StubView(), Format()),
            Does.Contain("No parameters are used in this collection."));

    [Test]
    public void GenerateParameterDependencyDiagram_UsesTheQueries()
    {
        var diagram = CollectionMarkdownGenerator.GenerateParameterDependencyDiagram(View(), Format());

        Assert.Multiple(() =>
        {
            Assert.That(diagram, Does.Contain("param0 --> query0"));
            Assert.That(diagram, Does.Contain("param0 --> query1"));
        });
    }

    [Test]
    public void GenerateQueryCompositionReport_HasOneSectionPerQuery()
    {
        var report = CollectionMarkdownGenerator.GenerateQueryCompositionReport(View(), Format());

        Assert.Multiple(() =>
        {
            Assert.That(report, Does.Contain("### Query #0"));
            Assert.That(report, Does.Contain("### Query #1"));
            Assert.That(report, Does.Not.Contain("### Query #2"));
            Assert.That(report, Does.Contain("| Columns | 2 |"));
        });
    }

    [Test]
    public void GenerateBatchFlowDiagram_UsesTheQueryCountAndLabels()
    {
        var diagram = CollectionMarkdownGenerator.GenerateBatchFlowDiagram(View(), "BEGIN", "COMMIT");

        Assert.That(diagram, Is.EqualTo(CollectionReportWriter.BatchFlowDiagram(2, "BEGIN", "COMMIT")));
    }
}
