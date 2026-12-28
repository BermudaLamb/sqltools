using SqlTools.Breakdowns.BigQuery;
using SqlTools.Breakdowns.SqlServer;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces.QueryEngine;
using BigQueryCollection = SqlTools.Breakdowns.BigQuery.QueryBreakdownCollection;
using ProcedureBreakdown = SqlTools.Breakdowns.BigQuery.ProcedureBreakdown;
using QueryBreakdown = SqlTools.Breakdowns.BigQuery.QueryBreakdown;
using UpdateBreakdown = SqlTools.Breakdowns.BigQuery.UpdateBreakdown;

namespace SqlTools.BigQuery.Tests;

/// <summary>
/// #181: BigQuery's scripts: how they're split, their BEGIN ... END blocks, and the BEGIN that starts a transaction.
/// </summary>
[TestFixture]
public class ScriptTests
{
    private static string Written(SqlBreakdownBase breakdown) => breakdown.GetSql(includeSetupFinish: false).ReplaceLineEndings("\n");

    // Each is one statement, kept as its text.
    [TestCase("DECLARE a, b INT64 DEFAULT 1")]
    [TestCase("SET (a, b) = (1, 2)")]
    [TestCase("IF a > 1 THEN SELECT IF(a, 1, 2); ELSEIF a = 0 THEN SET a = 1; ELSE IF b THEN SELECT 1; END IF; END IF")]
    [TestCase("LOOP SET a = a + 1; IF a > 9 THEN LEAVE; END IF; END LOOP")]
    [TestCase("WHILE a < 9 DO SET a = CASE WHEN b THEN IF(b, 1, 2) ELSE 2 END; END WHILE")]
    [TestCase("REPEAT SET a = a + 1; UNTIL a > 9 END REPEAT")]
    [TestCase("FOR r IN (SELECT word FROM d.t) DO SELECT r.word; END FOR")]
    [TestCase("CASE WHEN a THEN SELECT 1; SELECT 2; ELSE BEGIN SELECT 3; END; END CASE")]
    [TestCase("outer_1: LOOP inner_1: WHILE TRUE DO BREAK outer_1; END WHILE inner_1; END LOOP outer_1")]
    [TestCase("EXECUTE IMMEDIATE 'SELECT ?; SELECT 2' INTO a USING 1")]
    [TestCase("CREATE OR REPLACE PROCEDURE d.p(x INT64) OPTIONS(strict_mode = TRUE) BEGIN DECLARE y INT64; BEGIN SELECT 1; END; END")]
    [TestCase("CREATE FUNCTION d.f() RETURNS STRING LANGUAGE js AS r\"\"\"return 'a;b'; // \"c\"; \"\"\"")]
    [TestCase("MERGE d.t USING s ON t.id = s.id WHEN MATCHED THEN UPDATE SET a = 1 WHEN NOT MATCHED THEN INSERT ROW")]
    [TestCase("FROM t |> WHERE a > 1")]
    [TestCase("SELECT a FROM t |> LIMIT 1")]
    [TestCase("CALL broken")]
    public void Parse_OtherStatements_AreKeptWhole(string statement)
    {
        var script = new BigQueryCollection();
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
    public void SplitStatements_BlockWordsAsNames_OpenNothing()
    {
        string[] statements =
        [
            "SELECT begin, loop, t.end, repeat FROM t",
            "SELECT IF(a, 1, 2) FROM my-begin.d.t",
            "-- it's; a comment\nSELECT ';', `;` # ;\n, 1",
            "SELECT 1",
        ];

        Assert.That(BigQueryCollection.SplitStatements(string.Join(";\n", statements) + ";; -- end"), Is.EqualTo(statements));
    }

    [Test]
    public void Block_Statements_AreBrokenDown()
    {
        var block = BlockBreakdown.Parse(
            "work: BEGIN DECLARE x INT64; -- first\nSELECT CASE WHEN a THEN 1 END FROM t; UPDATE t SET a = 1 WHERE TRUE; "
            + "BEGIN CALL d.p(); END; IF x = 1 THEN SELECT 1; END IF; END work;");

        Assert.Multiple(() =>
        {
            Assert.That(block.Label, Is.EqualTo("work"));
            Assert.That(block.Statements.Select(statement => statement.GetType()), Is.EqualTo(new[]
            {
                typeof(RawSqlBreakdown), typeof(QueryBreakdown), typeof(UpdateBreakdown), typeof(BlockBreakdown), typeof(RawSqlBreakdown),
            }));
            Assert.That(((BlockBreakdown)block.Statements[3]).Statements[0], Is.InstanceOf<ProcedureBreakdown>());
            Assert.That(block.IsUsingExceptionSection, Is.False);
            Assert.That(Written(block), Does.StartWith("work: BEGIN\n     DECLARE x INT64;\n     -- first\n     SELECT\n"));
            Assert.That(Written(block), Does.EndWith("     BEGIN\n          CALL d.p();\n     END;\n     IF x = 1 THEN SELECT 1; END IF;\nEND work\n"));
        });
    }

    [Test]
    public void Block_TransactionWithHandler_IsReadAndWrittenBack()
    {
        var block = BlockBreakdown.Parse(
            "BEGIN BEGIN TRANSACTION; DELETE t WHERE TRUE; COMMIT TRANSACTION; "
            + "EXCEPTION WHEN ERROR THEN SELECT @@error.message; ROLLBACK TRANSACTION; END");

        Assert.Multiple(() =>
        {
            Assert.That(block.Statements, Has.Count.EqualTo(3));
            Assert.That(block.Statements[0], Is.InstanceOf<TransactionBreakdown>());
            Assert.That(block.ExceptionSection, Is.EqualTo("WHEN ERROR THEN SELECT @@error.message; ROLLBACK TRANSACTION;"));
            Assert.That(Written(block), Is.EqualTo(
                "BEGIN\n     -- BigQuery: BEGIN starts a transaction here; it does not open a block.\n     BEGIN TRANSACTION;\n"
                + "     DELETE FROM\n          t\n     WHERE\n          TRUE;\n"
                + "     -- BigQuery: COMMIT ends the transaction and keeps its changes.\n     COMMIT TRANSACTION;\n"
                + "EXCEPTION\n     WHEN ERROR THEN SELECT @@error.message; ROLLBACK TRANSACTION;\nEND\n"));
            Assert.That(Written(BlockBreakdown.Parse(Written(block))), Is.EqualTo(Written(block)));
        });
    }

    [Test]
    public void Block_CommentsAroundStatements_AreKept()
    {
        var block = BlockBreakdown.Parse("-- before\nBEGIN SELECT 1; -- after\nEND");

        Assert.Multiple(() =>
        {
            Assert.That(((QueryBreakdown)block.Statements[0]).Comment, Is.EqualTo("-- before"));
            Assert.That(Written(block), Does.EndWith("     -- after\nEND\n"));
        });
    }

    [Test]
    public void Block_Empty_IsABlock() => Assert.That(BlockBreakdown.Parse("BEGIN END").Statements, Is.Empty);

    [Test]
    public void Block_Clone_HasItsOwnStatements()
    {
        var block = BlockBreakdown.Parse("BEGIN SELECT 1; END");

        ((QueryBreakdown)((BlockBreakdown)block.Clone()).Statements[0]).SelectClause.Clause = "2";

        Assert.That(Written(block), Does.Contain("1;"));
    }

    [TestCase("BEGIN SELECT 1;")]
    [TestCase("BEGIN SELECT 1; END x")]
    [TestCase("a: BEGIN SELECT 1; END a b")]
    [TestCase("a: LOOP SELECT 1; END LOOP")]
    [TestCase("BEGIN TRANSACTION")]
    [TestCase("BEGIN")]
    [TestCase("SELECT 1")]
    public void Block_WhatItCannotRead_IsRefused(string sql) => Assert.That(BlockBreakdown.TryParse(sql, out _), Is.False);

    [TestCase("BEGIN", "starts a transaction")]
    [TestCase("begin transaction", "starts a transaction")]
    [TestCase("COMMIT TRANSACTION", "keeps its changes")]
    [TestCase("ROLLBACK", "undoes its changes")]
    public void Transaction_IsWrittenBelowItsNote(string sql, string note)
    {
        var transaction = TransactionBreakdown.Parse($"# mine\n{sql};");
        var written = Written(transaction);

        Assert.Multiple(() =>
        {
            Assert.That(transaction.Statement.Clause, Is.EqualTo(sql));
            Assert.That(transaction.Note, Does.StartWith("-- BigQuery: ").And.Contains(note));
            Assert.That(written, Is.EqualTo($"{transaction.Note}\n# mine\n{sql}"));
            Assert.That(Written(TransactionBreakdown.Parse(written)), Is.EqualTo(written));
            Assert.That(Written((TransactionBreakdown)transaction.Clone()), Is.EqualTo(written));
        });
    }

    [TestCase("BEGIN SELECT 1; END")]
    [TestCase("BEGIN WORK")]
    [TestCase("END")]
    public void Transaction_WhatIsNotOne_IsRefused(string sql)
        => Assert.That(TransactionBreakdown.TryParse(sql, out _, out _), Is.False);

    [Test]
    public void GetScript_EndsEachStatement()
    {
        var script = new BigQueryCollection();
        script.ParseScript("BEGIN; CALL d.p(); SET a = 1 -- one\n; COMMIT");

        var written = script.GetScript().ReplaceLineEndings("\n");

        Assert.Multiple(() =>
        {
            Assert.That(written, Does.Contain("\nBEGIN;\nCALL d.p();\nSET a = 1 -- one;\n").Or.Contain("\nBEGIN;\nCALL d.p();\nSET a = 1 -- one\n;\n"));
            Assert.That(written, Does.EndWith("\nCOMMIT;"));
            Assert.That(BigQueryCollection.SplitStatements(written), Has.Count.EqualTo(4));
        });
    }

    [Test]
    public void GetBigQueryScript_IsGetScript()
    {
        var script = new BigQueryCollection();
        script.ParseScript("BEGIN; CALL d.p(); COMMIT");

#pragma warning disable CS0618 // The getter GetScript() replaces (#327) is kept and must still work.
        Assert.That(script.GetBigQueryScript(), Is.EqualTo(script.GetScript()));
#pragma warning restore CS0618
    }

    [Test]
    public void Collection_Report_CoversItsQueries()
    {
        var script = new BigQueryCollection([QueryBreakdown.Parse("SELECT a, b FROM t WHERE a = @a"), QueryBreakdown.Parse("SELECT a FROM u")]);
        IQueryBreakdownCollectionView view = script;

        Assert.Multiple(() =>
        {
            Assert.That(view.QueryCount, Is.EqualTo(2));
            Assert.That(view.TotalSelectedColumns, Is.EqualTo(3));
            Assert.That(view.UniqueTableCount, Is.EqualTo(2));
            Assert.That(view.UniqueParameterCount, Is.EqualTo(1));
            Assert.That(view.QueriesForReport, Has.Count.EqualTo(2));
            Assert.That(view.ParameterUsageRecords.Single(), Is.EqualTo(new ParameterUsageRecord("@a", null, 1, 2, false)));
            Assert.That(script.GetQuerySummaries().First().HasWhereClause, Is.True);
            Assert.That(() => StatementBreakdown.Parse(null!), Throws.ArgumentNullException);
            Assert.That(StatementBreakdown.Parse("-- only").RawSql, Is.EqualTo("-- only"));
        });
    }
}
