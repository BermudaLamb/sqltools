using SqlTools.Breakdowns.Redshift;
using SqlTools.SqlBreakdown.Classes;
using RedshiftCollection = SqlTools.Breakdowns.Redshift.QueryBreakdownCollection;

namespace SqlTools.Redshift.Tests.Redshift;

/// <summary>
/// #182: Redshift's scripts: how they're split, the PL/pgSQL blocks of a procedure's body, and the BEGIN that starts a
/// transaction.
/// </summary>
[TestFixture]
public class ScriptTests
{
    private static string Written(SqlBreakdownBase breakdown) => breakdown.GetSql(includeSetupFinish: false).ReplaceLineEndings("\n");

    // Each is one statement, kept as its text.
    [TestCase("CREATE OR REPLACE PROCEDURE etl.p(n INT) AS $$ BEGIN INSERT INTO t VALUES (n); RAISE INFO 'done; ok'; END; $$ LANGUAGE plpgsql")]
    [TestCase("CREATE PROCEDURE p() AS $body$ DECLARE a INT; BEGIN IF a > 1 THEN a := 1; END IF; END; $body$ LANGUAGE plpgsql")]
    [TestCase("DECLARE c CURSOR FOR SELECT id FROM t")]
    [TestCase("MERGE INTO t USING s ON t.id = s.id WHEN MATCHED THEN UPDATE SET a = s.a WHEN NOT MATCHED THEN INSERT VALUES (s.id, s.a)")]
    [TestCase("CREATE TABLE t (id INT ENCODE az64, note VARCHAR(10)) DISTSTYLE KEY DISTKEY (id) SORTKEY (id)")]
    [TestCase("INSERT INTO t (a) VALUES (1) RETURNING a")]
    [TestCase("ANALYZE t")]
    [TestCase("CALL broken")]
    public void ParseScript_OtherStatements_AreKeptWhole(string statement)
    {
        var script = new RedshiftCollection();
        script.ParseScript($"{statement};\nSELECT 2;");

        Assert.Multiple(() =>
        {
            Assert.That(script.Breakdowns, Has.Count.EqualTo(2));
            Assert.That(script.Breakdowns[0], Is.InstanceOf<RawSqlBreakdown>());
            Assert.That(script.Breakdowns[0].RawSql, Is.EqualTo(statement));
            Assert.That(script.Breakdowns[1], Is.InstanceOf<QueryBreakdown>());
        });
    }

    [Test]
    public void ParseScript_EachStatement_IsBrokenDownByItsKind()
    {
        var script = new RedshiftCollection();
        script.ParseScript(
            "BEGIN; COPY t FROM 's3://b/p' IAM_ROLE default CSV; UPDATE t SET a = 1; DELETE FROM u; INSERT INTO v SELECT * FROM t;"
            + " UNLOAD ('SELECT 1') TO 's3://b/x_' IAM_ROLE default; CALL p(1); END;");

        Assert.That(script.Breakdowns.Select(breakdown => breakdown.GetType().Name), Is.EqualTo(new[]
        {
            nameof(TransactionBreakdown), nameof(CopyBreakdown), nameof(UpdateBreakdown), nameof(DeleteBreakdown),
            nameof(InsertBreakdown), nameof(UnloadBreakdown), nameof(ProcedureBreakdown), nameof(TransactionBreakdown),
        }));
    }

    [TestCase("BEGIN", TransactionAction.Begin)]
    [TestCase("BEGIN TRANSACTION", TransactionAction.Begin)]
    [TestCase("BEGIN WORK ISOLATION LEVEL SERIALIZABLE", TransactionAction.Begin)]
    [TestCase("START TRANSACTION", TransactionAction.Begin)]
    [TestCase("COMMIT", TransactionAction.Commit)]
    [TestCase("END TRANSACTION", TransactionAction.Commit)]
    [TestCase("ROLLBACK WORK", TransactionAction.Rollback)]
    [TestCase("ABORT", TransactionAction.Rollback)]
    public void Transaction_Statements_SayWhatTheyDo(string sql, TransactionAction action)
    {
        var script = new RedshiftCollection();
        script.ParseScript($"{sql}; SELECT 1;");

        Assert.Multiple(() =>
        {
            Assert.That(script.Breakdowns, Has.Count.EqualTo(2));
            Assert.That(script.Breakdowns[0], Is.InstanceOf<TransactionBreakdown>());
            Assert.That(((TransactionBreakdown)script.Breakdowns[0]).Action, Is.EqualTo(action));
            Assert.That(Written((TransactionBreakdown)script.Breakdowns[0]), Is.EqualTo(sql));
        });
    }

