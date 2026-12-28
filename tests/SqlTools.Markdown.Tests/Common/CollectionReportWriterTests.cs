using SqlTools.Breakdowns.SqlServer;
using SqlTools.Markdown.Common;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces.QueryEngine;
using static SqlTools.Markdown.Tests.Common.TestFormats;

namespace SqlTools.Markdown.Tests.Common;

[TestFixture]
public class CollectionReportWriterTests
{
    // ---- CollectionReport ----

    [Test]
    public void CollectionReport_WithTitle_HeadsTheReport_AndSeparatesSections()
    {
        var report = CollectionReportWriter.CollectionReport("Nightly", [Lines("A"), Lines("B")]);

        Assert.That(report, Is.EqualTo(Lines("# Nightly", "", "A", "", "B")));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void CollectionReport_WithoutTitle_HasNoHeading(string? title)
    {
        var report = CollectionReportWriter.CollectionReport(title, [Lines("A")]);

        Assert.That(report, Is.EqualTo(Lines("A")));
    }

    [Test]
    public void CollectionReport_NoSections_IsJustTheHeading()
    {
        Assert.Multiple(() =>
        {
            Assert.That(CollectionReportWriter.CollectionReport("T", []), Is.EqualTo(Lines("# T", "")));
            Assert.That(CollectionReportWriter.CollectionReport(null, []), Is.Empty);
        });
    }

    // ---- CollectionSummary ----

    [TestCase(0, 0, 0, 0)]
    [TestCase(3, 2, 7, 4)]
    public void CollectionSummary_ListsEachCount(int queries, int parameters, int columns, int tables)
    {
        var summary = CollectionReportWriter.CollectionSummary(queries, parameters, columns, tables);

        Assert.Multiple(() =>
        {
            Assert.That(summary, Does.StartWith("## Collection Summary"));
            Assert.That(summary, Does.Contain($"| Total Queries | {queries} |"));
            Assert.That(summary, Does.Contain($"| Total Parameters | {parameters} |"));
            Assert.That(summary, Does.Contain($"| Total Columns Selected | {columns} |"));
            Assert.That(summary, Does.Contain($"| Unique Tables | {tables} |"));
        });
    }

    // ---- ParameterAnalysis ----

    [Test]
    public void ParameterAnalysis_NoParameters_SaysSo_AndHasNoDiagram()
    {
        var analysis = CollectionReportWriter.ParameterAnalysis([], [MakeQuery("id", "t")], Format());

        Assert.Multiple(() =>
        {
            Assert.That(analysis, Does.Contain("No parameters are used in this collection."));
            Assert.That(analysis, Does.Not.Contain("| Parameter |"));
            Assert.That(analysis, Does.Not.Contain("```mermaid"));
        });
    }

    [Test]
    public void ParameterAnalysis_ListsParametersByName_WithUsage_AndTheDiagram()
    {
        ParameterUsageRecord[] records =
        [
            new("region", "East", 1, 2, false),
            new("id", 5, 2, 2, true),
            new("missing", null, 1, 2, false),
        ];
        var queries = new[] { MakeQuery("id", "a", ("@id", 5), ("@region", "East")), MakeQuery("id", "b", ("@id", 5)) };

        var analysis = CollectionReportWriter.ParameterAnalysis(records, queries, Format());

        Assert.Multiple(() =>
        {
            Assert.That(analysis, Does.Contain("| @id | Int32 | ✓ All | `5` |"));
            Assert.That(analysis, Does.Contain("| @region | String | 1/2 | `East` |"));
            Assert.That(analysis, Does.Contain("| @missing | Unknown | 1/2 | `NULL` |"));
            Assert.That(analysis.IndexOf("@id |", StringComparison.Ordinal), Is.LessThan(analysis.IndexOf("@missing |", StringComparison.Ordinal)));
            Assert.That(analysis.IndexOf("@missing |", StringComparison.Ordinal), Is.LessThan(analysis.IndexOf("@region |", StringComparison.Ordinal)));
            Assert.That(analysis, Does.Contain("### Parameter Dependency Diagram"));
            Assert.That(analysis, Does.Contain("```mermaid"));
        });
    }

    [Test]
    public void ParameterAnalysis_EscapesPipesBackslashesAndNewlines_InValues()
    {
        ParameterUsageRecord[] records = [new("p", "a|b\\c\nd", 1, 1, true)];

        var analysis = CollectionReportWriter.ParameterAnalysis(records, [], Format());

        Assert.That(analysis, Does.Contain(@"| `a\|b\\c\nd` |"));
    }

    // ---- ParameterDependencyDiagram ----

    [Test]
    public void ParameterDependencyDiagram_NoQueries_IsAnEmptyGraph()
    {
        var diagram = CollectionReportWriter.ParameterDependencyDiagram([], Format());

        Assert.Multiple(() =>
        {
            Assert.That(diagram, Does.StartWith("```mermaid"));
            Assert.That(diagram, Does.Contain("graph TD"));
            Assert.That(diagram, Does.Not.Contain("param0"));
            Assert.That(diagram, Does.Not.Contain("query0"));
        });
    }

    [Test]
    public void ParameterDependencyDiagram_LinksEachParameterToTheQueriesUsingIt()
    {
        var queries = new List<QueryBreakdown>
        {
            MakeQuery("id", "a", ("@a", 1)),
            MakeQuery("id", "b", ("@A", 1), ("@b", 2)),   // @A is the same parameter as @a
            MakeQuery("id", "c"),
        };

        var diagram = CollectionReportWriter.ParameterDependencyDiagram(queries, Format());

        Assert.Multiple(() =>
        {
            Assert.That(diagram, Does.Contain("param0[\":@a\"]"));
            Assert.That(diagram, Does.Contain("param1[\":@b\"]"));
            Assert.That(diagram, Does.Not.Contain("param2"));
            Assert.That(diagram, Does.Contain("style param0 fill:#param"));
            Assert.That(diagram, Does.Contain("query0[\"Query #0: SELECT\"]"));
            Assert.That(diagram, Does.Contain("style query0 fill:#query"));
            Assert.That(diagram, Does.Contain("param0 --> query0"));
            Assert.That(diagram, Does.Contain("param0 --> query1"));
            Assert.That(diagram, Does.Contain("param1 --> query1"));
            Assert.That(diagram, Does.Not.Contain("--> query2"));
        });
    }

    [Test]
    public void ParameterDependencyDiagram_IncludesParsedParameters()
    {
        var query = new QueryBreakdown("id", "t");
        query.AddParameter("id", 1);

        var diagram = CollectionReportWriter.ParameterDependencyDiagram(new[] { query }, Format());

        Assert.That(diagram, Does.Contain("--> query0"));
    }

    [Test]
    public void ParameterDependencyDiagram_NamesQueriesWithoutASelect_ByTheirFrom_OrAsQuery()
    {
        var fromOnly = new QueryBreakdown();
        fromOnly.FromClause.Clause = "t";

        var diagram = CollectionReportWriter.ParameterDependencyDiagram(new[] { fromOnly, new QueryBreakdown() }, Format());

        Assert.Multiple(() =>
        {
            Assert.That(diagram, Does.Contain("query0[\"Query #0: FROM\"]"));
            Assert.That(diagram, Does.Contain("query1[\"Query #1: QUERY\"]"));
        });
    }

    // ---- QueryCompositionReport ----

    [Test]
    public void QueryCompositionReport_FullQuery_MarksEveryClause_AndListsParametersAndCtes()
    {
        var query = new QueryBreakdown("id, name, region", "Users", "id = @id", "name");
        query.GroupByClause.Clause = "region";
        query.HavingClause.Clause = "COUNT(*) > 1";
        query.AddWithClause("recent", new QueryBreakdown("id", "orders"));
        query.Parameters["@id"] = 7;
        query.Parameters["@none"] = null!;

        var report = CollectionReportWriter.QueryCompositionReport(new[] { query }, Format());

        Assert.Multiple(() =>
        {
            Assert.That(report, Does.StartWith("## Query Composition Report"));
            Assert.That(report, Does.Contain("### Query #0"));
            foreach (var clause in new[] { "SELECT", "FROM", "WHERE", "GROUP BY", "HAVING", "ORDER BY" })
            {
                Assert.That(report, Does.Contain($"| {clause} Clause | ✓ Yes |"), clause);
            }
            Assert.That(report, Does.Contain("| CTE (WITH) | ✓ Yes |"));
            Assert.That(report, Does.Contain("| Columns | 3 |"));
            Assert.That(report, Does.Contain("**Parameters Used:**"));
            Assert.That(report, Does.Contain("- `:@id` = `7`"));
            Assert.That(report, Does.Contain("- `:@none` = `NULL`"));
            Assert.That(report, Does.Contain("**CTEs Defined:**"));
            Assert.That(report, Does.Contain("- `recent`"));
        });
    }

    [Test]
    public void QueryCompositionReport_EmptyQuery_MarksEveryClauseAbsent_AndOmitsTheLists()
    {
        var report = CollectionReportWriter.QueryCompositionReport(new[] { new QueryBreakdown() }, Format());

        Assert.Multiple(() =>
        {
            Assert.That(report, Does.Contain("| SELECT Clause | ✗ No |"));
            Assert.That(report, Does.Contain("| FROM Clause | ✗ No |"));
            Assert.That(report, Does.Contain("| WHERE Clause | ✗ No |"));
            Assert.That(report, Does.Contain("| HAVING Clause | ✗ No |"));
            Assert.That(report, Does.Contain("| CTE (WITH) | ✗ No |"));
            Assert.That(report, Does.Contain("| Columns | 0 |"));
            Assert.That(report, Does.Contain("| Parameters | 0 |"));
            Assert.That(report, Does.Not.Contain("**Parameters Used:**"));
            Assert.That(report, Does.Not.Contain("**CTEs Defined:**"));
        });
    }

    [Test]
    public void QueryCompositionReport_CountsParsedParameters()
    {
        var query = new QueryBreakdown("id", "t");
        query.AddParameter("id", 1);

        var report = CollectionReportWriter.QueryCompositionReport(new[] { query }, Format());

        Assert.Multiple(() =>
        {
            Assert.That(report, Does.Contain("| Parameters | 1 |"));
            Assert.That(report, Does.Contain("**Parameters Used:**"));
        });
    }

    [Test]
    public void QueryCompositionReport_WithoutTheHavingRow_LeavesItOut()
    {
        var report = CollectionReportWriter.QueryCompositionReport(new[] { MakeQuery("id", "t") }, Format(includeHavingRow: false));

        Assert.That(report, Does.Not.Contain("HAVING"));
    }

    [Test]
    public void QueryCompositionReport_NumbersEachQuery_AndRunsTheExtraHookForEach()
    {
        var seen = new List<QueryBreakdown>();
        var queries = new[] { MakeQuery("id", "a"), MakeQuery("id", "b") };

        var report = CollectionReportWriter.QueryCompositionReport(queries, Format(), (sb, q) =>
        {
            seen.Add(q);
            sb.AppendLine("EXTRA");
        });

        Assert.Multiple(() =>
        {
            Assert.That(report, Does.Contain("### Query #0"));
            Assert.That(report, Does.Contain("### Query #1"));
            Assert.That(seen, Is.EqualTo(queries));
            Assert.That(report.Split("EXTRA").Length - 1, Is.EqualTo(2));
        });
    }

    [Test]
    public void QueryCompositionReport_NoQueries_IsJustTheHeading()
    {
        var report = CollectionReportWriter.QueryCompositionReport(Array.Empty<QueryBreakdown>(), Format());

        Assert.That(report, Is.EqualTo(Lines("## Query Composition Report", "")));
    }

    // ---- BatchFlowDiagram ----

    private static string Diagram(params string[] body) =>
        Lines(["```mermaid", "flowchart TD", "", .. body.Select(b => "    " + b), "```", ""]);

    [Test]
    public void BatchFlowDiagram_NoQueries_NoLabels_GoesStraightToTheEnd() =>
        Assert.That(
            CollectionReportWriter.BatchFlowDiagram(0, null, null),
            Is.EqualTo(Diagram("Start([Batch Start]) --> End([Batch Complete])")));

    // With no open label the close label is ignored too.
    [Test]
    public void BatchFlowDiagram_NoQueries_OnlyACloseLabel_IgnoresIt() =>
        Assert.That(
            CollectionReportWriter.BatchFlowDiagram(0, null, "COMMIT"),
            Is.EqualTo(Diagram("Start([Batch Start]) --> End([Batch Complete])")));

    [Test]
    public void BatchFlowDiagram_NoQueries_OnlyAnOpenLabel() =>
        Assert.That(
            CollectionReportWriter.BatchFlowDiagram(0, "BEGIN", null),
            Is.EqualTo(Diagram(
                "Start([Batch Start]) --> node0[\"BEGIN\"]",
                "node0 --> End([Batch Complete])")));

    [Test]
    public void BatchFlowDiagram_NoQueries_BothLabels() =>
        Assert.That(
            CollectionReportWriter.BatchFlowDiagram(0, "BEGIN", "COMMIT"),
            Is.EqualTo(Diagram(
                "Start([Batch Start]) --> node0[\"BEGIN\"]",
                "node0 --> node1[\"COMMIT\"]",
                "node1 --> End([Batch Complete])")));

    [Test]
    public void BatchFlowDiagram_OneQuery_NoLabels() =>
        Assert.That(
            CollectionReportWriter.BatchFlowDiagram(1, null, null),
            Is.EqualTo(Diagram(
                "Start([Batch Start]) --> node0",
                "node0[\"Query 0\"] --> End([Batch Complete])")));

    [Test]
    public void BatchFlowDiagram_ManyQueries_BothLabels() =>
        Assert.That(
            CollectionReportWriter.BatchFlowDiagram(2, "BEGIN", "COMMIT"),
            Is.EqualTo(Diagram(
                "node0[\"BEGIN\"]",
                "Start([Batch Start]) --> node0",
                "node0 --> node1",
                "node1[\"Query 0\"] --> node2",
                "node2[\"Query 1\"] --> node3",
                "node3[\"COMMIT\"]",
                "node3 --> End([Batch Complete])")));

    [Test]
    public void BatchFlowDiagram_ManyQueries_OnlyACloseLabel() =>
        Assert.That(
            CollectionReportWriter.BatchFlowDiagram(3, null, "COMMIT"),
            Is.EqualTo(Diagram(
                "Start([Batch Start]) --> node0",
                "node0[\"Query 0\"] --> node1",
                "node1[\"Query 1\"] --> node2",
                "node2[\"Query 2\"] --> node3",
                "node3[\"COMMIT\"]",
                "node3 --> End([Batch Complete])")));
}
