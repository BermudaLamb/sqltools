using SqlTools.Breakdowns.Sqlite;
using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.Sqlite.Tests;

/// <summary>
/// #180: SQLite's INSERT, UPDATE and DELETE, with their OR action, rows, upsert and RETURNING.
/// </summary>
[TestFixture]
public class DmlBreakdownTests
{
    private static string Written(SqlBreakdownBase statement)
        => statement.GetSql(includeSetupFinish: false).ReplaceLineEndings("\n");

    private static string Lines(params string[] lines) => string.Join('\n', lines) + "\n";

    [Test]
    public void Insert_ReplaceWithRowsUpsertAndReturning()
    {
        var insert = InsertBreakdown.Parse(
            "REPLACE INTO [my table] (id, name) VALUES (1, 'a;b'), (?, upper('(c')) "
            + "ON CONFLICT (id) DO UPDATE SET name = excluded.name WHERE id > 1 RETURNING id;");

        Assert.Multiple(() =>
        {
            Assert.That(insert.ConflictAction, Is.EqualTo("REPLACE"));
            Assert.That(insert.TableName.Clause, Is.EqualTo("\"my table\""));
            Assert.That(insert.InsertIntoClause.Clause, Is.EqualTo("id, name"));
            Assert.That(insert.ValuesClause.Clause, Is.EqualTo("1, 'a;b'"));
            Assert.That(insert.MoreRows, Is.EqualTo(new[] { "?, upper('(c')" }));
            Assert.That(Written(insert), Is.EqualTo(Lines(
                "INSERT OR REPLACE INTO ",
                "     \"my table\" (id, name)",
                "VALUES ",
                "     (1, 'a;b'),",
                "     (?, upper('(c'))",
                "ON CONFLICT ",
                "     (id) DO UPDATE SET name = excluded.name WHERE id > 1",
                "RETURNING ",
                "     id")));
        });
    }

    [Test]
    public void Insert_FromSelect_KeepsTheQuery()
    {
        var insert = InsertBreakdown.Parse(
            "insert or ignore into t SELECT a.id FROM a JOIN b ON a.id = b.id WHERE 1 ON CONFLICT DO NOTHING");

        Assert.Multiple(() =>
        {
            Assert.That(insert.ConflictAction, Is.EqualTo("IGNORE"));
            Assert.That(insert.SourceQuery.Clause, Is.EqualTo("SELECT a.id FROM a JOIN b ON a.id = b.id WHERE 1"));
            Assert.That(Written(insert), Is.EqualTo(Lines(
                "INSERT OR IGNORE INTO ",
                "     t",
                "SELECT a.id FROM a JOIN b ON a.id = b.id WHERE 1",
                "ON CONFLICT ",
                "     DO NOTHING")));
        });
    }

    [Test]
    public void Insert_Comments_AreWrittenBack()
    {
        var insert = InsertBreakdown.Parse("-- add one\nINSERT INTO t (a /* key */) VALUES (1 -- first\n)");

        Assert.That(Written(insert), Is.EqualTo(Lines(
            "INSERT INTO ",
            "     -- add one",
            "     /* key */",
            "     t (a)",
            "VALUES ",
            "     -- first",
            "     (1)")));
    }

    [Test]
    public void Insert_BuiltInCode_WritesEveryRow()
    {
        var insert = new InsertBreakdown("t", "a", "1") { MoreRows = ["2", "3"] };

        Assert.That(Written(insert), Is.EqualTo(Lines("INSERT INTO ", "     t (a)", "VALUES ", "     (1),", "     (2),", "     (3)")));
    }

