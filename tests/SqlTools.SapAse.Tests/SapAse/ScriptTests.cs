using SqlTools.Breakdowns.SapAse;
using SqlTools.SqlBreakdown.Classes;
using AseCollection = SqlTools.Breakdowns.SapAse.QueryBreakdownCollection;

namespace SqlTools.SapAse.Tests.SapAse;

/// <summary>
/// #183: SAP ASE's scripts: go batches, statements with nothing between them, blocks, IF and WHILE, and the
/// statements that control a transaction.
/// </summary>
[TestFixture]
public class ScriptTests
{
    private static string Written(SqlBreakdownBase breakdown) => breakdown.GetSql(includeSetupFinish: false).ReplaceLineEndings("\n").Trim();

    private static IEnumerable<string> Kinds(AseCollection script) => script.Breakdowns.Select(breakdown => breakdown.GetType().Name);

    [Test]
    public void ParseScript_StatementsWithNothingBetweenThem_AreEachBrokenDownByTheirKind()
    {
        var script = new AseCollection();
        script.ParseScript(
            "DECLARE @n int\nSELECT @n = COUNT(*) FROM orders\nUPDATE orders SET flag = 1 WHERE id > @n\nDELETE FROM #work\n"
            + "INSERT INTO log (n) VALUES (@n)\nEXEC refresh_stats\nPRINT 'done'");

        Assert.That(Kinds(script), Is.EqualTo(new[]
        {
            nameof(RawSqlBreakdown), nameof(QueryBreakdown), nameof(UpdateBreakdown), nameof(DeleteBreakdown),
            nameof(InsertBreakdown), nameof(ProcedureBreakdown), nameof(RawSqlBreakdown),
        }));
    }

