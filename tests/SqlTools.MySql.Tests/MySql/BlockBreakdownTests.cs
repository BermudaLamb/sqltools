using SqlTools.Breakdowns.MySql;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;

namespace SqlTools.MySql.Tests;

/// <summary>
/// #178: MySQL compound statements (BEGIN ... END), with the statements of their body broken down.
/// </summary>
[TestFixture]
public class BlockBreakdownTests
{
    private static readonly string LabelledBlock = string.Join("\n",
        "proc: BEGIN",
        "  DECLARE n INT DEFAULT 0;",
        "  SELECT COUNT(*) INTO n FROM orders WHERE status = 'open; really';",
        "  IF n > 0 THEN",
        "    UPDATE orders SET flag = 1 WHERE status = 'open';",
        "  END IF;",
        "  CALL notify(n);",
        "END proc");

    private static string Lines(string sql) => sql.ReplaceLineEndings("\n");

    [Test]
    public void Parse_LabelledBlock_BreaksDownItsStatements()
    {
        var block = BlockBreakdown.Parse(LabelledBlock);

        Assert.Multiple(() =>
        {
            Assert.That(block.Label, Is.EqualTo("proc"));
            Assert.That(block.RawSql, Is.EqualTo(LabelledBlock));
            Assert.That(block.Statements, Has.Count.EqualTo(4));
        });

        Assert.Multiple(() =>
        {
            // DECLARE and IF are kept as their text.
            Assert.That(block.Statements[0], Is.InstanceOf<RawSqlBreakdown>());
            Assert.That(block.Statements[0].RawSql, Is.EqualTo("DECLARE n INT DEFAULT 0"));

            var select = block.Statements[1] as QueryBreakdown;
            Assert.That(select, Is.Not.Null);
            Assert.That(select!.SelectClause.Clause, Is.EqualTo("COUNT(*) INTO n"));
            Assert.That(select.FromClause.Clause, Is.EqualTo("orders"));
            Assert.That(select.WhereClause.Clause, Is.EqualTo("status = 'open; really'"));

            Assert.That(block.Statements[2], Is.InstanceOf<RawSqlBreakdown>());
            Assert.That(block.Statements[2].RawSql, Does.StartWith("IF n > 0 THEN").And.EndWith("END IF"));

            var call = block.Statements[3] as ProcedureBreakdown;
            Assert.That(call, Is.Not.Null);
            Assert.That(call!.ProcedureName.Clause, Is.EqualTo("notify"));
            Assert.That(call.PositionalParameters, Is.EqualTo(new[] { "n" }));
        });
    }