    [TestCase("INSERT INTO t")]
    [TestCase("INSERT INTO t (a")]
    [TestCase("INSERT INTO t (a)")]
    [TestCase("INSERT INTO (a) VALUES (1)")]
    [TestCase("INSERT INTO t (a) VALUES")]
    [TestCase("INSERT INTO t (a) VALUES (1")]
    [TestCase("INSERT INTO t DEFAULT VALUES")]
    [TestCase("SELECT 1")]
    public void Insert_NotRead_SaysWhatItExpected(string sql)
    {
        var parsed = InsertBreakdown.TryParse(sql, out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(error, Does.Contain("INSERT [OR action] INTO"));
        });
    }

    [Test]
    public void Update_WithEveryClause()
    {
        var update = UpdateBreakdown.Parse(
            "UPDATE OR IGNORE `orders` AS o SET total = (SELECT sum(x) FROM lines WHERE y = 1), note = 'set where' "
            + "FROM customers c WHERE c.id = o.customer RETURNING o.id, total");

        Assert.Multiple(() =>
        {
            Assert.That(update.ConflictAction, Is.EqualTo("IGNORE"));
            Assert.That(Written(update), Is.EqualTo(Lines(
                "UPDATE OR IGNORE ",
                "     \"orders\" AS o",
                "SET ",
                "     total = (SELECT sum(x) FROM lines WHERE y = 1), note = 'set where'",
                "FROM ",
                "     customers c",
                "WHERE ",
                "     c.id = o.customer",
                "RETURNING ",
                "     o.id, total")));
        });
    }

    [Test]
    public void Update_Simple()
    {
        var update = UpdateBreakdown.Parse("UPDATE t SET a = ?");

        Assert.Multiple(() =>
        {
            Assert.That(update.ConflictAction, Is.Null);
            Assert.That(Written(update), Is.EqualTo(Lines("UPDATE ", "     t", "SET ", "     a = ?")));
        });
    }

    [TestCase("UPDATE t")]
    [TestCase("UPDATE t SET")]
    [TestCase("UPDATE SET a = 1")]
    [TestCase("SELECT 1")]
    public void Update_NotRead_SaysWhatItExpected(string sql)
    {
        var parsed = UpdateBreakdown.TryParse(sql, out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(error, Does.Contain("UPDATE [OR action] table SET"));
        });
    }

    [Test]
    public void Delete_WithReturning()
    {
        var delete = DeleteBreakdown.Parse("DELETE FROM [log] WHERE at < datetime('now', '-7 days') RETURNING id");

        Assert.That(Written(delete), Is.EqualTo(Lines(
            "DELETE FROM ",
            "     \"log\"",
            "WHERE ",
            "     at < datetime('now', '-7 days')",
            "RETURNING ",
            "     id")));
    }

    [TestCase("DELETE FROM")]
    [TestCase("DELETE t")]
    [TestCase("DELETE FROM a; DELETE FROM b")]
    public void Delete_NotRead_SaysWhatItExpected(string sql)
    {
        var parsed = DeleteBreakdown.TryParse(sql, out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(error, Does.Contain("DELETE FROM table"));
        });
    }

    [Test]
    public void Parse_BlankOrOther_Throws()
    {
        Assert.Multiple(() =>
        {
            Assert.That(() => InsertBreakdown.Parse(" "), Throws.ArgumentNullException);
            Assert.That(() => UpdateBreakdown.Parse(" "), Throws.ArgumentNullException);
            Assert.That(() => DeleteBreakdown.Parse(" "), Throws.ArgumentNullException);
            Assert.That(() => InsertBreakdown.Parse("SELECT 1"), Throws.InstanceOf<FormatException>());
            Assert.That(() => UpdateBreakdown.Parse("SELECT 1"), Throws.InstanceOf<FormatException>());
            Assert.That(() => DeleteBreakdown.Parse("SELECT 1"), Throws.InstanceOf<FormatException>());
        });
    }

    [Test]
    public void TryParse_WithoutTheMessage_Parses()
    {
        Assert.Multiple(() =>
        {
            Assert.That(InsertBreakdown.TryParse("INSERT INTO t (a) VALUES (1)", out _), Is.True);
            Assert.That(UpdateBreakdown.TryParse("UPDATE t SET a = 1", out _), Is.True);
            Assert.That(DeleteBreakdown.TryParse("DELETE FROM t", out _), Is.True);
        });
    }

    [Test]
    public void EmptyConstructors_GiveEmptyClauses()
    {
        Assert.Multiple(() =>
        {
            Assert.That(new InsertBreakdown().ReturningClause.Clause, Is.Empty);
            Assert.That(new UpdateBreakdown().ReturningClause.Clause, Is.Empty);
            Assert.That(new DeleteBreakdown().ReturningClause.Clause, Is.Empty);
        });
    }
}
