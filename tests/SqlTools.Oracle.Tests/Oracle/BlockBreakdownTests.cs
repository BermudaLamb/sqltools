using SqlTools.Breakdowns.Oracle;
using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.Oracle.Tests;

/// <summary>
/// #170: anonymous PL/SQL blocks, with the statements of their body broken down.
/// </summary>
[TestFixture]
public class BlockBreakdownTests
{
    private static readonly string DeclareBlock = string.Join("\n",
        "DECLARE",
        "  v_count NUMBER;",
        "BEGIN",
        "  SELECT COUNT(*) INTO v_count FROM employees WHERE dept_id = :dept;",
        "  UPDATE employees SET bonus = 100 WHERE dept_id = :dept;",
        "  DBMS_OUTPUT.PUT_LINE('Done; really');",
        "EXCEPTION",
        "  WHEN OTHERS THEN NULL;",
        "END;");

    private static string Lines(string sql) => sql.ReplaceLineEndings("\n");

    [Test]
    public void Parse_DeclareBlock_BreaksDownItsStatements()
    {
        var block = BlockBreakdown.Parse(DeclareBlock);

        Assert.Multiple(() =>
        {
            Assert.That(block.DeclareSection, Is.EqualTo("v_count NUMBER;"));
            Assert.That(block.Statements, Has.Count.EqualTo(3));
            Assert.That(block.ExceptionSection, Is.EqualTo("WHEN OTHERS THEN NULL;"));
        });

        Assert.Multiple(() =>
        {
            var select = block.Statements[0] as QueryBreakdown;
            Assert.That(select, Is.Not.Null);
            Assert.That(select!.SelectClause.Clause, Is.EqualTo("COUNT(*) INTO v_count"));
            Assert.That(select.FromClause.Clause, Is.EqualTo("employees"));
            Assert.That(select.WhereClause.Clause, Is.EqualTo("dept_id = :dept"));

            var update = block.Statements[1] as UpdateBreakdown;
            Assert.That(update, Is.Not.Null);
            Assert.That(update!.TableName.Clause, Is.EqualTo("employees"));
            Assert.That(update.SetClause.Clause, Is.EqualTo("bonus = 100"));

            // Anything else is kept as its text.
            Assert.That(block.Statements[2], Is.InstanceOf<RawSqlBreakdown>());
            Assert.That(block.Statements[2].RawSql, Is.EqualTo("DBMS_OUTPUT.PUT_LINE('Done; really')"));
        });
    }

    [Test]
    public void GetSql_WritesTheSectionsAndEndsEachStatement()
    {
        var sql = Lines(BlockBreakdown.Parse(DeclareBlock).GetSql());

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Contain("DECLARE\n     v_count NUMBER;\nBEGIN\n     SELECT\n          COUNT(*) INTO v_count\n"));
            Assert.That(sql, Does.Contain("          dept_id = :dept;\n     UPDATE\n          employees\n"));
            Assert.That(sql, Does.Contain("     DBMS_OUTPUT.PUT_LINE('Done; really');\nEXCEPTION\n     WHEN OTHERS THEN NULL;\nEND;\n"));
        });
    }

    [Test]
    public void Parse_NestedBlockAndIf_StayWhole()
    {
        var block = BlockBreakdown.Parse(string.Join("\n",
            "BEGIN",
            "  IF :flag = 1 THEN",
            "    DELETE FROM queue WHERE done = 1;",
            "  END IF;",
            "  BEGIN",
            "    INSERT INTO log (msg) VALUES ('ok');",
            "  END;",
            "END;"));

        Assert.Multiple(() =>
        {
            Assert.That(block.DeclareSection, Is.Null);
            Assert.That(block.ExceptionSection, Is.Null);
            Assert.That(block.Statements, Has.Count.EqualTo(2));
            Assert.That(block.Statements[0], Is.InstanceOf<RawSqlBreakdown>());
            Assert.That(block.Statements[0].RawSql, Does.StartWith("IF :flag = 1 THEN").And.EndWith("END IF"));
            Assert.That(block.Statements[1], Is.InstanceOf<BlockBreakdown>());
        });

        var nested = (BlockBreakdown)block.Statements[1];
        Assert.That(nested.Statements.Single(), Is.InstanceOf<InsertBreakdown>());
        Assert.That(((InsertBreakdown)nested.Statements[0]).TableName.Clause, Is.EqualTo("log"));
    }

    [Test]
    public void TryParse_NotABlock_Fails()
    {
        var parsed = BlockBreakdown.TryParse("SELECT 1 FROM dual", out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(error, Does.Contain("DECLARE or BEGIN"));
        });
    }

    [Test]
    public void TryParse_WithoutEnd_Fails() =>
        Assert.That(BlockBreakdown.TryParse("BEGIN NULL;", out _, out _), Is.False);
}
