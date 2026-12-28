using SqlTools.Breakdowns.SqlServer;
using SqlTools.Breakdowns.Sqlite;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.SqlBreakdown.Interfaces.QueryEngine;
using SqliteCollection = SqlTools.Breakdowns.Sqlite.QueryBreakdownCollection;
using SqliteDelete = SqlTools.Breakdowns.Sqlite.DeleteBreakdown;
using SqliteQuery = SqlTools.Breakdowns.Sqlite.QueryBreakdown;

namespace SqlTools.Sqlite.Tests;

/// <summary>
/// #180: splitting a SQLite script, breaking down each statement, and the collection's analysis.
/// </summary>
[TestFixture]
public class QueryBreakdownCollectionTests
{
    private const string Trigger = "CREATE TRIGGER t AFTER INSERT ON a BEGIN DELETE FROM b; SELECT CASE WHEN 1 THEN 2 END; END";

    private const string Script =
        "BEGIN; DELETE FROM a WHERE name = 'x;y'; SELECT 1 /* ; */; " + Trigger + "; VACUUM; END TRANSACTION;;";

    [Test]
    public void SplitStatements_IgnoresSemicolonsInsideOthers()
        => Assert.That(SqliteCollection.SplitStatements(Script), Is.EqualTo(new[]
        {
            "BEGIN",
            "DELETE FROM a WHERE name = 'x;y'",
            "SELECT 1 /* ; */",
            Trigger,
            "VACUUM",
            "END TRANSACTION",
        }));

    [Test]
    public void ParseScript_BreaksDownEachStatement()
    {
        var script = new SqliteCollection();

        script.ParseScript(Script);

        Assert.That(script.Breakdowns.Select(breakdown => breakdown.GetType()), Is.EqualTo(new[]
        {
            typeof(TransactionBreakdown),
            typeof(SqliteDelete),
            typeof(SqliteQuery),
            typeof(TriggerBreakdown),
            typeof(RawSqlBreakdown),
            typeof(TransactionBreakdown),
        }));
    }

    [Test]
    public void GetScript_EndsEachStatementWithASemicolon()
    {
        var script = new SqliteCollection();

        script.ParseScript("BEGIN; VACUUM -- tidy\n; /* only a comment */");

        Assert.That(
            script.GetScript().ReplaceLineEndings("\n"),
            Is.EqualTo("-- SQLite: BEGIN starts a transaction; it is not a block.\nBEGIN;\nVACUUM -- tidy\n;"));
    }

    [Test]
    public void GetSqliteScript_IsGetScript()
    {
        var script = new SqliteCollection();
        script.ParseScript("BEGIN; VACUUM");

#pragma warning disable CS0618 // The getter GetScript() replaces (#327) is kept and must still work.
        Assert.That(script.GetSqliteScript(), Is.EqualTo(script.GetScript()));
#pragma warning restore CS0618
    }

    [Test]
    public void Analysis_CoversTheQueries()
    {
        var script = new SqliteCollection();
        script.ParseScript("SELECT id, name FROM users WHERE id = :id; SELECT id FROM teams; DELETE FROM users");
        IQueryBreakdownCollectionView view = script;

        Assert.Multiple(() =>
        {
            Assert.That(script.QueryBreakdowns, Has.Count.EqualTo(2));
            Assert.That(script.GetParameterUsageReport(), Is.EqualTo(new[] { new ParameterUsageRecord(":id", null, 1, 2, false) }));
            Assert.That(script.GetUniqueTableReferences(), Is.EquivalentTo(new[] { "users", "teams" }));
            Assert.That(script.GetQuerySummaries().Select(summary => summary.ColumnCount), Is.EqualTo(new[] { 2, 1 }));
            Assert.That(view.QueryCount, Is.EqualTo(2));
            Assert.That(view.TotalSelectedColumns, Is.EqualTo(3));
            Assert.That(view.UniqueTableCount, Is.EqualTo(2));
            Assert.That(view.UniqueParameterCount, Is.EqualTo(1));
            Assert.That(view.QueriesForReport, Has.Count.EqualTo(2));
            Assert.That(view.ParameterUsageRecords.Count(), Is.EqualTo(1));
        });
    }

    [Test]
    public void Constructor_TakesBreakdownsOrNull()
    {
        ISqlBreakdown[] breakdowns = [SqliteQuery.Parse("SELECT 1")];

        Assert.Multiple(() =>
        {
            Assert.That(new SqliteCollection(breakdowns).QueryBreakdowns, Has.Count.EqualTo(1));
            Assert.That(new SqliteCollection(null!).Breakdowns, Is.Empty);
        });
    }
}
