using SqlTools.Breakdowns.MariaDb;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;

namespace SqlTools.MariaDb.Tests;

/// <summary>
/// #179: MariaDB blocks, SET STATEMENT, one statement by its kind, and scripts.
/// </summary>
[TestFixture]
public class BlockAndScriptTests
{
    private static string Sql(ISqlBreakdown breakdown) => breakdown.GetSql(includeSetupFinish: false).ReplaceLineEndings("\n");

    [Test]
    public void Block_Parse_NotAtomic_WithAForLoop()
    {
        var sql = string.Join("\n",
            "BEGIN NOT ATOMIC",
            "  DECLARE n INT;",
            "  FOR i IN 1..3 DO",
            "    INSERT INTO t VALUES (i);",
            "    SET n = i;",
            "  END FOR;",
            "  INSERT INTO t VALUES (9) RETURNING id;",
            "  /*M!100100 SET @x = 1 */;",
            "END");

        var block = BlockBreakdown.Parse(sql);

        Assert.Multiple(() =>
        {
            Assert.That(block.IsNotAtomic, Is.True);
            Assert.That(block.Label, Is.Null);
            Assert.That(block.RawSql, Is.EqualTo(sql));
            Assert.That(block.Statements.Select(statement => statement.GetType()), Is.EqualTo(new[]
            {
                typeof(RawSqlBreakdown), typeof(RawSqlBreakdown), typeof(InsertBreakdown), typeof(RawSqlBreakdown),
            }));
            Assert.That(block.Statements[1].RawSql, Does.StartWith("FOR i IN 1..3 DO").And.EndWith("END FOR"));
            Assert.That(Sql(block), Does.StartWith("BEGIN NOT ATOMIC\n     DECLARE n INT;\n").And.EndWith("     /*M!100100 SET @x = 1 */;\nEND\n"));
        });
    }

