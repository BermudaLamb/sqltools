using SqlTools.Breakdowns.MariaDb;
using SqlTools.Markdown.MariaDb;

namespace SqlTools.Markdown.Tests.MariaDb;

/// <summary>#254: the MariaDB generators.</summary>
[TestFixture]
public class MariaDbGeneratorTests
{
    private const string Players = "SELECT id, name FROM players WHERE team_id = @team ORDER BY score DESC OFFSET 5 ROWS FETCH NEXT 10 ROWS ONLY";

    private static QueryBreakdownCollection Script(string script)
    {
        var collection = new QueryBreakdownCollection();
        collection.ParseScript(script);
        return collection;
    }

    [Test]
    public void GenerateMermaidDiagram_ShowsTheClausesAndPaging()
    {
        var diagram = QueryBreakdownGenerator.GenerateMermaidDiagram(QueryBreakdown.Parse(Players), "Players");

        Assert.Multiple(() =>
        {
            Assert.That(diagram, Does.StartWith("### Players"));
            Assert.That(diagram, Does.Contain("FROM<br/>players"));
            Assert.That(diagram, Does.Contain("OFFSET<br/>5"));
            Assert.That(diagram, Does.Contain("FETCH<br/>10"));
            Assert.That(diagram, Does.Not.Contain("SET OPERATION").And.Not.Contain("ROWS EXAMINED").And.Not.Contain("LOCK"));
        });
    }

    [Test]
    public void GenerateMermaidDiagram_ShowsMariaDbsOwnClauses_InTheOrderTheyRun()
    {
        var diagram = QueryBreakdownGenerator.GenerateMermaidDiagram(
            QueryBreakdown.Parse("SELECT id FROM a INTERSECT SELECT id FROM b ORDER BY id LIMIT 5 ROWS EXAMINED 1000 FOR UPDATE"));

        string[] inOrder = ["FROM<br/>a", "SET OPERATION<br/>INTERSECT SELECT id FROM b", "ORDER BY<br/>id", "FETCH<br/>5", "ROWS EXAMINED<br/>1000", "LOCK<br/>FOR UPDATE", "End("];
        Assert.That(inOrder.Select(node => diagram.IndexOf(node, StringComparison.Ordinal)), Is.Ordered.And.All.GreaterThan(0), diagram);
    }

    [Test]
    public void StatementDiagrams_AreMySqls()
    {
        Assert.Multiple(() =>
        {
            Assert.That(SqlStatementGenerator.GenerateSequenceDiagram(QueryBreakdown.Parse(Players), "Flow"), Does.StartWith("### Flow").And.Contain("sequenceDiagram"));
            Assert.That(SqlStatementGenerator.GenerateEntityRelationshipDiagram(["`order items`"]), Does.Contain("    order_items {"));
        });
    }

    [Test]
    public void GenerateCollectionReport_HasEverySection()
    {
        var report = QueryBreakdownCollectionGenerator.GenerateCollectionReport(Script($"{Players};\nSELECT id FROM teams WHERE a = ?;"), "Player queries");

        Assert.That(report, Does.StartWith("# Player queries")
            .And.Contain("| Total Queries | 2 |")
            .And.Contain("| @team | NULL | 1/2 |")
            .And.Contain("| ? | NULL | 1/2 |"));
    }

    [Test]
    public void Sections_CanBeWrittenOnTheirOwn()
    {
        var collection = Script(Players);

        Assert.Multiple(() =>
        {
            Assert.That(QueryBreakdownCollectionGenerator.GenerateCollectionSummary(collection), Does.Contain("| Total Queries | 1 |"));
            Assert.That(QueryBreakdownCollectionGenerator.GenerateParameterAnalysis(collection), Does.Contain("@team"));
            Assert.That(QueryBreakdownCollectionGenerator.GenerateParameterDependencyDiagram(collection), Does.Contain("param0 --> query0"));
            Assert.That(QueryBreakdownCollectionGenerator.GenerateQueryCompositionReport(collection), Does.Contain("### Query #0"));
            Assert.That(QueryBreakdownCollectionGenerator.GenerateBatchFlowDiagram(collection, includeTransaction: true), Does.Contain("[\"START TRANSACTION\"]"));
        });
    }
}
