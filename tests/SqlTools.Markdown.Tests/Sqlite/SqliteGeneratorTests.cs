using SqlTools.Breakdowns.Sqlite;
using SqlTools.Markdown.Sqlite;

namespace SqlTools.Markdown.Tests.Sqlite;

/// <summary>#225: the SQLite generators.</summary>
[TestFixture]
public class SqliteGeneratorTests
{
    private const string Albums = "SELECT id, title FROM albums WHERE artist_id = :artist LIMIT 20, 10";

    private static QueryBreakdownCollection Script(string script)
    {
        var collection = new QueryBreakdownCollection();
        collection.ParseScript(script);
        return collection;
    }

    [Test]
    public void GenerateMermaidDiagram_ShowsTheClausesAndPaging()
    {
        var diagram = QueryBreakdownGenerator.GenerateMermaidDiagram(QueryBreakdown.Parse(Albums), "Albums");

        Assert.That(diagram, Does.StartWith("### Albums")
            .And.Contain("FROM<br/>albums")
            .And.Contain("artist_id = :artist")
            .And.Contain("OFFSET<br/>20")
            .And.Contain("FETCH<br/>10"));
    }

    [Test]
    public void GenerateSequenceDiagram_ShowsAQueryAndATrigger()
    {
        var trigger = TriggerBreakdown.Parse("CREATE TRIGGER t AFTER INSERT ON albums BEGIN UPDATE artists SET n = n + 1; END");

        Assert.Multiple(() =>
        {
            Assert.That(SqlStatementGenerator.GenerateSequenceDiagram(QueryBreakdown.Parse(Albums), "Flow"),
                Does.StartWith("### Flow").And.Contain("sequenceDiagram").And.Contain("Execute Main Statement"));
            Assert.That(SqlStatementGenerator.GenerateSequenceDiagram(trigger), Does.Contain("Execute Main Statement"));
        });
    }

    [Test]
    public void GenerateEntityRelationshipDiagram_ListsTheTables_WithoutTheirQuotes()
    {
        var diagram = SqlStatementGenerator.GenerateEntityRelationshipDiagram(["main.albums", "\"album tracks\"", "`genres`", "[media types]"]);

        Assert.That(diagram, Does.Contain("    main_albums {")
            .And.Contain("    album_tracks {")
            .And.Contain("    genres {")
            .And.Contain("    media_types {"));
    }

    [Test]
    public void GenerateCollectionReport_CoversTheQueries_WithParametersAsWritten()
    {
        // The upsert isn't a query. The bare ? is listed by its number.
        var report = QueryBreakdownCollectionGenerator.GenerateCollectionReport(
            Script($"{Albums};\nINSERT INTO plays (id, n) VALUES (1, 1) ON CONFLICT (id) DO UPDATE SET n = n + 1;\nSELECT id FROM tracks WHERE a = ? AND b = $b AND c = @c;"),
            "Music");

        Assert.Multiple(() =>
        {
            Assert.That(report, Does.StartWith("# Music"));
            Assert.That(report, Does.Contain("| Total Queries | 2 |"));
            Assert.That(report, Does.Contain("| Total Parameters | 4 |"));
            Assert.That(report, Does.Contain("| :artist | NULL | 1/2 |"));
            Assert.That(report, Does.Contain("| ?1 | NULL | 1/2 |"));
            Assert.That(report, Does.Contain("| $b | NULL | 1/2 |"));
            Assert.That(report, Does.Contain("| @c | NULL | 1/2 |"));
            Assert.That(report, Does.Contain("| HAVING Clause |"));
        });
    }

    [Test]
    public void Sections_CanBeWrittenOnTheirOwn()
    {
        var collection = Script(Albums);

        Assert.Multiple(() =>
        {
            Assert.That(QueryBreakdownCollectionGenerator.GenerateCollectionSummary(collection), Does.Contain("| Total Queries | 1 |"));
            Assert.That(QueryBreakdownCollectionGenerator.GenerateParameterDependencyDiagram(collection), Does.Contain("[\":artist\"]"));
            Assert.That(QueryBreakdownCollectionGenerator.GenerateQueryCompositionReport(collection), Does.Contain("### Query #0"));
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public void GenerateBatchFlowDiagram_CanBeInATransaction(bool includeTransaction)
    {
        var diagram = QueryBreakdownCollectionGenerator.GenerateBatchFlowDiagram(Script(Albums), includeTransaction);

        Assert.Multiple(() =>
        {
            Assert.That(diagram.Contains("[\"BEGIN\"]", StringComparison.Ordinal), Is.EqualTo(includeTransaction));
            Assert.That(diagram.Contains("[\"COMMIT\"]", StringComparison.Ordinal), Is.EqualTo(includeTransaction));
        });
    }

    [TestCase("x", "TEXT")]
    [TestCase(true, "INTEGER")]
    [TestCase(20L, "INTEGER")]
    [TestCase(1.5d, "REAL")]
    [TestCase(new byte[] { 1 }, "BLOB")]
    [TestCase('x', "UNKNOWN")]
    public void GenerateParameterAnalysis_NamesSqlitesStorageClasses(object value, string type)
    {
        var query = QueryBreakdown.Parse(Albums);
        query.AddParameter(":artist", value);

        var analysis = QueryBreakdownCollectionGenerator.GenerateParameterAnalysis([query]);

        Assert.That(analysis, Does.Contain($"| :artist | {type} | ✓ All |"));
    }

    [TestCase("artist", "@artist")]
    [TestCase("@artist", "@artist")]
    [TestCase(":artist", ":artist")]
    [TestCase("$artist", "$artist")]
    [TestCase("?1", "?1")]
    [TestCase("", "@")]
    public void FormatParameter_KeepsThePrefixItHas(string name, string expected) =>
        Assert.That(QueryBreakdownCollectionGenerator.FormatParameter(name), Is.EqualTo(expected));
}
