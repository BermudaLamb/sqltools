using SqlTools.Breakdowns.Redshift;
using SqlTools.Markdown.Redshift;

namespace SqlTools.Markdown.Tests.Redshift;

/// <summary>#182: the Redshift generators.</summary>
[TestFixture]
public class RedshiftGeneratorTests
{
    private const string Top = "SELECT TOP 10 name, total FROM sales.orders WHERE customer_id = $1 ORDER BY total DESC";

    private const string Regions =
        "SELECT region, LISTAGG(name, ', ') WITHIN GROUP (ORDER BY name) AS names, APPROXIMATE COUNT(DISTINCT id) AS n "
        + "FROM sales.customers GROUP BY region UNION ALL SELECT 'none', '', 0 FROM sales.empty ORDER BY region LIMIT 5";

    private const string Tree =
        "WITH RECURSIVE org (id, depth) AS (SELECT id, 1 FROM hr.employees WHERE manager_id IS NULL "
        + "UNION ALL SELECT e.id, o.depth + 1 FROM hr.employees e JOIN org o ON e.manager_id = o.id) SELECT id, depth FROM org";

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
            Assert.That(diagram, Does.Contain("FROM<br/>sales.orders"));
            Assert.That(diagram, Does.Contain("customer_id = $1"));
            Assert.That(diagram, Does.Contain("FETCH<br/>10"));
            Assert.That(diagram, Does.Not.Contain("SET OPERATION"));
        });
    }

    [Test]
    public void GenerateMermaidDiagram_ShowsASetOperation_BeforeOrderBy()
    {
        var diagram = QueryBreakdownGenerator.GenerateMermaidDiagram(QueryBreakdown.Parse(Regions));

        string[] inOrder = ["FROM<br/>sales.customers", "GROUP BY<br/>region", "SET OPERATION<br/>UNION ALL", "ORDER BY<br/>region", "FETCH<br/>5", "End("];
        Assert.That(inOrder.Select(node => diagram.IndexOf(node, StringComparison.Ordinal)), Is.Ordered.And.All.GreaterThan(0), diagram);
    }

    [Test]
    public void StatementDiagrams_AreSqlServers_WithNamesMermaidCanRead()
    {
        Assert.Multiple(() =>
        {
            Assert.That(SqlStatementGenerator.GenerateSequenceDiagram(QueryBreakdown.Parse(Top), "Flow"), Does.StartWith("### Flow").And.Contain("sequenceDiagram"));
            Assert.That(
                SqlStatementGenerator.GenerateEntityRelationshipDiagram(["\"Sales\".\"Orders\"", "hr.employees"]),
                Does.Contain("    Sales_Orders {").And.Contain("    hr_employees {"));
        });
    }

    [Test]
    public void GenerateCollectionReport_HasEverySection_AndLeavesOutWhatIsntAQuery()
    {
        // A COPY, an UNLOAD and a transaction are statements of the script, but not queries.
        var report = QueryBreakdownCollectionGenerator.GenerateCollectionReport(
            Script($"BEGIN;\nCOPY sales.orders FROM 's3://b/p/' IAM_ROLE default;\nCOMMIT;\n{Top};\n"
                + "UNLOAD ('SELECT 1') TO 's3://b/x_' IAM_ROLE default;\nSELECT id FROM sales.customers WHERE id = $1;"),
            "Sales queries");

        Assert.That(report, Does.StartWith("# Sales queries")
            .And.Contain("| Total Queries | 2 |")
            .And.Contain("## Redshift Features")
            .And.Contain("| TOP | ✓ Yes | 1 |")
            .And.Contain("| LISTAGG … WITHIN GROUP | ✗ No | 0 |")
            .And.Contain("| $1 | NULL | ✓ All |"));
    }

    [Test]
    public void FeaturesAnalysis_CountsEachFeature()
    {
        var collection = Script($"{Regions};\n{Top};\n{Tree};");

        Assert.Multiple(() =>
        {
            Assert.That(QueryBreakdownCollectionGenerator.GenerateRedshiftFeaturesAnalysis(collection), Does.Contain("| TOP | ✓ Yes | 1 |")
                .And.Contain("| LISTAGG … WITHIN GROUP | ✓ Yes | 1 |")
                .And.Contain("| APPROXIMATE COUNT | ✓ Yes | 1 |")
                .And.Contain("| Recursive CTE | ✓ Yes | 1 |")
                .And.Contain("| Set Operations | ✓ Yes | 1 |"));
            Assert.That(QueryBreakdownCollectionGenerator.GenerateQueryCompositionReport(collection),
                Does.Contain("**Redshift Features:** LISTAGG … WITHIN GROUP, APPROXIMATE COUNT, Set Operations")
                .And.Contain("**Redshift Features:** TOP")
                .And.Contain("**Redshift Features:** Recursive CTE"));
        });
    }

    [Test]
    public void Sections_CanBeWrittenOnTheirOwn()
    {
        var collection = Script(Top);

        Assert.Multiple(() =>
        {
            Assert.That(QueryBreakdownCollectionGenerator.GenerateCollectionSummary(collection), Does.Contain("| Total Queries | 1 |"));
            Assert.That(QueryBreakdownCollectionGenerator.GenerateParameterAnalysis(collection), Does.Contain("$1"));
            Assert.That(QueryBreakdownCollectionGenerator.GenerateParameterDependencyDiagram(collection), Does.Contain("param0 --> query0"));
            Assert.That(QueryBreakdownCollectionGenerator.GenerateQueryCompositionReport(collection), Does.Contain("### Query #0"));
            Assert.That(QueryBreakdownCollectionGenerator.GenerateBatchFlowDiagram(collection, includeTransaction: true), Does.Contain("[\"BEGIN\"]"));
        });
    }
}