    [TestCase("lbl: BEGIN NOT ATOMIC END lbl", true, "lbl: BEGIN NOT ATOMIC\nEND lbl\n")]
    [TestCase("BEGIN END", false, "BEGIN\nEND\n")]
    public void Block_GetSql_WritesItsOpening(string sql, bool isNotAtomic, string expected)
    {
        var parsed = BlockBreakdown.TryParse(sql, out var block);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.True);
            Assert.That(block.IsNotAtomic, Is.EqualTo(isNotAtomic));
            Assert.That(Sql(block), Is.EqualTo(expected));
        });
    }

    [Test]
    public void Block_Parse_CaseBeforeForUpdate_IsNotALoop()
    {
        var block = BlockBreakdown.Parse("BEGIN SELECT CASE WHEN a THEN 1 END FOR UPDATE; SELECT 2; END");

        Assert.That(block.Statements.Select(statement => statement.RawSql), Is.EqualTo(new[] { "SELECT CASE WHEN a THEN 1 END FOR UPDATE", "SELECT 2" }));
    }

    [TestCase(" ", "SQL statement cannot be null or empty.")]
    [TestCase("SELECT 1", "A block must start with BEGIN, or a label and BEGIN.")]
    [TestCase("BEGIN NOT ATOMIC SELECT 1;", "Could not find the END that closes the block's BEGIN.")]
    public void Block_TryParse_NotABlock_Fails(string sql, string expected)
    {
        var parsed = BlockBreakdown.TryParse(sql, out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(error, Is.EqualTo(expected));
        });
    }

    [Test]
    public void SetStatement_Parse_BreaksDownItsStatement()
    {
        var set = SetStatementBreakdown.Parse("SET STATEMENT max_statement_time = 1, sort_buffer_size = 100 FOR SELECT 1");

        var clone = (SetStatementBreakdown)set.Clone();

        Assert.Multiple(() =>
        {
            Assert.That(set.Settings, Is.EqualTo("max_statement_time = 1, sort_buffer_size = 100"));
            Assert.That(set.Statement, Is.InstanceOf<QueryBreakdown>());
            Assert.That(Sql(set), Is.EqualTo("SET STATEMENT max_statement_time = 1, sort_buffer_size = 100 FOR\nSELECT \n     1\n"));
            Assert.That(clone.Statement, Is.Not.SameAs(set.Statement));
            Assert.That(Sql(clone), Is.EqualTo(Sql(set)));
        });
    }

    [TestCase(" ")]
    [TestCase("SET @a = 1")]
    [TestCase("SET STATEMENT a = 1")]
    [TestCase("SET STATEMENT FOR SELECT 1")]
    public void SetStatement_TryParse_NotOne_Fails(string sql)
    {
        var parsed = SetStatementBreakdown.TryParse(sql, out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(error, Does.StartWith("Could not parse SET STATEMENT."));
        });
    }

    [TestCase("WITH a AS (SELECT 1) SELECT * FROM a", typeof(QueryBreakdown))]
    [TestCase("INSERT INTO t VALUES (1)", typeof(InsertBreakdown))]
    [TestCase("REPLACE INTO t VALUES (1)", typeof(InsertBreakdown))]
    [TestCase("UPDATE t SET a = 1", typeof(UpdateBreakdown))]
    [TestCase("DELETE FROM t RETURNING *", typeof(DeleteBreakdown))]
    [TestCase("BEGIN NOT ATOMIC END", typeof(BlockBreakdown))]
    [TestCase("CALL p", typeof(ProcedureBreakdown))]
    [TestCase("SET STATEMENT a = 1 FOR SELECT 1", typeof(SetStatementBreakdown))]
    [TestCase("SET @a = 1", typeof(RawSqlBreakdown))]
    [TestCase("CREATE SEQUENCE s START WITH 1", typeof(RawSqlBreakdown))]
    [TestCase("(SELECT 1) UNION SELECT 2", typeof(RawSqlBreakdown))]
    public void StatementBreakdown_BreaksDownByTheFirstWord(string sql, Type expected)
    {
        var breakdown = StatementBreakdown.Parse(sql);

        Assert.Multiple(() =>
        {
            Assert.That(breakdown, Is.InstanceOf(expected));
            Assert.That(breakdown.RawSql, Is.EqualTo(sql));
        });
    }

    [Test]
    public void Collection_ParseScript_BreaksDownEachStatement()
    {
        var script = string.Join("\n",
            "/*M!999999\\- enable the sandbox mode */;",
            "CREATE SEQUENCE s;",
            "SET STATEMENT max_statement_time = 1 FOR SELECT NEXTVAL(s);",
            "REPLACE INTO t VALUES (1);",
            "FOR i IN 1..2 DO SELECT i; END FOR;",
            "SELECT 1;");
        var collection = new QueryBreakdownCollection();

        collection.ParseScript(script);

        Assert.Multiple(() =>
        {
            Assert.That(collection.Breakdowns.Select(breakdown => breakdown.GetType()), Is.EqualTo(new[]
            {
                typeof(RawSqlBreakdown), typeof(RawSqlBreakdown), typeof(SetStatementBreakdown),
                typeof(InsertBreakdown), typeof(RawSqlBreakdown), typeof(QueryBreakdown),
            }));
            Assert.That(collection.QueryBreakdowns, Has.Count.EqualTo(1));
            Assert.That(collection.GetTotalSelectedColumns(), Is.EqualTo(1));
            Assert.That(QueryBreakdownCollection.SplitStatements(script)[4], Is.EqualTo("FOR i IN 1..2 DO SELECT i; END FOR"));
        });
    }

    [Test]
    public void Collection_GetMariaDbScript_WritesABlockBetweenDelimiterLines()
    {
        var collection = new QueryBreakdownCollection(new ISqlBreakdown[] { BlockBreakdown.Parse("BEGIN NOT ATOMIC SELECT 1; END") });

        var script = collection.GetMariaDbScript().ReplaceLineEndings("\n");

        Assert.That(script, Does.StartWith("DELIMITER //\nBEGIN NOT ATOMIC\n").And.EndWith("\nEND//\nDELIMITER ;"));
    }
}
