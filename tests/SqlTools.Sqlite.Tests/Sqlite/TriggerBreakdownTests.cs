using SqlTools.Breakdowns.Sqlite;
using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.Sqlite.Tests;

/// <summary>
/// #180: what BEGIN and END mean in SQLite: a trigger's body, or a transaction.
/// </summary>
[TestFixture]
public class TriggerBreakdownTests
{
    private const string AuditTrigger = """
        -- audit
        CREATE TEMP TRIGGER IF NOT EXISTS main.audit AFTER UPDATE OF price, [tax rate] ON orders
        FOR EACH ROW WHEN new.price > 10
        BEGIN
          INSERT INTO log (msg) VALUES ('x; END');
          UPDATE orders SET size = CASE WHEN price > 5 THEN 'big' ELSE 'small' END WHERE id = new.id;
        END;
        """;

    private static string Written(SqlBreakdownBase statement)
        => statement.GetSql(includeSetupFinish: false).ReplaceLineEndings("\n");

    private static string Lines(params string[] lines) => string.Join('\n', lines) + "\n";

    [Test]
    public void Parse_Trigger_ReadsItsParts()
    {
        var trigger = TriggerBreakdown.Parse(AuditTrigger);

        Assert.Multiple(() =>
        {
            Assert.That(trigger.Name, Is.EqualTo("main.audit"));
            Assert.That(trigger.IsTemporary, Is.True);
            Assert.That(trigger.IfNotExists, Is.True);
            Assert.That(trigger.Timing, Is.EqualTo("AFTER"));
            Assert.That(trigger.Event, Is.EqualTo("UPDATE"));
            Assert.That(trigger.UpdateColumns, Is.EqualTo("price, \"tax rate\""));
            Assert.That(trigger.TableName, Is.EqualTo("orders"));
            Assert.That(trigger.ForEachRow, Is.True);
            Assert.That(trigger.WhenCondition, Is.EqualTo("new.price > 10"));
            Assert.That(trigger.Comment, Is.EqualTo("-- audit"));
            Assert.That(trigger.Statements, Has.Count.EqualTo(2));
            Assert.That(trigger.Statements[0], Is.InstanceOf<InsertBreakdown>());
            Assert.That(trigger.Statements[1], Is.InstanceOf<UpdateBreakdown>());
        });
    }

    [Test]
    public void GetSql_Trigger_SaysWhatItsBodyIs_AndReadsBackTheSame()
    {
        var written = Written(TriggerBreakdown.Parse(AuditTrigger));

        Assert.Multiple(() =>
        {
            Assert.That(written, Is.EqualTo(Lines(
                "-- audit",
                "CREATE TEMP TRIGGER IF NOT EXISTS main.audit",
                "     AFTER UPDATE OF price, \"tax rate\" ON orders",
                "     FOR EACH ROW",
                "     WHEN new.price > 10",
                "BEGIN",
                $"     {TriggerBreakdown.BodyNote}",
                "     INSERT INTO",
                "          log (msg)",
                "     VALUES",
                "          ('x; END');",
                "     UPDATE",
                "          orders",
                "     SET",
                "          size = CASE WHEN price > 5 THEN 'big' ELSE 'small' END",
                "     WHERE",
                "          id = new.id;",
                "END")));
            Assert.That(Written(TriggerBreakdown.Parse(written)), Is.EqualTo(written));
        });
    }

    [TestCase("CREATE TRIGGER t INSTEAD  OF INSERT ON v BEGIN SELECT 1; END", "INSTEAD OF", "INSERT")]
    [TestCase("create trigger t before delete on v begin select 1; end", "BEFORE", "DELETE")]
    [TestCase("CREATE TRIGGER t UPDATE ON v BEGIN SELECT 1; END", null, "UPDATE")]
    public void Parse_Timing(string sql, string? timing, string firedBy)
    {
        var trigger = TriggerBreakdown.Parse(sql);

        Assert.Multiple(() =>
        {
            Assert.That(trigger.Timing, Is.EqualTo(timing));
            Assert.That(trigger.Event, Is.EqualTo(firedBy));
            Assert.That(trigger.TableName, Is.EqualTo("v"));
            Assert.That(trigger.IsTemporary, Is.False);
            Assert.That(trigger.WhenCondition, Is.Null);
        });
    }

