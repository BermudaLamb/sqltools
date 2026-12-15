using SqlTools.Breakdowns.MariaDb;
using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.MariaDb.Tests;

/// <summary>
/// #179: MariaDB INSERT, REPLACE, UPDATE, DELETE and CALL breakdowns.
/// </summary>
[TestFixture]
public class DmlBreakdownTests
{
    private static string Sql(SqlBreakdownBase breakdown) => breakdown.GetSql(includeSetupFinish: false).ReplaceLineEndings("\n");

    [Test]
    public void Insert_Parse_ReturningAfterTheUpsert()
    {
        var insert = InsertBreakdown.Parse(
            "INSERT INTO t (id, n) VALUES (NEXT VALUE FOR s, 1), (2, 3) ON DUPLICATE KEY UPDATE n = VALUE(n) RETURNING id, n;");

        Assert.Multiple(() =>
        {
            Assert.That(insert.IsReplace, Is.False);
            Assert.That(insert.ValuesClause.Clause, Is.EqualTo("NEXT VALUE FOR s, 1"));
            Assert.That(insert.AdditionalRows, Is.EqualTo(new[] { "2, 3" }));
            Assert.That(insert.OnDuplicateKeyUpdateClause.Clause, Is.EqualTo("n = VALUE(n)"));
            Assert.That(insert.ReturningClause.Clause, Is.EqualTo("id, n"));
            Assert.That(Sql(insert), Is.EqualTo(
                "INSERT INTO \n     t (id, n)\n     VALUES (NEXT VALUE FOR s, 1), (2, 3)\nON DUPLICATE KEY UPDATE \n     n = VALUE(n)\nRETURNING \n     id, n\n"));
        });
    }

    [Test]
    public void Insert_Parse_Replace()
    {
        var replace = InsertBreakdown.Parse("REPLACE LOW_PRIORITY INTO t (id) VALUES (1) RETURNING id");

        Assert.Multiple(() =>
        {
            Assert.That(replace.IsReplace, Is.True);
            Assert.That(replace.Modifiers, Is.EqualTo("LOW_PRIORITY"));
            Assert.That(replace.TableName.Clause, Is.EqualTo("t"));
            Assert.That(Sql(replace), Is.EqualTo("REPLACE LOW_PRIORITY INTO \n     t (id)\n     VALUES (1)\nRETURNING \n     id\n"));
        });
    }

    [Test]
    public void Insert_Parse_MariaDbCommentsStay_AndOthersGo()
    {
        var insert = InsertBreakdown.Parse("INSERT INTO t VALUES (/*M!100100 1 + */ 2), (3 -- three\n)");

        Assert.Multiple(() =>
        {
            Assert.That(insert.ValuesClause.Clause, Is.EqualTo("/*M!100100 1 + */ 2"));
            Assert.That(insert.AdditionalRows, Is.EqualTo(new[] { "3" }));
        });
    }

