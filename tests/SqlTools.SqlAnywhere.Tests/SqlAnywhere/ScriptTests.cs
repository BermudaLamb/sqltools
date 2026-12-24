using SqlTools.Breakdowns.SqlAnywhere;
using SqlTools.SqlBreakdown.Classes;
using SaCollection = SqlTools.Breakdowns.SqlAnywhere.QueryBreakdownCollection;

namespace SqlTools.SqlAnywhere.Tests.SqlAnywhere;

/// <summary>
/// #184: SQL Anywhere's scripts: Watcom SQL's statements, which end with a semicolon, with its blocks, IF ... END IF
/// and loops; Transact-SQL's, which need nothing between them; go batches in both; and transaction statements.
/// </summary>
[TestFixture]
public class ScriptTests
{
    private static string Written(SqlBreakdownBase breakdown) => breakdown.GetSql(includeSetupFinish: false).ReplaceLineEndings("\n").Trim();

    private static IEnumerable<string> Kinds(SaCollection script) => script.Breakdowns.Select(breakdown => breakdown.GetType().Name);

    private static SaCollection Parsed(string script, SqlAnywhereSyntax syntax = SqlAnywhereSyntax.Watcom)
    {
        var collection = new SaCollection(syntax);
        collection.ParseScript(script);
        return collection;
    }

    [Test]
    public void ParseScript_WatcomStatements_AreEachBrokenDownByTheirKind()
    {
        var script = Parsed(
            "DECLARE n INT;\nSELECT COUNT(*) INTO n FROM orders;\nUPDATE orders SET flag = 1 WHERE id > n;\nDELETE FROM work;\n"
            + "INSERT INTO log (n) VALUES (n);\nCALL refresh_stats();\nMESSAGE 'done' TO CLIENT;");

        Assert.That(Kinds(script), Is.EqualTo(new[]
        {
            nameof(RawSqlBreakdown), nameof(QueryBreakdown), nameof(UpdateBreakdown), nameof(DeleteBreakdown),
            nameof(InsertBreakdown), nameof(ProcedureBreakdown), nameof(RawSqlBreakdown),
        }));
    }

    [Test]
    public void ParseScript_TransactSqlStatementsWithNothingBetweenThem_AreEachBrokenDownByTheirKind()
    {
        var script = Parsed(
            "DECLARE @n int\nSELECT @n = COUNT(*) FROM orders\nUPDATE orders SET flag = 1 WHERE id > @n\nDELETE FROM #work\n"
            + "INSERT INTO log (n) VALUES (@n)\nEXEC refresh_stats\nPRINT 'done'",
            SqlAnywhereSyntax.TransactSql);

        Assert.That(Kinds(script), Is.EqualTo(new[]
        {
            nameof(RawSqlBreakdown), nameof(QueryBreakdown), nameof(UpdateBreakdown), nameof(DeleteBreakdown),
            nameof(InsertBreakdown), nameof(ProcedureBreakdown), nameof(RawSqlBreakdown),
        }));
    }

    [Test]
    public void SplitStatements_WatcomWithoutSemicolons_IsOneStatement()
    {
        Assert.That(SaCollection.SplitStatements("SELECT 1\nSELECT 2"), Has.Count.EqualTo(1));
    }

