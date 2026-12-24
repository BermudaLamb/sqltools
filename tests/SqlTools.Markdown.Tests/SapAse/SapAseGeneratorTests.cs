using SqlTools.Breakdowns.SapAse;
using SqlTools.Markdown.SapAse;

namespace SqlTools.Markdown.Tests.SapAse;

/// <summary>#183: the SAP ASE generators.</summary>
[TestFixture]
public class SapAseGeneratorTests
{
    private const string Top = "SELECT TOP 10 name, total FROM sales..orders WHERE customer_id = @customer ORDER BY total DESC";

    private const string Totals =
        "SELECT c.region, o.total FROM customers c, orders o WHERE c.id *= o.customer_id ORDER BY c.region COMPUTE SUM(o.total) BY c.region";

    private const string Paged = "SELECT id FROM customers ORDER BY id ROWS LIMIT 10 OFFSET 20 AT ISOLATION READ UNCOMMITTED";

    private const string Union = "SELECT id FROM customers UNION ALL SELECT id FROM prospects ORDER BY id";

    private static QueryBreakdownCollection Script(string script)
    {
        var collection = new QueryBreakdownCollection();
        collection.ParseScript(script);
        return collection;
    }

    [Test]
    public void GenerateMermaidDiagram_ShowsTopsCountAsFetch()
    {
        var diagram = QueryBreakdownGenerator.GenerateMermaidDiagram(QueryBreakdown.Parse(Top), "Biggest");

        Assert.Multiple(() =>
        {
            Assert.That(diagram, Does.StartWith("### Biggest"));
            Assert.That(diagram, Does.Contain("FROM<br/>sales..orders"));
            Assert.That(diagram, Does.Contain("customer_id = @customer"));
            Assert.That(diagram, Does.Contain("FETCH<br/>10"));
            Assert.That(diagram, Does.Not.Contain("COMPUTE").And.Not.Contain("OPTIONS"));
        });
    }

    [Test]
    public void GenerateMermaidDiagram_ShowsComputeAndOptions_AfterThePaging()
    {
        var totals = QueryBreakdownGenerator.GenerateMermaidDiagram(QueryBreakdown.Parse(Totals));
        var paged = QueryBreakdownGenerator.GenerateMermaidDiagram(QueryBreakdown.Parse(Paged));

        string[] totalsInOrder = ["WHERE", "ORDER BY<br/>c.region", "COMPUTE<br/>COMPUTE SUM(o.total) BY c.region", "End("];
        string[] pagedInOrder = ["ORDER BY<br/>id", "OFFSET<br/>20", "FETCH<br/>10", "OPTIONS<br/>AT ISOLATION READ UNCOMMITTED", "End("];
        Assert.Multiple(() =>
        {
            Assert.That(totalsInOrder.Select(node => totals.IndexOf(node, StringComparison.Ordinal)), Is.Ordered.And.All.GreaterThan(0), totals);
            Assert.That(pagedInOrder.Select(node => paged.IndexOf(node, StringComparison.Ordinal)), Is.Ordered.And.All.GreaterThan(0), paged);
        });
    }

    [Test]
    public void GenerateMermaidDiagram_ShowsASetOperation_BeforeOrderBy()
    {
        var diagram = QueryBreakdownGenerator.GenerateMermaidDiagram(QueryBreakdown.Parse(Union));

        string[] inOrder = ["FROM<br/>customers", "SET OPERATION<br/>UNION ALL", "ORDER BY<br/>id", "End("];
        Assert.That(inOrder.Select(node => diagram.IndexOf(node, StringComparison.Ordinal)), Is.Ordered.And.All.GreaterThan(0), diagram);
    }

    [Test]
    public void StatementDiagrams_AreSqlServers_WithNamesMermaidCanRead()
    {
        Assert.Multiple(() =>
        {
            Assert.That(SqlStatementGenerator.GenerateSequenceDiagram(QueryBreakdown.Parse(Top), "Flow"), Does.StartWith("### Flow").And.Contain("sequenceDiagram"));
            Assert.That(
                SqlStatementGenerator.GenerateEntityRelationshipDiagram(["[Sales].[Orders]", "\"hr\".\"employees\""]),
                Does.Contain("    Sales_Orders {").And.Contain("    hr_employees {"));
        });
    }

    [Test]
    public void GenerateCollectionReport_HasEverySection_AndLeavesOutWhatIsntAQuery()
    {
        // An EXEC, a transaction, an UPDATE and SET ROWCOUNT are statements of the script, but not queries.
        var report = QueryBreakdownCollectionGenerator.GenerateCollectionReport(
            Script($"SET ROWCOUNT 10\nBEGIN TRAN\nUPDATE orders SET flag = 1\nCOMMIT\ngo\n{Top}\nEXEC close_month 2026\ngo\nSELECT id FROM customers WHERE id = @customer\ngo"),
            "Sales queries");

        Assert.That(report, Does.StartWith("# Sales queries")
            .And.Contain("| Total Queries | 2 |")
            .And.Contain("## SAP ASE Features")
            .And.Contain("| TOP | ✓ Yes | 1 |")
            .And.Contain("| COMPUTE | ✗ No | 0 |")
            .And.Contain("| @customer | NULL | ✓ All |"));
    }

    [Test]
    public void FeaturesAnalysis_CountsEachFeature()
    {
        var collection = Script($"{Top}\ngo\n{Totals}\ngo\n{Paged}\ngo\n{Union}\ngo");

        Assert.Multiple(() =>
        {
            Assert.That(QueryBreakdownCollectionGenerator.GenerateSapAseFeaturesAnalysis(collection), Does.Contain("| TOP | ✓ Yes | 1 |")
                .And.Contain("| ROWS LIMIT | ✓ Yes | 1 |")
                .And.Contain("| COMPUTE | ✓ Yes | 1 |")
                .And.Contain("| Old Outer Joins (*= and =*) | ✓ Yes | 1 |")
                .And.Contain("| Query Options | ✓ Yes | 1 |")
                .And.Contain("| Set Operations | ✓ Yes | 1 |"));
            Assert.That(QueryBreakdownCollectionGenerator.GenerateQueryCompositionReport(collection),
                Does.Contain("**SAP ASE Features:** TOP")
                .And.Contain("**SAP ASE Features:** COMPUTE, Old Outer Joins (*= and =*)")
                .And.Contain("**SAP ASE Features:** ROWS LIMIT, Query Options")
                .And.Contain("**SAP ASE Features:** Set Operations"));
        });
    }

    [Test]
    public void Sections_CanBeWrittenOnTheirOwn()
    {
        var collection = Script(Top);

        Assert.Multiple(() =>
        {
            Assert.That(QueryBreakdownCollectionGenerator.GenerateCollectionSummary(collection), Does.Contain("| Total Queries | 1 |"));
            Assert.That(QueryBreakdownCollectionGenerator.GenerateParameterAnalysis(collection), Does.Contain("@customer"));
            Assert.That(QueryBreakdownCollectionGenerator.GenerateParameterDependencyDiagram(collection), Does.Contain("param0 --> query0"));
            Assert.That(QueryBreakdownCollectionGenerator.GenerateQueryCompositionReport(collection), Does.Contain("### Query #0"));
            Assert.That(QueryBreakdownCollectionGenerator.GenerateBatchFlowDiagram(collection, includeTransaction: true), Does.Contain("[\"BEGIN TRAN\"]"));
        });
    }
}