    [TestCase("INSERT INTO t (a) VALUES (1) AS new ON DUPLICATE KEY UPDATE a = new.a")]
    [TestCase("INSERT INTO t (a) VALUES (1) RETURNING")]
    [TestCase("INSERT INTO t SELECT 1")]
    [TestCase("REPLACE INTO t VALUES (1) ON DUPLICATE KEY UPDATE a = 1")]
    public void Insert_TryParse_NotOneItReads_Fails(string sql)
    {
        var parsed = InsertBreakdown.TryParse(sql, out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(error, Does.StartWith("Could not parse INSERT or REPLACE statement."));
        });
    }

    [TestCase(null, "SQL statement cannot be null or empty.")]
    [TestCase("SELECT 1", "SQL statement must start with INSERT.")]
    public void Insert_TryParse_NotAnInsert_Fails(string? sql, string expected)
    {
        var parsed = InsertBreakdown.TryParse(sql!, out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(error, Is.EqualTo(expected));
        });
    }

    [Test]
    public void Update_Parse_PortionAndReturning()
    {
        var update = UpdateBreakdown.Parse(
            "UPDATE IGNORE t FOR PORTION OF valid FROM '2024-01-01' TO '2025-01-01' SET a = a + 1 WHERE id = 1 ORDER BY id LIMIT 2 RETURNING id, OLD_VALUE(a)");
        var sql = Sql(update);

        Assert.Multiple(() =>
        {
            Assert.That(update.Modifiers, Is.EqualTo("IGNORE"));
            Assert.That(update.TableName.Clause, Is.EqualTo("t"));
            Assert.That(update.ForPortionOfClause.Clause, Is.EqualTo("valid FROM '2024-01-01' TO '2025-01-01'"));
            Assert.That(update.SetClause.Clause, Is.EqualTo("a = a + 1"));
            Assert.That(update.LimitClause.Clause, Is.EqualTo("2"));
            Assert.That(update.ReturningClause.Clause, Is.EqualTo("id, OLD_VALUE(a)"));
            Assert.That(sql, Is.EqualTo(
                "UPDATE IGNORE \n     t FOR PORTION OF valid FROM '2024-01-01' TO '2025-01-01'\nSET \n     a = a + 1\n"
                + "WHERE \n     id = 1\nORDER BY \n     id\nLIMIT 2\nRETURNING \n     id, OLD_VALUE(a)\n"));
        });
    }

    [Test]
    public void Update_Parse_WithoutEither() =>
        Assert.That(Sql(UpdateBreakdown.Parse("UPDATE t SET a = 1")), Is.EqualTo("UPDATE \n     t\nSET \n     a = 1\n"));

    [Test]
    public void Delete_Parse_PortionAndReturning()
    {
        var delete = DeleteBreakdown.Parse("DELETE FROM t FOR PORTION OF valid FROM '2024-01-01' TO '2025-01-01' WHERE x = 1 RETURNING id");

        Assert.Multiple(() =>
        {
            Assert.That(delete.FromClause.Clause, Is.EqualTo("t"));
            Assert.That(delete.ForPortionOfClause.Clause, Is.EqualTo("valid FROM '2024-01-01' TO '2025-01-01'"));
            Assert.That(delete.ReturningClause.Clause, Is.EqualTo("id"));
            Assert.That(Sql(delete), Is.EqualTo(
                "DELETE \nFROM \n     t FOR PORTION OF valid FROM '2024-01-01' TO '2025-01-01'\nWHERE \n     x = 1\nRETURNING \n     id\n"));
        });
    }

    [Test]
    public void Delete_Parse_History()
    {
        var delete = DeleteBreakdown.Parse("DELETE HISTORY FROM t BEFORE SYSTEM_TIME '2024-01-01'");

        Assert.Multiple(() =>
        {
            Assert.That(delete.DeleteClause.Clause, Is.EqualTo("HISTORY"));
            Assert.That(delete.FromClause.Clause, Is.EqualTo("t BEFORE SYSTEM_TIME '2024-01-01'"));
        });
    }

    [Test]
    public void UpdateAndDelete_TryParse_NotOnesTheyRead_Fail()
    {
        Assert.Multiple(() =>
        {
            foreach (var sql in new[] { "UPDATE t", "UPDATE t SET a = 1 RETURNING" })
            {
                Assert.That(UpdateBreakdown.TryParse(sql, out _, out var error), Is.False);
                Assert.That(error, Does.StartWith("Could not parse UPDATE statement."));
            }

            foreach (var sql in new[] { "DELETE t", "DELETE FROM t RETURNING" })
            {
                Assert.That(DeleteBreakdown.TryParse(sql, out _, out var error), Is.False);
                Assert.That(error, Does.StartWith("Could not parse DELETE statement."));
            }
        });
    }

    [Test]
    public void NewBreakdowns_HaveEmptyClauses()
    {
        Assert.Multiple(() =>
        {
            Assert.That(new InsertBreakdown().ReturningClause.Clause, Is.Empty);
            Assert.That(new UpdateBreakdown().ForPortionOfClause.Clause, Is.Empty);
            Assert.That(new DeleteBreakdown().ReturningClause.Clause, Is.Empty);
        });
    }

    [Test]
    public void Call_Parse_SplitsTheArguments()
    {
        var call = ProcedureBreakdown.Parse("CALL sales.close_month(2024, CONCAT('a', 'b') /* why */, @total);");

        Assert.Multiple(() =>
        {
            Assert.That(call.ProcedureName.Clause, Is.EqualTo("sales.close_month"));
            Assert.That(call.PositionalParameters, Is.EqualTo(new[] { "2024", "CONCAT('a', 'b')", "@total" }));
            Assert.That(Sql(call), Is.EqualTo("CALL sales.close_month(2024, CONCAT('a', 'b'), @total)"));
        });
    }

    [Test]
    public void Call_BuiltInCode() => Assert.That(Sql(new ProcedureBreakdown("p")), Is.EqualTo("CALL p()"));
}