    [Test]
    public void GetSql_WritesTheLabelAndEndsEachStatement()
    {
        var sql = Lines(BlockBreakdown.Parse(LabelledBlock).GetSql(includeSetupFinish: false));

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.StartWith("proc: BEGIN\n     DECLARE n INT DEFAULT 0;\n     SELECT\n          COUNT(*) INTO n\n     FROM\n"));
            Assert.That(sql, Does.Contain("          status = 'open; really';\n     IF n > 0 THEN\n"));
            Assert.That(sql, Does.EndWith("     END IF;\n     CALL notify(n);\nEND proc\n"));
        });
    }

    [Test]
    public void Parse_NestedBlockLoopAndCaseWithIfFunction_StayWhole()
    {
        var block = BlockBreakdown.Parse(string.Join("\n",
            "BEGIN",
            "  DECLARE v INT;",
            "  SET v = CASE WHEN @a > 0 THEN IF(@b, 1, 2) ELSE 0 END;",
            "  inner_blk: BEGIN",
            "    INSERT INTO log (msg) VALUES ('ok');",
            "  END inner_blk;",
            "  WHILE v < 3 DO",
            "    SET v = v + 1;",
            "  END WHILE;",
            "END;"));

        Assert.Multiple(() =>
        {
            Assert.That(block.Label, Is.Null);
            Assert.That(block.Statements, Has.Count.EqualTo(4));
            Assert.That(block.Statements[1].RawSql, Is.EqualTo("SET v = CASE WHEN @a > 0 THEN IF(@b, 1, 2) ELSE 0 END"));
            Assert.That(block.Statements[2], Is.InstanceOf<BlockBreakdown>());
            Assert.That(block.Statements[3].RawSql, Does.StartWith("WHILE v < 3 DO").And.EndWith("END WHILE"));
        });

        var nested = (BlockBreakdown)block.Statements[2];
        Assert.Multiple(() =>
        {
            Assert.That(nested.Label, Is.EqualTo("inner_blk"));
            Assert.That(nested.Statements.Single(), Is.InstanceOf<InsertBreakdown>());
            Assert.That(((InsertBreakdown)nested.Statements[0]).TableName.Clause, Is.EqualTo("log"));
        });
    }

    [Test]
    public void Parse_LoopAndRepeat_AreEachOneStatement()
    {
        var block = BlockBreakdown.Parse(string.Join("\n",
            "BEGIN",
            "  lp: LOOP",
            "    LEAVE lp;",
            "  END LOOP lp;",
            "  REPEAT SET @i = @i + 1; UNTIL @i > 3 END REPEAT;",
            "END"));

        Assert.That(block.Statements.Select(statement => statement.RawSql), Is.EqualTo(new[]
        {
            "lp: LOOP\n    LEAVE lp;\n  END LOOP lp",
            "REPEAT SET @i = @i + 1; UNTIL @i > 3 END REPEAT",
        }));
    }

    [Test]
    public void Parse_EndAtTheVeryEnd_ClosesTheBlock() =>
        Assert.That(BlockBreakdown.Parse("BEGIN SELECT 1; END").Statements.Single(), Is.InstanceOf<QueryBreakdown>());

    [Test]
    public void Parse_EmptyBlock()
    {
        var block = BlockBreakdown.Parse("BEGIN END");

        Assert.Multiple(() =>
        {
            Assert.That(block.Statements, Is.Empty);
            Assert.That(Lines(block.GetSql(includeSetupFinish: false)), Is.EqualTo("BEGIN\nEND\n"));
        });
    }

    [Test]
    public void GetSql_KeepsASemicolonThatIsThere_AndAddsNoneToAComment()
    {
        var block = new BlockBreakdown
        {
            Statements =
            [
                new RawSqlBreakdown { RawSql = "SET @a = 1;" },
                new RawSqlBreakdown { RawSql = "-- note" },
            ]
        };

        Assert.That(Lines(block.GetSql(includeSetupFinish: false)), Is.EqualTo("BEGIN\n     SET @a = 1;\n     -- note\nEND\n"));
    }

    [Test]
    public void Clone_CopiesTheStatements()
    {
        var block = BlockBreakdown.Parse(LabelledBlock);

        var clone = (BlockBreakdown)block.Clone();

        Assert.Multiple(() =>
        {
            Assert.That(clone.Label, Is.EqualTo("proc"));
            Assert.That(clone.Statements, Is.Not.SameAs(block.Statements));
            Assert.That(clone.Statements[0], Is.Not.SameAs(block.Statements[0]));
            Assert.That(clone.GetSql(), Is.EqualTo(block.GetSql()));
        });
    }

    [TestCase(" ", "SQL statement cannot be null or empty.")]
    [TestCase("SELECT 1", "A block must start with BEGIN, or a label and BEGIN.")]
    [TestCase("lbl:", "A block must start with BEGIN, or a label and BEGIN.")]
    [TestCase("BEGIN SELECT 1;", "Could not find the END that closes the block's BEGIN.")]
    [TestCase("BEGIN; SELECT 1", "Could not find the END that closes the block's BEGIN.")]
    public void TryParse_NotABlock_Fails(string sql, string expected)
    {
        var parsed = BlockBreakdown.TryParse(sql, out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(error, Is.EqualTo(expected));
        });
    }

    [Test]
    public void TryParse_TwoArguments_Parses()
    {
        var parsed = BlockBreakdown.TryParse("BEGIN END", out var block);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.True);
            Assert.That(block, Is.InstanceOf<ISqlBreakdown>());
        });
    }

    [Test]
    public void Parse_Blank_Throws() =>
        Assert.That(() => BlockBreakdown.Parse(" "), Throws.ArgumentNullException);

    [Test]
    public void Parse_NotABlock_ThrowsFormatException() =>
        Assert.That(() => BlockBreakdown.Parse("SELECT 1"),
            Throws.InstanceOf<FormatException>().With.Message.EqualTo("Failed to parse block: A block must start with BEGIN, or a label and BEGIN."));
}