    [TestCase("go")]
    [TestCase("GO")]
    [TestCase("  Go  ")]
    [TestCase("go 5")]
    public void ParseScript_GoLine_EndsABatch(string go)
    {
        var script = new AseCollection();
        script.ParseScript($"SELECT 1\n{go}\nSELECT 2\n{go}\n");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(script.Breakdowns, Has.Count.EqualTo(2));
            Assert.That(script.QueryBreakdowns.Select(query => query.SelectClause.Clause), Is.EqualTo(new[] { "1", "2" }));
        }
    }

    [TestCase("SELECT 'go' AS x\nSELECT 2")]
    [TestCase("SELECT 1 /*\ngo\n*/\nSELECT 2")]
    [TestCase("SELECT 1 -- go\nSELECT 2")]
    public void ParseScript_GoInAStringOrAComment_EndsNoBatch(string sql)
    {
        var script = new AseCollection();
        script.ParseScript(sql);

        Assert.That(script.Breakdowns, Has.Count.EqualTo(2));
    }

    [Test]
    public void ParseScript_Semicolons_EndStatementsToo()
    {
        Assert.That(AseCollection.SplitStatements("SELECT 1; SELECT 2;\nUPDATE t SET a = 1;"), Is.EqualTo(new[] { "SELECT 1", "SELECT 2", "UPDATE t SET a = 1" }));
    }

    [TestCase("INSERT INTO t (a) SELECT b FROM u UNION ALL SELECT c FROM v", 1)]
    [TestCase("INSERT INTO t EXEC p", 1)]
    [TestCase("INSERT INTO t VALUES (1) SELECT 2", 2)]
    [TestCase("UPDATE t SET a = 1 SET ROWCOUNT 0", 2)]
    [TestCase("DECLARE c CURSOR FOR SELECT a FROM t FOR UPDATE OF a\nOPEN c\nFETCH c INTO @a\nCLOSE c\nDEALLOCATE CURSOR c", 5)]
    [TestCase("SELECT a FROM t ORDER BY a OFFSET 5 ROWS FETCH NEXT 5 ROWS ONLY", 1)]
    [TestCase("GRANT SELECT, UPDATE ON t TO public\nSELECT 1", 2)]
    [TestCase("ALTER TABLE t DROP c\nSELECT 1", 2)]
    [TestCase("SELECT CASE WHEN a = 1 THEN 'x' ELSE 'y' END FROM t SELECT 2", 2)]
    [TestCase("CREATE TABLE #t (a int, b varchar(10))\nINSERT INTO #t VALUES (1, 'x')\nDROP TABLE #t", 3)]
    [TestCase("SELECT 1\nWITH c AS (SELECT 2 AS n) SELECT n FROM c", 2)]
    [TestCase("SELECT a FROM t INTERSECT SELECT a FROM u", 1)]
    [TestCase("IF UPDATE(a) PRINT 'a changed'\nSELECT 1", 2)]
    [TestCase("EXEC p WITH RECOMPILE\nSELECT 1", 2)]
    public void SplitStatements_WhereEachEnds_IsWhereTheNextStarts(string sql, int count)
    {
        Assert.That(AseCollection.SplitStatements(sql), Has.Count.EqualTo(count));
    }

    [Test]
    public void SplitStatements_CommentsBeforeAStatement_GoWithIt()
    {
        var statements = AseCollection.SplitStatements("SELECT 1\n-- the second\nSELECT 2 -- at the end");

        Assert.That(statements, Is.EqualTo(new[] { "SELECT 1", "-- the second\nSELECT 2 -- at the end" }));
    }

    [Test]
    public void ParseScript_SetRowcount_IsAStatementOfItsOwn()
    {
        var script = new AseCollection();
        script.ParseScript("SET ROWCOUNT 100\nSELECT id FROM t\nSET ROWCOUNT 0");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(Kinds(script), Is.EqualTo(new[] { nameof(RawSqlBreakdown), nameof(QueryBreakdown), nameof(RawSqlBreakdown) }));
            Assert.That(script.Breakdowns[0].RawSql, Is.EqualTo("SET ROWCOUNT 100"));
        }
    }

    [Test]
    public void ParseScript_IfElse_IsOneStatementWithItsBodies()
    {
        var script = new AseCollection();
        script.ParseScript(
            "IF EXISTS (SELECT 1 FROM t WHERE a = 1)\n    UPDATE t SET b = 2\nELSE\nBEGIN\n    INSERT INTO t (a) VALUES (1)\n    PRINT 'added'\nEND\nSELECT 3");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(script.Breakdowns, Has.Count.EqualTo(2));
            Assert.That(script.Breakdowns[0], Is.InstanceOf<RawSqlBreakdown>());
            Assert.That(script.Breakdowns[0].RawSql, Does.StartWith("IF EXISTS").And.EndWith("END"));
            Assert.That(script.Breakdowns[1], Is.InstanceOf<QueryBreakdown>());
        }
    }

    [Test]
    public void ParseScript_While_IsOneStatementWithItsBody()
    {
        var statements = AseCollection.SplitStatements(
            "WHILE @i < 10\nBEGIN\n    SELECT @i = @i + 1\n    IF @i = 5 BREAK\nEND\nSELECT @i");

        Assert.That(statements, Has.Count.EqualTo(2));
    }

    [Test]
    public void Block_Statements_AreEachBrokenDown()
    {
        var block = BlockBreakdown.Parse(
            "BEGIN\n    -- tidy up\n    DELETE FROM #work\n    SELECT @n = COUNT(*) FROM orders\n    BEGIN\n        UPDATE t SET a = CASE WHEN b = 1 THEN 2 END\n    END\nEND");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(block.Statements.Select(statement => statement.GetType().Name), Is.EqualTo(new[]
            {
                nameof(DeleteBreakdown), nameof(QueryBreakdown), nameof(BlockBreakdown),
            }));
            Assert.That(((DeleteBreakdown)block.Statements[0]).FromClause.Comment, Is.EqualTo("-- tidy up"));
            Assert.That(((BlockBreakdown)block.Statements[2]).Statements.Single(), Is.InstanceOf<UpdateBreakdown>());
        }
    }

    [Test]
    public void Block_IsWrittenWithItsStatementsIndented()
    {
        var block = BlockBreakdown.Parse("BEGIN PRINT 'a' EXEC p END");

        Assert.That(Written(block), Is.EqualTo("BEGIN\n     PRINT 'a'\n     EXEC p\nEND"));
    }

    [TestCase("BEGIN SELECT 1")]
    [TestCase("BEGIN SELECT 1 END SELECT 2")]
    [TestCase("BEGIN TRAN")]
    public void Block_NotOneWholeBlock_IsNotRead(string sql)
    {
        Assert.That(BlockBreakdown.TryParse(sql, out _, out _), Is.False);
    }

    [TestCase("BEGIN TRAN", TransactionAction.Begin)]
    [TestCase("BEGIN TRANSACTION load_orders", TransactionAction.Begin)]
    [TestCase("COMMIT", TransactionAction.Commit)]
    [TestCase("COMMIT TRAN", TransactionAction.Commit)]
    [TestCase("COMMIT WORK", TransactionAction.Commit)]
    [TestCase("ROLLBACK TRANSACTION before_load", TransactionAction.Rollback)]
    [TestCase("SAVE TRAN before_load", TransactionAction.Save)]
    public void Transaction_Statements_SayWhatTheyDo(string sql, TransactionAction action)
    {
        var script = new AseCollection();
        script.ParseScript($"{sql}\nSELECT 1");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(script.Breakdowns, Has.Count.EqualTo(2));
            Assert.That(script.Breakdowns[0], Is.InstanceOf<TransactionBreakdown>());
            Assert.That(((TransactionBreakdown)script.Breakdowns[0]).Action, Is.EqualTo(action));
            Assert.That(Written((TransactionBreakdown)script.Breakdowns[0]), Is.EqualTo(sql));
        }
    }

    [Test]
    public void Transaction_RollbackTrigger_IsNotATransactionStatement()
    {
        Assert.That(TransactionBreakdown.TryParse("ROLLBACK TRIGGER", out _, out _), Is.False);
    }

    [Test]
    public void ParseScript_CreateProcedure_RunsToTheEndOfItsBatch()
    {
        var script = new AseCollection();
        script.ParseScript(
            "CREATE PROCEDURE close_month @month int AS\nBEGIN\n    UPDATE months SET closed = 1 WHERE id = @month\nEND\nSELECT 'still the body'\ngo\nEXEC close_month 12\ngo");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(Kinds(script), Is.EqualTo(new[] { nameof(RawSqlBreakdown), nameof(ProcedureBreakdown) }));
            Assert.That(script.Breakdowns[0].RawSql, Does.EndWith("SELECT 'still the body'"));
        }
    }

    [Test]
    public void GetAseScript_KeepsTheBatches()
    {
        var script = new AseCollection();
        script.ParseScript("DECLARE @n int\nSELECT @n = 1\ngo\nSELECT 2\ngo");

        Assert.That(script.GetAseScript().ReplaceLineEndings("\n"), Is.EqualTo(
            "DECLARE @n int\nSELECT \n     @n = 1\ngo\nSELECT \n     2\ngo"));
    }

    [Test]
    public void GetAseScript_StatementAddedInCode_IsABatchOfItsOwn()
    {
        var script = new AseCollection();
        script.ParseScript("PRINT 'a'\nPRINT 'b'");
        script.Add(new QueryBreakdown("1", string.Empty));

        Assert.That(script.GetAseScript().ReplaceLineEndings("\n"), Is.EqualTo("PRINT 'a'\nPRINT 'b'\ngo\nSELECT \n     1\ngo"));
    }

    [Test]
    public void Collection_Analysis_CoversItsQueries()
    {
        var script = new AseCollection();
        script.ParseScript("SELECT a, b FROM t WHERE a = @a\ngo\nSELECT c FROM u, t WHERE c = @a AND d = @d\nPRINT 'x'");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(script.QueryCount, Is.EqualTo(2));
            Assert.That(script.UniqueTableCount, Is.EqualTo(2));
            Assert.That(script.TotalSelectedColumns, Is.EqualTo(3));
            Assert.That(script.GetQuerySummaries().Count(), Is.EqualTo(2));
        }
    }

    [Test]
    public void Clone_Block_HasItsOwnStatements()
    {
        var block = BlockBreakdown.Parse("BEGIN SELECT a FROM t END");
        var clone = (BlockBreakdown)block.Clone();
        ((QueryBreakdown)clone.Statements[0]).FromClause.Clause = "u";

        Assert.That(((QueryBreakdown)block.Statements[0]).FromClause.Clause, Is.EqualTo("t"));
    }
}
