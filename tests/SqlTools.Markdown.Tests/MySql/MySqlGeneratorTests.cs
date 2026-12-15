using SqlTools.Breakdowns.MySql;
using SqlTools.Markdown.MySql;

namespace SqlTools.Markdown.Tests.MySql;

/// <summary>#214: the MySQL generators.</summary>
[TestFixture]
public class MySqlGeneratorTests
{
    private const string Employees = "SELECT id, name FROM employees WHERE dept_id = @dept LIMIT 10";

    private static QueryBreakdownCollection Script(string script)
    {
        var collection = new QueryBreakdownCollection();
        collection.ParseScript(script);
        return collection;
    }

    [Test]
    public void GenerateMermaidDiagram_ShowsTheClausesAndPaging()
    {
        var diagram = QueryBreakdownGenerator.GenerateMermaidDiagram(QueryBreakdown.Parse(Employees), "Employees");

        Assert.Multiple(() =>
        {
            Assert.That(diagram, Does.StartWith("### Employees"));
            Assert.That(diagram, Does.Contain("flowchart TD"));
            Assert.That(diagram, Does.Contain("FROM<br/>employees"));
            Assert.That(diagram, Does.Contain("dept_id = @dept"));
            Assert.That(diagram, Does.Contain("FETCH<br/>10"));
        });
    }

    [Test]
    public void GenerateSequenceDiagram_ShowsTheStatement()
    {
        var diagram = SqlStatementGenerator.GenerateSequenceDiagram(QueryBreakdown.Parse(Employees), "Flow");

        Assert.Multiple(() =>
        {
            Assert.That(diagram, Does.StartWith("### Flow"));
            Assert.That(diagram, Does.Contain("sequenceDiagram"));
            Assert.That(diagram, Does.Contain("Execute Main Statement"));
        });
    }

    [Test]
    public void GenerateEntityRelationshipDiagram_ListsTheTables_WithoutBackticks()
    {
        var diagram = SqlStatementGenerator.GenerateEntityRelationshipDiagram(["shop.orders", "`order items`"]);

        Assert.That(diagram, Does.Contain("erDiagram").And.Contain("    shop_orders {").And.Contain("    order_items {"));
    }

    [Test]
    public void GenerateCollectionReport_HasEverySection_WithParametersAsWritten()
    {
        // Each ? counts in its query, but they have no names, so the report has one row for them.
        var report = QueryBreakdownCollectionGenerator.GenerateCollectionReport(
            Script($"{Employees};\nSELECT id FROM orders WHERE a = ? AND b = ?;"), "Employee queries");

        Assert.Multiple(() =>
        {
            Assert.That(report, Does.StartWith("# Employee queries"));
            Assert.That(report, Does.Contain("| Total Queries | 2 |"));
            Assert.That(report, Does.Contain("| Total Parameters | 2 |"));
            Assert.That(report, Does.Contain("| @dept | NULL | 1/2 |"));
            Assert.That(report, Does.Contain("| ? | NULL | 1/2 |"));
            Assert.That(report, Does.Contain("[\"@dept\"]").And.Contain("[\"?\"]"));
            Assert.That(report, Does.Contain("| Parameters | 2 |"));
            Assert.That(report, Does.Not.Contain("@?"));
            Assert.That(report, Does.Contain("| HAVING Clause |"));
        });
    }

    [Test]
    public void Sections_CanBeWrittenOnTheirOwn()
    {
        var collection = Script(Employees);

        Assert.Multiple(() =>
        {
            Assert.That(QueryBreakdownCollectionGenerator.GenerateCollectionSummary(collection), Does.Contain("| Total Queries | 1 |"));
            Assert.That(QueryBreakdownCollectionGenerator.GenerateParameterDependencyDiagram(collection), Does.Contain("param0 --> query0"));
            Assert.That(QueryBreakdownCollectionGenerator.GenerateQueryCompositionReport(collection), Does.Contain("### Query #0"));
        });
    }

    [Test]
    public void GenerateBatchFlowDiagram_CanBeInATransaction()
    {
        var collection = Script(Employees);

        var plain = QueryBreakdownCollectionGenerator.GenerateBatchFlowDiagram(collection);
        var inTransaction = QueryBreakdownCollectionGenerator.GenerateBatchFlowDiagram(collection, includeTransaction: true);

        Assert.Multiple(() =>
        {
            Assert.That(plain, Does.Not.Contain("TRANSACTION").And.Not.Contain("COMMIT"));
            Assert.That(inTransaction, Does.Contain("[\"START TRANSACTION\"]").And.Contain("[\"COMMIT\"]"));
        });
    }

    [TestCase("x", "VARCHAR")]
    [TestCase(true, "TINYINT(1)")]
    [TestCase((byte)1, "TINYINT")]
    [TestCase((short)1, "SMALLINT")]
    [TestCase(20, "INT")]
    [TestCase(20L, "BIGINT")]
    [TestCase(1.5d, "DOUBLE")]
    [TestCase(1.5f, "FLOAT")]
    [TestCase('x', "UNKNOWN")]
    public void GenerateParameterAnalysis_NamesMySqlTypes(object value, string type)
    {
        var query = QueryBreakdown.Parse(Employees);
        query.AddParameter("dept", value);

        var analysis = QueryBreakdownCollectionGenerator.GenerateParameterAnalysis([query]);

        Assert.That(analysis, Does.Contain($"| @dept | {type} | ✓ All |"));
    }

    [TestCase("@dept", "@dept")]
    [TestCase("dept", "@dept")]
    [TestCase(":dept", "@dept")]
    [TestCase("?", "?")]
    [TestCase("@?", "?")]
    public void FormatParameter_HasOneAt_AndLeavesAPlaceholderBare(string name, string expected) =>
        Assert.That(QueryBreakdownCollectionGenerator.FormatParameter(name), Is.EqualTo(expected));
}