    [Test]
    public void Block_DeclarationsStatementsAndHandlers_AreEachInTheirPlace()
    {
        var block = BlockBreakdown.Parse(
            "<<load>> DECLARE n INT := 0; BEGIN SELECT COUNT(*) INTO n FROM t; IF n > 0 THEN UPDATE t SET a = 1; END IF; "
            + "INSERT INTO log VALUES (n); EXCEPTION WHEN OTHERS THEN RAISE INFO 'failed'; END load;");

        Assert.Multiple(() =>
        {
            Assert.That(block.Label, Is.EqualTo("load"));
            Assert.That(block.Declarations, Is.EqualTo("n INT := 0;"));
            Assert.That(block.Statements, Has.Count.EqualTo(3));
            Assert.That(block.Statements[0], Is.InstanceOf<QueryBreakdown>());
            Assert.That(block.Statements[1], Is.InstanceOf<RawSqlBreakdown>());
            Assert.That(block.Statements[1].RawSql, Is.EqualTo("IF n > 0 THEN UPDATE t SET a = 1; END IF"));
            Assert.That(block.Statements[2], Is.InstanceOf<InsertBreakdown>());
            Assert.That(block.ExceptionSection, Is.EqualTo("WHEN OTHERS THEN RAISE INFO 'failed';"));
        });
    }

    [Test]
    public void Block_WrittenBack_IsReadTheSame()
    {
        var block = BlockBreakdown.Parse("BEGIN UPDATE t SET a = 1; BEGIN DELETE FROM u; END; CALL p(); END");

        var written = Written(block);

        Assert.Multiple(() =>
        {
            Assert.That(block.Statements, Has.Count.EqualTo(3));
            Assert.That(block.Statements[1], Is.InstanceOf<BlockBreakdown>());
            Assert.That(written, Does.StartWith("BEGIN\n     UPDATE").And.EndWith("END\n"));
            Assert.That(Written(BlockBreakdown.Parse(written)), Is.EqualTo(written));
        });
    }

    [Test]
    public void Block_Loops_AreOneStatement()
    {
        var block = BlockBreakdown.Parse(
            "BEGIN FOR r IN SELECT id FROM t LOOP INSERT INTO u VALUES (r.id); END LOOP; WHILE i < 9 LOOP i := i + 1; END LOOP; END");

        Assert.Multiple(() =>
        {
            Assert.That(block.Statements, Has.Count.EqualTo(2));
            Assert.That(block.Statements[0].RawSql, Does.StartWith("FOR r IN").And.EndWith("END LOOP"));
        });
    }

    [TestCase("BEGIN SELECT 1;")]
    [TestCase("BEGIN SELECT 1; END other")]
    [TestCase("<<a>> BEGIN SELECT 1; END b")]
    [TestCase("BEGIN TRANSACTION")]
    public void Block_NotOneThatCanBeRead_IsRefused(string sql)
    {
        Assert.That(BlockBreakdown.TryParse(sql, out _), Is.False);
    }

    [Test]
    public void SplitStatements_SemicolonsInStringsBodiesAndComments_SplitNothing()
    {
        var statements = RedshiftCollection.SplitStatements(
            "SELECT 'a;b' AS \"c;d\"; -- e;f\nCREATE PROCEDURE p() AS $$ BEGIN SELECT 1; END; $$ LANGUAGE plpgsql; /* g;h */ SELECT 2");

        Assert.That(statements, Is.EqualTo(new[]
        {
            "SELECT 'a;b' AS \"c;d\"",
            "-- e;f\nCREATE PROCEDURE p() AS $$ BEGIN SELECT 1; END; $$ LANGUAGE plpgsql",
            "/* g;h */ SELECT 2",
        }));
    }

    [Test]
    public void GetScript_Statements_EndWithASemicolon()
    {
        var script = new RedshiftCollection();
        script.ParseScript("SELECT TOP 1 id FROM t; COPY t FROM 's3://b/p' IAM_ROLE default");

        var written = script.GetScript().ReplaceLineEndings("\n");

        Assert.Multiple(() =>
        {
            Assert.That(written, Does.Contain("SELECT TOP 1 \n     id\nFROM \n     t;"));
            Assert.That(written, Does.EndWith("IAM_ROLE default;"));
            Assert.That(script.QueryBreakdowns, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void GetRedshiftScript_IsGetScript()
    {
        var script = new RedshiftCollection();
        script.ParseScript("SELECT id FROM t; VACUUM t");

#pragma warning disable CS0618 // The getter GetScript() replaces (#327) is kept and must still work.
        Assert.That(script.GetRedshiftScript(), Is.EqualTo(script.GetScript()));
#pragma warning restore CS0618
    }
}