    [TestCase(SqlAnywhereSyntax.Watcom, "go")]
    [TestCase(SqlAnywhereSyntax.Watcom, "GO")]
    [TestCase(SqlAnywhereSyntax.TransactSql, "  Go  ")]
    [TestCase(SqlAnywhereSyntax.TransactSql, "go 5")]
    public void ParseScript_GoLine_EndsABatch(SqlAnywhereSyntax syntax, string go)
    {
        var script = Parsed($"SELECT 1\n{go}\nSELECT 2\n{go}\n", syntax);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(script.Breakdowns, Has.Count.EqualTo(2));
            Assert.That(script.QueryBreakdowns.Select(query => query.SelectClause.Clause), Is.EqualTo(new[] { "1", "2" }));
        }
    }

    [TestCase("SELECT 'a; b' AS x;\nSELECT 2")]
    [TestCase("SELECT 1 /* ;\ngo\n*/;\nSELECT 2")]
    [TestCase("SELECT 1 -- ; go\n;\nSELECT 2")]
    [TestCase("SELECT \"a;b\" FROM t;\nSELECT 2")]
    public void SplitStatements_SemicolonOrGoInAStringOrAComment_EndsNothing(string sql)
    {
        Assert.That(SaCollection.SplitStatements(sql), Has.Count.EqualTo(2));
    }

    [Test]
    public void SplitStatements_WatcomBlockWithIfLoopsAndCase_IsOneStatement()
    {
        const string Block = "BEGIN\n  DECLARE i INT;\n  SET i = 0;\n  WHILE i < 10 LOOP\n    SET i = i + 1;\n  END LOOP;\n"
            + "  IF i = 10 THEN\n    MESSAGE 'ten';\n  ELSEIF i > 10 THEN\n    MESSAGE 'more';\n  ELSE\n    MESSAGE 'less';\n  END IF;\n"
            + "  SELECT CASE WHEN i > 5 THEN 'big' ELSE 'small' END AS size, IF i > 5 THEN 1 ELSE 0 ENDIF AS flag;\nEND";
        var statements = SaCollection.SplitStatements($"{Block};\nSELECT 2");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(statements, Is.EqualTo(new[] { Block, "SELECT 2" }));
            Assert.That(BlockBreakdown.Parse(Block).Statements.Select(statement => statement.GetType().Name), Is.EqualTo(new[]
            {
                nameof(RawSqlBreakdown), nameof(RawSqlBreakdown), nameof(RawSqlBreakdown), nameof(RawSqlBreakdown), nameof(QueryBreakdown),
            }));
        }
    }

    [TestCase("FOR c AS cur CURSOR FOR SELECT id FROM t DO\n  CALL p(id);\nEND FOR;\nSELECT 1")]
    [TestCase("lbl: LOOP\n  LEAVE lbl;\nEND LOOP lbl;\nSELECT 1")]
    [TestCase("CASE x WHEN 1 THEN MESSAGE 'one'; ELSE MESSAGE 'other'; END CASE;\nSELECT 1")]
    [TestCase("DROP TABLE IF EXISTS work;\nSELECT 1")]
    [TestCase("CREATE TABLE IF NOT EXISTS work (id INT);\nSELECT 1")]
    [TestCase("CREATE PROCEDURE close_month(IN m INT)\nBEGIN\n  UPDATE months SET closed = 1 WHERE id = m;\nEND;\nSELECT 1")]
    public void SplitStatements_WatcomConstructs_EndAtTheirOwnEnd(string sql)
    {
        Assert.That(SaCollection.SplitStatements(sql), Has.Count.EqualTo(2));
    }

    [Test]
    public void Block_Watcom_StatementsAreEachBrokenDownAndWrittenWithSemicolons()
    {
        var block = BlockBreakdown.Parse("BEGIN MESSAGE 'a'; CALL p(); END");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(block.Statements.Select(statement => statement.GetType().Name), Is.EqualTo(new[] { nameof(RawSqlBreakdown), nameof(ProcedureBreakdown) }));
            Assert.That(Written(block), Is.EqualTo("BEGIN\n     MESSAGE 'a';\n     CALL p();\nEND"));
        }
    }

    [Test]
    public void Block_Atomic_IsKept()
    {
        var block = BlockBreakdown.Parse("BEGIN ATOMIC UPDATE t SET a = 1; DELETE FROM u; END");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(block.IsAtomic, Is.True);
            Assert.That(block.Statements.Select(statement => statement.GetType().Name), Is.EqualTo(new[] { nameof(UpdateBreakdown), nameof(DeleteBreakdown) }));
            Assert.That(Written(block), Does.StartWith("BEGIN ATOMIC\n"));
        }
    }

    [Test]
    public void Block_TransactSql_StatementsNeedNothingBetweenThem()
    {
        var block = BlockBreakdown.Parse("BEGIN PRINT 'a' EXEC p END", SqlAnywhereSyntax.TransactSql);

        Assert.That(Written(block), Is.EqualTo("BEGIN\n     PRINT 'a'\n     EXEC p\nEND"));
    }

    [Test]
    public void Block_NestedBlock_IsABlockToo()
    {
        var block = BlockBreakdown.Parse("BEGIN\n  -- tidy up\n  DELETE FROM work;\n  BEGIN\n    UPDATE t SET a = CASE WHEN b = 1 THEN 2 END;\n  END;\nEND");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(block.Statements.Select(statement => statement.GetType().Name), Is.EqualTo(new[] { nameof(DeleteBreakdown), nameof(BlockBreakdown) }));
            Assert.That(((DeleteBreakdown)block.Statements[0]).FromClause.Comment, Is.EqualTo("-- tidy up"));
            Assert.That(((BlockBreakdown)block.Statements[1]).Statements.Single(), Is.InstanceOf<UpdateBreakdown>());
        }
    }

    [TestCase("BEGIN SELECT 1;")]
    [TestCase("BEGIN SELECT 1; END; SELECT 2")]
    [TestCase("BEGIN TRANSACTION")]
    public void Block_NotOneWholeBlock_IsNotRead(string sql)
    {
        Assert.That(BlockBreakdown.TryParse(sql, out _, out _), Is.False);
    }

    [TestCase("BEGIN TRANSACTION", TransactionAction.Begin)]
    [TestCase("COMMIT", TransactionAction.Commit)]
    [TestCase("COMMIT WORK", TransactionAction.Commit)]
    [TestCase("ROLLBACK", TransactionAction.Rollback)]
    [TestCase("ROLLBACK TO SAVEPOINT before_load", TransactionAction.Rollback)]
    [TestCase("SAVEPOINT before_load", TransactionAction.Save)]
    [TestCase("RELEASE SAVEPOINT before_load", TransactionAction.Release)]
    public void Transaction_WatcomStatements_SayWhatTheyDo(string sql, TransactionAction action)
    {
        var script = Parsed($"{sql};\nSELECT 1");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(script.Breakdowns, Has.Count.EqualTo(2));
            Assert.That(script.Breakdowns[0], Is.InstanceOf<TransactionBreakdown>());
            Assert.That(((TransactionBreakdown)script.Breakdowns[0]).Action, Is.EqualTo(action));
            Assert.That(Written((TransactionBreakdown)script.Breakdowns[0]), Is.EqualTo(sql));
        }
    }

    [TestCase("BEGIN TRAN load_orders", TransactionAction.Begin)]
    [TestCase("COMMIT TRAN", TransactionAction.Commit)]
    [TestCase("SAVE TRAN before_load", TransactionAction.Save)]
    [TestCase("ROLLBACK TRANSACTION before_load", TransactionAction.Rollback)]
    public void Transaction_TransactSqlStatements_SayWhatTheyDo(string sql, TransactionAction action)
    {
        var script = Parsed($"{sql}\nSELECT 1", SqlAnywhereSyntax.TransactSql);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(script.Breakdowns, Has.Count.EqualTo(2));
            Assert.That(((TransactionBreakdown)script.Breakdowns[0]).Action, Is.EqualTo(action));
        }
    }

    [Test]
    public void Transaction_RollbackTrigger_IsNotATransactionStatement()
    {
        Assert.That(TransactionBreakdown.TryParse("ROLLBACK TRIGGER", out _, out _), Is.False);
    }

    [Test]
    public void ParseScript_TransactSqlIfElse_IsOneStatementWithItsBodies()
    {
        var script = Parsed(
            "IF EXISTS (SELECT 1 FROM t WHERE a = 1)\n    UPDATE t SET b = 2\nELSE\nBEGIN\n    INSERT INTO t (a) VALUES (1)\n    PRINT 'added'\nEND\nSELECT 3",
            SqlAnywhereSyntax.TransactSql);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(script.Breakdowns, Has.Count.EqualTo(2));
            Assert.That(script.Breakdowns[0].RawSql, Does.StartWith("IF EXISTS").And.EndWith("END"));
            Assert.That(script.Breakdowns[1], Is.InstanceOf<QueryBreakdown>());
        }
    }

    [Test]
    public void ParseScript_TransactSqlCreateProcedure_RunsToTheEndOfItsBatch()
    {
        var script = Parsed(
            "CREATE PROCEDURE close_month @month int AS\nBEGIN\n    UPDATE months SET closed = 1 WHERE id = @month\nEND\nSELECT 'still the body'\ngo\nEXEC close_month 12\ngo",
            SqlAnywhereSyntax.TransactSql);

        Assert.That(Kinds(script), Is.EqualTo(new[] { nameof(RawSqlBreakdown), nameof(ProcedureBreakdown) }));
    }

    [Test]
    public void ParseScript_WatcomExec_IsKeptAsText()
    {
        var script = Parsed("EXEC p 1;\nCALL p(1)");

        Assert.That(Kinds(script), Is.EqualTo(new[] { nameof(RawSqlBreakdown), nameof(ProcedureBreakdown) }));
    }

    [Test]
    public void GetScript_Watcom_EndsEachStatementWithASemicolon()
    {
        var script = Parsed("SELECT 1;\nSELECT 2;\ngo\nSELECT 3");
        var lines = script.GetScript().ReplaceLineEndings("\n").Split('\n');

        using (Assert.EnterMultipleScope())
        {
            Assert.That(lines.Count(line => line == "go"), Is.EqualTo(1));
            Assert.That(lines.Count(line => line.EndsWith(';')), Is.EqualTo(3));
            Assert.That(SaCollection.SplitStatements(script.GetScript()), Has.Count.EqualTo(3));
        }
    }

    [Test]
    public void GetScript_TransactSql_HasGoAfterEachBatch()
    {
        var script = Parsed("DECLARE @n int\nSELECT @n = 1\ngo\nSELECT 2\ngo", SqlAnywhereSyntax.TransactSql);
        var lines = script.GetScript().ReplaceLineEndings("\n").Split('\n');

        Assert.That(lines.Count(line => line == "go"), Is.EqualTo(2));
    }

    [Test]
    public void SplitStatements_CommentsBeforeAStatement_GoWithIt()
    {
        var statements = SaCollection.SplitStatements("SELECT 1;\n-- the second\nSELECT 2 -- at the end");

        Assert.That(statements, Is.EqualTo(new[] { "SELECT 1", "-- the second\nSELECT 2 -- at the end" }));
    }
}
