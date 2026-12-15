using SqlTools.Breakdowns.Oracle;
using SqlTools.Markdown.Oracle;

namespace SqlTools.Markdown.Tests.Oracle;

/// <summary>#204: the Oracle generators.</summary>
[TestFixture]
public class OracleGeneratorTests
{
    private const string Employees = "SELECT id, name FROM employees WHERE dept_id = :dept FETCH FIRST 10 ROWS ONLY";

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
            Assert.That(diagram, Does.Contain("dept_id = :dept"));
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
    public void GenerateEntityRelationshipDiagram_ListsTheTables()
    {
        var diagram = SqlStatementGenerator.GenerateEntityRelationshipDiagram(["hr.employees", "DUAL"]);

        Assert.That(diagram, Does.Contain("erDiagram").And.Contain("hr_employees {").And.Contain("DUAL {"));
    }

    [Test]
    public void GenerateCollectionReport_HasEverySection_WithParametersAsWritten()
    {
        var report = QueryBreakdownCollectionGenerator.GenerateCollectionReport(
            Script($"{Employees};\nSELECT SYSDATE FROM dual;"), "Employee queries");

        Assert.Multiple(() =>
        {
            Assert.That(report, Does.StartWith("# Employee queries"));
            Assert.That(report, Does.Contain("| Total Queries | 2 |"));
            Assert.That(report, Does.Contain("| :dept | NULL | 1/2 |"));
            Assert.That(report, Does.Contain("[\":dept\"]"));
            Assert.That(report, Does.Not.Contain("::dept"));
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
    public void GenerateBatchFlowDiagram_AddsOnlyACommit()
    {
        var collection = Script(Employees);

        var plain = QueryBreakdownCollectionGenerator.GenerateBatchFlowDiagram(collection);
        var committed = QueryBreakdownCollectionGenerator.GenerateBatchFlowDiagram(collection, includeCommit: true);

        Assert.Multiple(() =>
        {
            Assert.That(plain, Does.Not.Contain("COMMIT"));
            Assert.That(committed, Does.Contain("[\"COMMIT\"]"));
            Assert.That(committed, Does.Not.Contain("BEGIN"));
        });
    }

    [TestCase(true, "NUMBER(1)")]
    [TestCase(20, "NUMBER")]
    [TestCase(1.5f, "BINARY_FLOAT")]
    [TestCase(1.5d, "BINARY_DOUBLE")]
    [TestCase("x", "VARCHAR2")]
    [TestCase('x', "UNKNOWN")]
    public void GenerateParameterAnalysis_NamesOracleTypes(object value, string type)
    {
        var query = QueryBreakdown.Parse(Employees);
        query.AddParameter("dept", value);

        var analysis = QueryBreakdownCollectionGenerator.GenerateParameterAnalysis([query]);

        Assert.That(analysis, Does.Contain($"| :dept | {type} | ✓ All |"));
    }

    [TestCase(":dept", ":dept")]
    [TestCase("dept", ":dept")]
    [TestCase("@dept", ":dept")]
    [TestCase("1", ":1")]
    public void FormatParameter_HasOneColon(string name, string expected) =>
        Assert.That(QueryBreakdownCollectionGenerator.FormatParameter(name), Is.EqualTo(expected));
}
