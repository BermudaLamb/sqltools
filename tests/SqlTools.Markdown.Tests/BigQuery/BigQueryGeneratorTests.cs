using SqlTools.Breakdowns.BigQuery;
using SqlTools.Markdown.BigQuery;

namespace SqlTools.Markdown.Tests.BigQuery;

/// <summary>#285: the BigQuery generators.</summary>
[TestFixture]
public class BigQueryGeneratorTests
{
    private const string Teams = "SELECT team, points FROM `my-project.league.games` WHERE season = @season ORDER BY points DESC LIMIT 10 OFFSET 5";

    private const string Podium =
        "SELECT team, RANK() OVER w AS place FROM league.games WHERE season = 2026 QUALIFY place = 1 "
        + "WINDOW w AS (ORDER BY points DESC) UNION ALL SELECT team, 0 FROM league.byes ORDER BY team LIMIT 5";

    private static QueryBreakdownCollection Script(string script)
    {
        var collection = new QueryBreakdownCollection();
        collection.ParseScript(script);
        return collection;
    }

    [Test]
    public void GenerateMermaidDiagram_ShowsTheClausesAndPaging()
    {
        var diagram = QueryBreakdownGenerator.GenerateMermaidDiagram(QueryBreakdown.Parse(Teams), "Teams");

        Assert.Multiple(() =>
        {
            Assert.That(diagram, Does.StartWith("### Teams"));
            Assert.That(diagram, Does.Contain("FROM<br/>`my-project.league.games`"));
            Assert.That(diagram, Does.Contain("season = @season"));
            Assert.That(diagram, Does.Contain("OFFSET<br/>5"));
            Assert.That(diagram, Does.Contain("FETCH<br/>10"));
            Assert.That(diagram, Does.Not.Contain("QUALIFY").And.Not.Contain("WINDOW").And.Not.Contain("SET OPERATION"));
        });
    }

    [Test]
    public void GenerateMermaidDiagram_ShowsBigQuerysOwnClauses_InTheOrderTheyRun()
    {
        var diagram = QueryBreakdownGenerator.GenerateMermaidDiagram(QueryBreakdown.Parse(Podium));

        string[] inOrder =
        [
            "FROM<br/>league.games", "QUALIFY<br/>place = 1", "WINDOW<br/>w AS (ORDER BY points DESC)",
            "SET OPERATION<br/>UNION ALL SELECT team, 0 FROM league.byes", "ORDER BY<br/>team", "FETCH<br/>5", "End(",
        ];
        Assert.That(inOrder.Select(node => diagram.IndexOf(node, StringComparison.Ordinal)), Is.Ordered.And.All.GreaterThan(0), diagram);
    }

    [Test]
    public void StatementDiagrams_AreSqlServers_WithNamesMermaidCanRead()
    {
        Assert.Multiple(() =>
        {
            Assert.That(SqlStatementGenerator.GenerateSequenceDiagram(QueryBreakdown.Parse(Teams), "Flow"), Does.StartWith("### Flow").And.Contain("sequenceDiagram"));
            Assert.That(
                SqlStatementGenerator.GenerateEntityRelationshipDiagram(["`my-project.league.games`", "league.byes"]),
                Does.Contain("    my_project_league_games {").And.Contain("    league_byes {"));
        });
    }

    [Test]
    public void GenerateCollectionReport_HasEverySection()
    {
        var report = QueryBreakdownCollectionGenerator.GenerateCollectionReport(Script($"{Teams};\nSELECT id FROM league.teams WHERE a = ?;"), "League queries");

        Assert.That(report, Does.StartWith("# League queries")
            .And.Contain("| Total Queries | 2 |")
            .And.Contain("## BigQuery Features")
            .And.Contain("| QUALIFY | ✗ No | 0 |")
            .And.Contain("| @season | NULL | 1/2 |")
            .And.Contain("| ? | NULL | 1/2 |"));
    }

    [Test]
    public void GenerateCollectionReport_LeavesOutWhatIsntAQuery()
    {
        // A transaction and a block are statements of the script, but not queries.
        var report = QueryBreakdownCollectionGenerator.GenerateCollectionReport(
            Script($"BEGIN TRANSACTION;\n{Teams};\nBEGIN\n  SELECT 1;\nEND;\nCOMMIT TRANSACTION;"));

        Assert.That(report, Does.Contain("| Total Queries | 1 |"));
    }

    [Test]
    public void FeaturesAnalysis_CountsEachClause()
    {
        var collection = Script($"{Podium};\n{Teams};");

        Assert.Multiple(() =>
        {
            Assert.That(QueryBreakdownCollectionGenerator.GenerateBigQueryFeaturesAnalysis(collection), Does.Contain("| QUALIFY | ✓ Yes | 1 |")
                .And.Contain("| WINDOW | ✓ Yes | 1 |")
                .And.Contain("| Set Operations | ✓ Yes | 1 |"));
            Assert.That(QueryBreakdownCollectionGenerator.GenerateQueryCompositionReport(collection), Does.Contain("**BigQuery Features:** QUALIFY, WINDOW, Set Operations"));
        });
    }

    [Test]
    public void Sections_CanBeWrittenOnTheirOwn()
    {
        var collection = Script(Teams);

        Assert.Multiple(() =>
        {
            Assert.That(QueryBreakdownCollectionGenerator.GenerateCollectionSummary(collection), Does.Contain("| Total Queries | 1 |"));
            Assert.That(QueryBreakdownCollectionGenerator.GenerateParameterAnalysis(collection), Does.Contain("@season"));
            Assert.That(QueryBreakdownCollectionGenerator.GenerateParameterDependencyDiagram(collection), Does.Contain("param0 --> query0"));
            Assert.That(QueryBreakdownCollectionGenerator.GenerateQueryCompositionReport(collection), Does.Contain("### Query #0").And.Not.Contain("BigQuery Features"));
            Assert.That(QueryBreakdownCollectionGenerator.GenerateBatchFlowDiagram(collection, includeTransaction: true), Does.Contain("[\"BEGIN TRANSACTION\"]"));
        });
    }

    [TestCase("@season", "@season")]
    [TestCase("season", "@season")]
    [TestCase("?", "?")]
    public void FormatParameter_WritesItAsGoogleSqlDoes(string name, string expected)
        => Assert.That(QueryBreakdownCollectionGenerator.FormatParameter(name), Is.EqualTo(expected));
}
