using SqlTools.Breakdowns.SqlAnywhere;
using SqlTools.Markdown.SqlAnywhere;

namespace SqlTools.Markdown.Tests.SqlAnywhere;

/// <summary>#184: the SAP SQL Anywhere generators.</summary>
[TestFixture]
public class SqlAnywhereGeneratorTests
{
    private const string Paged =
        "SELECT TOP 10 START AT 21 c.name, o.total FROM customers c KEY JOIN orders o WHERE c.region = :region ORDER BY c.name FOR READ ONLY";

    private const string First = "SELECT FIRST name FROM customers NATURAL JOIN regions ORDER BY name";

    private const string Limited = "SELECT id FROM customers UNION ALL SELECT id FROM prospects ORDER BY id LIMIT 5";

    private const string TransactSql = "SELECT TOP 5 name FROM #recent WHERE added > @since ORDER BY added DESC";

    private static QueryBreakdownCollection Script(string script, SqlAnywhereSyntax syntax = SqlAnywhereSyntax.Watcom)
    {
        var collection = new QueryBreakdownCollection(syntax);
        collection.ParseScript(script);
        return collection;
    }

    [Test]
    public void GenerateMermaidDiagram_ShowsStartAtAsOffset_TopAsFetch_AndTheOptionsAfterThePaging()
    {
        var diagram = QueryBreakdownGenerator.GenerateMermaidDiagram(QueryBreakdown.Parse(Paged), "Page 3");

        string[] inOrder = ["FROM<br/>customers c KEY JOIN orders o", "c.region = :region", "ORDER BY<br/>c.name", "OFFSET<br/>20", "FETCH<br/>10", "OPTIONS<br/>FOR READ ONLY", "End("];
        Assert.Multiple(() =>
        {
            Assert.That(diagram, Does.StartWith("### Page 3"));
            Assert.That(inOrder.Select(node => diagram.IndexOf(node, StringComparison.Ordinal)), Is.Ordered.And.All.GreaterThan(0), diagram);
        });
    }

    [Test]
    public void GenerateMermaidDiagram_ShowsASetOperation_BeforeOrderBy_AndNoOptionsWhenThereAreNone()
    {
        var diagram = QueryBreakdownGenerator.GenerateMermaidDiagram(QueryBreakdown.Parse(Limited));

        string[] inOrder = ["FROM<br/>customers", "SET OPERATION<br/>UNION ALL", "ORDER BY<br/>id", "FETCH<br/>5", "End("];
        Assert.Multiple(() =>
        {
            Assert.That(inOrder.Select(node => diagram.IndexOf(node, StringComparison.Ordinal)), Is.Ordered.And.All.GreaterThan(0), diagram);
            Assert.That(diagram, Does.Not.Contain("OPTIONS"));
        });
    }

    [Test]
    public void StatementDiagrams_AreSqlServers_WithNamesMermaidCanRead()
    {
        Assert.Multiple(() =>
        {
            Assert.That(SqlStatementGenerator.GenerateSequenceDiagram(QueryBreakdown.Parse(Paged), "Flow"), Does.StartWith("### Flow").And.Contain("sequenceDiagram"));
            Assert.That(
                SqlStatementGenerator.GenerateEntityRelationshipDiagram(["[GROUPO].[Customers]", "\"DBA\".\"orders\""]),
                Does.Contain("    GROUPO_Customers {").And.Contain("    DBA_orders {"));
        });
    }

    [Test]
    public void GenerateCollectionReport_HasEverySection_AndLeavesOutWhatIsntAQuery()
    {
        // A CALL, a transaction, an INSERT and a block are statements of the script, but not queries.
        var report = QueryBreakdownCollectionGenerator.GenerateCollectionReport(
            Script($"CALL close_month(2026);\nBEGIN TRANSACTION;\nINSERT INTO prices (id, price) ON EXISTING UPDATE VALUES (1, 9.5);\nCOMMIT;\n"
                + $"{Paged};\nBEGIN\n  DECLARE n INT;\n  SET n = 1;\nEND;\ngo\nSELECT name FROM customers WHERE region = :region;"),
            "Customer queries");

        Assert.That(report, Does.StartWith("# Customer queries")
            .And.Contain("| Total Queries | 2 |")
            .And.Contain("## SQL Anywhere Features")
            .And.Contain("| TOP | ✓ Yes | 1 |")
            .And.Contain("| START AT | ✓ Yes | 1 |")
            .And.Contain("| LIMIT | ✗ No | 0 |")
            .And.Contain("| :region | NULL | ✓ All |"));
    }

    [Test]
    public void FeaturesAnalysis_CountsEachFeature()
    {
        var collection = Script($"{Paged};\n{First};\n{Limited};");

        Assert.Multiple(() =>
        {
            Assert.That(QueryBreakdownCollectionGenerator.GenerateSqlAnywhereFeaturesAnalysis(collection), Does.Contain("| TOP | ✓ Yes | 1 |")
                .And.Contain("| START AT | ✓ Yes | 1 |")
                .And.Contain("| FIRST | ✓ Yes | 1 |")
                .And.Contain("| LIMIT | ✓ Yes | 1 |")
                .And.Contain("| KEY JOIN | ✓ Yes | 1 |")
                .And.Contain("| NATURAL JOIN | ✓ Yes | 1 |")
                .And.Contain("| Query Options | ✓ Yes | 1 |")
                .And.Contain("| Set Operations | ✓ Yes | 1 |"));
            Assert.That(QueryBreakdownCollectionGenerator.GenerateQueryCompositionReport(collection),
                Does.Contain("**SQL Anywhere Features:** TOP, START AT, KEY JOIN, Query Options")
                .And.Contain("**SQL Anywhere Features:** FIRST, NATURAL JOIN")
                .And.Contain("**SQL Anywhere Features:** LIMIT, Set Operations"));
        });
    }

    [Test]
    public void Sections_CanBeWrittenOnTheirOwn_InTransactSql()
    {
        var collection = Script(TransactSql, SqlAnywhereSyntax.TransactSql);

        Assert.Multiple(() =>
        {
            Assert.That(QueryBreakdownCollectionGenerator.GenerateCollectionSummary(collection), Does.Contain("| Total Queries | 1 |"));
            Assert.That(QueryBreakdownCollectionGenerator.GenerateParameterAnalysis(collection), Does.Contain("@since"));
            Assert.That(QueryBreakdownCollectionGenerator.GenerateParameterDependencyDiagram(collection), Does.Contain("param0 --> query0"));
            Assert.That(QueryBreakdownCollectionGenerator.GenerateQueryCompositionReport(collection), Does.Contain("### Query #0"));
            Assert.That(QueryBreakdownCollectionGenerator.GenerateBatchFlowDiagram(collection, includeTransaction: true), Does.Contain("[\"BEGIN TRANSACTION\"]"));
        });
    }

    [Test]
    public void FormatParameter_KeepsHowItWasWritten()
    {
        Assert.Multiple(() =>
        {
            Assert.That(QueryBreakdownCollectionGenerator.FormatParameter(":region"), Is.EqualTo(":region"));
            Assert.That(QueryBreakdownCollectionGenerator.FormatParameter("@since"), Is.EqualTo("@since"));
            Assert.That(QueryBreakdownCollectionGenerator.FormatParameter("?"), Is.EqualTo("?"));
            Assert.That(QueryBreakdownCollectionGenerator.FormatParameter("region"), Is.EqualTo(":region"));
        });
    }
}