    [Test]
    public void GetSql_CommentAloneInTheBody_GetsNoSemicolon()
    {
        var trigger = TriggerBreakdown.Parse("CREATE TRIGGER t INSERT ON v BEGIN SELECT 1; -- done\nEND");

        Assert.That(Written(trigger), Does.EndWith("     SELECT\n     1;\n     -- done\nEND\n"));
    }

    [TestCase("CREATE TABLE t (a)")]
    [TestCase("CREATE TRIGGER t INSERT ON v BEGIN SELECT 1;")]
    [TestCase("CREATE TRIGGER t INSERT ON v BEGIN SELECT CASE WHEN 1 THEN 2 END")]
    [TestCase("CREATE TRIGGER t ON v BEGIN SELECT 1; END")]
    public void Parse_NotATrigger_SaysWhatItExpected(string sql)
    {
        var parsed = TriggerBreakdown.TryParse(sql, out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(error, Does.Contain("CREATE TRIGGER name"));
        });
    }

    [Test]
    public void Clone_Trigger_ClonesItsStatements()
    {
        var trigger = TriggerBreakdown.Parse(AuditTrigger);

        var clone = (TriggerBreakdown)trigger.Clone();

        Assert.Multiple(() =>
        {
            Assert.That(Written(clone), Is.EqualTo(Written(trigger)));
            Assert.That(clone.Statements, Is.Not.SameAs(trigger.Statements));
            Assert.That(clone.Statements[0], Is.Not.SameAs(trigger.Statements[0]));
        });
    }

    [TestCase("BEGIN", "-- SQLite: BEGIN starts")]
    [TestCase("BEGIN IMMEDIATE TRANSACTION", "-- SQLite: BEGIN starts")]
    [TestCase("COMMIT", "-- SQLite: COMMIT ends")]
    [TestCase("END TRANSACTION", "-- SQLite: END commits")]
    [TestCase("ROLLBACK", "-- SQLite: ROLLBACK undoes")]
    public void Parse_Transaction_IsWrittenBelowItsNote(string sql, string note)
    {
        var transaction = TransactionBreakdown.Parse($"{sql};");

        Assert.Multiple(() =>
        {
            Assert.That(transaction.Statement.Clause, Is.EqualTo(sql));
            Assert.That(transaction.Note, Does.StartWith(note));
            Assert.That(Written(transaction), Is.EqualTo($"{transaction.Note}\n{sql}"));
        });
    }

    [Test]
    public void Parse_TransactionWrittenBefore_DoesNotRepeatTheNote()
    {
        var written = Written(TransactionBreakdown.Parse("-- save it\nCOMMIT -- now"));

        Assert.Multiple(() =>
        {
            Assert.That(written, Does.EndWith("\n-- save it\n-- now\nCOMMIT"));
            Assert.That(Written(TransactionBreakdown.Parse(written)), Is.EqualTo(written));
        });
    }

    [Test]
    public void Clone_Transaction_HasItsOwnClause()
    {
        var transaction = TransactionBreakdown.Parse("BEGIN");

        var clone = (TransactionBreakdown)transaction.Clone();
        clone.Statement.Clause = "COMMIT";

        Assert.That(transaction.Statement.Clause, Is.EqualTo("BEGIN"));
    }

    [Test]
    public void TryParse_NotATransaction_Fails()
    {
        var parsed = TransactionBreakdown.TryParse("SELECT 1", out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(error, Does.Contain("BEGIN, COMMIT, END or ROLLBACK"));
            Assert.That(new TransactionBreakdown().Note, Is.Null);
        });
    }

    [TestCase("CREATE TABLE t (a)")]
    [TestCase("VACUUM")]
    [TestCase("INSERT INTO t DEFAULT VALUES")]
    public void StatementBreakdown_Other_IsKeptAsText(string sql)
    {
        var statement = StatementBreakdown.Parse($"  {sql}\n");

        Assert.Multiple(() =>
        {
            Assert.That(statement, Is.InstanceOf<RawSqlBreakdown>());
            Assert.That(statement.RawSql, Is.EqualTo(sql));
        });
    }
}
