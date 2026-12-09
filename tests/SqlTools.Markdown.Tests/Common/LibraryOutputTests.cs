using SqlTools.Markdown.Internal;
using SqlServerBreakdown = SqlTools.Breakdowns.SqlServer;
using PostgreSqlBreakdown = SqlTools.Breakdowns.PostgreSql;
using SnowflakeBreakdown = SqlTools.Breakdowns.Snowflake;
using SqlServerCollection = SqlTools.Markdown.SqlServer.QueryBreakdownCollectionGenerator;
using PostgreSqlCollection = SqlTools.Markdown.PostgreSql.QueryBreakdownCollectionGenerator;
using SnowflakeCollection = SqlTools.Markdown.Snowflake.QueryBreakdownCollectionGenerator;
using SqlServerDiagram = SqlTools.Markdown.SqlServer.QueryBreakdownGenerator;

namespace SqlTools.Markdown.Tests.Common;

/// <summary>
/// #41: parameters are shown with exactly one prefix, and Mermaid labels read as the SQL does.
/// </summary>
[TestFixture]
public class LibraryOutputTests
{
    // ---- Parameter labels ----

    [TestCase("@customerId", "@customerId")]
    [TestCase("customerId", "@customerId")]
    public void SqlServer_Label_AddsAnAtOnlyWhenMissing(string name, string expected) =>
        Assert.That(SqlServerCollection.Label(name), Is.EqualTo(expected));

    [TestCase(":id", "id")]
    [TestCase("@id", "id")]
    [TestCase("id", "id")]
    public void Snowflake_Bare_DropsThePrefix(string name, string expected) =>
        Assert.That(SnowflakeCollection.Bare(name), Is.EqualTo(expected));

    [TestCase("$1", "$1")]
    [TestCase("1", "$1")]
    [TestCase(":name", ":name")]
    [TestCase("@name", "@name")]
    [TestCase("name", ":name")]
    public void PostgreSql_FormatParameter_KeepsAnExistingPrefix(string name, string expected) =>
        Assert.That(PostgreSqlCollection.FormatParameter(name), Is.EqualTo(expected));

    [Test]
    public void SqlServer_BatchReport_ShowsParsedParametersWithOneAt()
    {
        var collection = new SqlServerBreakdown.QueryBreakdownCollection();
        collection.Add(SqlServerBreakdown.QueryBreakdown.Parse("SELECT id FROM orders WHERE customer_id = @customerId"));
        collection.Add(SqlServerBreakdown.QueryBreakdown.Parse("SELECT name FROM customers WHERE id = @customerId"));

        var report = SqlServerCollection.GenerateCollectionReport(collection);

        Assert.Multiple(() =>
        {
            Assert.That(report, Does.Contain("| @customerId |"));
            Assert.That(report, Does.Contain("[\"@customerId\"]"));
            Assert.That(report, Does.Not.Contain("@@customerId"));
        });
    }

    [Test]
    public void Snowflake_BatchReport_ShowsParsedParametersWithOnePrefix()
    {
        var collection = new SnowflakeBreakdown.QueryBreakdownCollection();
        collection.Add(SnowflakeBreakdown.QueryBreakdown.Parse("SELECT ID FROM ORDERS WHERE CUSTOMER_ID = :customerId"));

        var report = SnowflakeCollection.GenerateCollectionReport(collection);

        Assert.Multiple(() =>
        {
            Assert.That(report, Does.Contain(":customerId"));
            Assert.That(report, Does.Not.Contain("::customerId"));
            Assert.That(report, Does.Not.Contain("@:customerId"));
            Assert.That(report, Does.Not.Contain("@@customerId"));
        });
    }

    [Test]
    public void PostgreSql_BatchReport_ShowsPositionalParametersAsWritten()
    {
        var collection = new PostgreSqlBreakdown.QueryBreakdownCollection();
        collection.Add(PostgreSqlBreakdown.QueryBreakdown.Parse("SELECT id FROM orders WHERE customer_id = $1"));

        var report = PostgreSqlCollection.GenerateCollectionReport(collection);

        Assert.Multiple(() =>
        {
            Assert.That(report, Does.Contain("$1"));
            Assert.That(report, Does.Not.Contain(":$1"));
        });
    }

    // ---- Mermaid labels ----

    [TestCase("COUNT(o.OrderId)", "COUNT(o.OrderId)")]
    [TestCase("a[0] {x}", "a[0] {x}")]
    [TestCase("o.OrderDate >= @since", "o.OrderDate #gt;= @since")]
    [TestCase("a < b", "a #lt; b")]
    [TestCase("name = \"x\"", "name = #quot;x#quot;")]
    [TestCase("#temp;", "#35;temp;")]
    [TestCase("", "")]
    public void EscapeLabel_EscapesOnlyWhatAQuotedLabelNeeds(string text, string expected) =>
        Assert.That(MermaidText.EscapeLabel(text), Is.EqualTo(expected));

    [Test]
    public void QueryDiagram_LabelsReadAsTheSqlDoes()
    {
        var query = SqlServerBreakdown.QueryBreakdown.Parse(
            "SELECT COUNT(o.OrderId) AS n FROM dbo.Orders o WHERE o.OrderDate >= @since GROUP BY o.Region");

        var diagram = SqlServerDiagram.GenerateMermaidDiagram(query);

        Assert.Multiple(() =>
        {
            Assert.That(diagram, Does.Contain("COUNT(o.OrderId)"));
            Assert.That(diagram, Does.Contain("o.OrderDate #gt;= @since"));
            Assert.That(diagram, Does.Contain("<br/>"));
            Assert.That(diagram, Does.Not.Contain("&#"));
            Assert.That(diagram, Does.Not.Contain("&gt;"));
        });
    }
}
