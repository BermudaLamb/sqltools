using SqlTools.Breakdowns.SqlAnywhere;
using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.SqlAnywhere.Tests.SqlAnywhere;

/// <summary>
/// #184: SQL Anywhere's INSERT, UPDATE and DELETE, with ON EXISTING, WITH AUTO NAME, TOP and FIRST, FROM in UPDATE
/// and DELETE and their ORDER BY, and its CALL and EXEC.
/// </summary>
[TestFixture]
public class DmlBreakdownTests
{
    private static string Written(SqlBreakdownBase breakdown) => breakdown.GetSql(includeSetupFinish: false).ReplaceLineEndings("\n");

    private static string OneLine(string sql) => string.Join(' ', sql.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    [Test]
    public void Insert_Values_IsOneRow()
    {
        var insert = InsertBreakdown.Parse("INSERT INTO orders (id, placed) VALUES (:id, NOW())");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(insert.TableName.Clause, Is.EqualTo("orders"));
            Assert.That(insert.InsertIntoClause.Clause, Is.EqualTo("id, placed"));
            Assert.That(insert.ValuesClause.Clause, Is.EqualTo(":id, NOW()"));
            Assert.That(Written(insert), Is.EqualTo("INSERT INTO \n     orders (id, placed)\nVALUES \n     (:id, NOW())\n"));
        }
    }

    [Test]
    public void Insert_WithoutInto_IsRead()
    {
        var insert = InsertBreakdown.Parse("INSERT work VALUES (1, 'a')");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(insert.TableName.Clause, Is.EqualTo("work"));
            Assert.That(insert.InsertIntoClause.Clause, Is.Empty);
            Assert.That(insert.ValuesClause.Clause, Is.EqualTo("1, 'a'"));
        }
    }

    [TestCase("INSERT INTO prices (id, price) ON EXISTING UPDATE VALUES (1, 9.5)", "UPDATE")]
    [TestCase("INSERT INTO prices ON EXISTING SKIP VALUES (1, 9.5)", "SKIP")]
    [TestCase("INSERT INTO prices (id, price) ON EXISTING UPDATE DEFAULTS ON VALUES (1, 9.5)", "UPDATE DEFAULTS ON")]
    public void Insert_OnExisting_IsKeptAndWrittenBack(string sql, string onExisting)
    {
        var insert = InsertBreakdown.Parse(sql);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(insert.OnExisting, Is.EqualTo(onExisting));
            Assert.That(insert.ValuesClause.Clause, Is.EqualTo("1, 9.5"));
            Assert.That(Written(insert), Does.Contain($"ON EXISTING {onExisting}\nVALUES"));
        }
    }

    [TestCase("INSERT INTO archive (id) SELECT id FROM orders WHERE placed < :cutoff", "SELECT id FROM orders WHERE placed < :cutoff")]
    [TestCase("INSERT INTO archive SELECT * FROM orders UNION ALL SELECT * FROM returns", "SELECT * FROM orders UNION ALL SELECT * FROM returns")]
    [TestCase("INSERT INTO people WITH AUTO NAME SELECT 1 AS id, 'x' AS name", "WITH AUTO NAME SELECT 1 AS id, 'x' AS name")]
    public void Insert_FromAQuery_IsTheSource(string sql, string source)
    {
        var insert = InsertBreakdown.Parse(sql);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(insert.SourceQuery.Clause, Is.EqualTo(source));
            Assert.That(Written(insert), Does.EndWith($"{source}\n"));
        }
    }

    [Test]
    public void Insert_FromAnExec_IsTheSourceInTransactSql()
    {
        var insert = InsertBreakdown.Parse("INSERT INTO #totals (region, total) EXEC sales_by_region @year = 2026", SqlAnywhereSyntax.TransactSql);

        Assert.That(insert.SourceQuery.Clause, Is.EqualTo("EXEC sales_by_region @year = 2026"));
    }

    [Test]
    public void Insert_Comments_GoToTheirClauses()
    {
        var insert = InsertBreakdown.Parse("-- new order\nINSERT INTO orders (id) /* the key */ VALUES (1)");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(insert.TableName.Comment, Is.EqualTo("-- new order"));
            Assert.That(insert.InsertIntoClause.Comment, Is.EqualTo("/* the key */"));
            Assert.That(insert.ValuesClause.Clause, Is.EqualTo("1"));
        }
    }

    [Test]
    public void Update_TopFromWhereAndOrderBy_AreEachInTheirPlace()
    {
        const string Sql = "UPDATE TOP 10 orders SET status = 'late' FROM orders KEY JOIN customers WHERE customers.region = :r ORDER BY placed";
        var update = UpdateBreakdown.Parse(Sql);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(update.TopRows, Is.EqualTo("10"));
            Assert.That(update.TableName.Clause, Is.EqualTo("orders"));
            Assert.That(update.SetClause.Clause, Is.EqualTo("status = 'late'"));
            Assert.That(update.FromClause.Clause, Is.EqualTo("orders KEY JOIN customers"));
            Assert.That(update.WhereClause.Clause, Is.EqualTo("customers.region = :r"));
            Assert.That(update.OrderByClause.Clause, Is.EqualTo("placed"));
            Assert.That(OneLine(Written(update)), Is.EqualTo(Sql));
        }
    }

    [Test]
    public void Update_First_IsTopOne()
    {
        var update = UpdateBreakdown.Parse("UPDATE FIRST t SET a = 1 ORDER BY id");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(update.TopRows, Is.EqualTo("1"));
            Assert.That(update.TableName.Clause, Is.EqualTo("t"));
            Assert.That(OneLine(Written(update)), Is.EqualTo("UPDATE TOP 1 t SET a = 1 ORDER BY id"));
        }
    }

    [Test]
    public void Update_SubqueryInTheSet_KeepsItsFromAndWhere()
    {
        var update = UpdateBreakdown.Parse("UPDATE t SET a = (SELECT MAX(b) FROM u WHERE u.id = t.id) WHERE t.c = 1");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(update.SetClause.Clause, Is.EqualTo("a = (SELECT MAX(b) FROM u WHERE u.id = t.id)"));
            Assert.That(update.WhereClause.Clause, Is.EqualTo("t.c = 1"));
            Assert.That(update.FromClause.Clause ?? string.Empty, Is.Empty);
        }
    }

    [Test]
    public void Delete_TopWhereAndOrderBy_AreEachInTheirPlace()
    {
        var delete = DeleteBreakdown.Parse("DELETE TOP 100 FROM orders WHERE closed = 1 ORDER BY placed");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(delete.TopRows, Is.EqualTo("100"));
            Assert.That(delete.FromClause.Clause, Is.EqualTo("orders"));
            Assert.That(delete.WhereClause.Clause, Is.EqualTo("closed = 1"));
            Assert.That(delete.OrderByClause.Clause, Is.EqualTo("placed"));
            Assert.That(OneLine(Written(delete)), Is.EqualTo("DELETE TOP 100 FROM orders WHERE closed = 1 ORDER BY placed"));
        }
    }

    [Test]
    public void Delete_SecondFrom_IsTheTablesTheConditionJoinsTo()
    {
        var delete = DeleteBreakdown.Parse("DELETE orders FROM orders, customers WHERE customers.id = orders.cid AND customers.closed = 1");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(delete.FromClause.Clause, Is.EqualTo("orders"));
            Assert.That(delete.FromTablesClause.Clause, Is.EqualTo("orders, customers"));
            Assert.That(delete.WhereClause.Clause, Is.EqualTo("customers.id = orders.cid AND customers.closed = 1"));
        }
    }

    [Test]
    public void Delete_First_IsTopOne()
    {
        var delete = DeleteBreakdown.Parse("DELETE FIRST FROM queue ORDER BY added");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(delete.TopRows, Is.EqualTo("1"));
            Assert.That(delete.FromClause.Clause, Is.EqualTo("queue"));
            Assert.That(delete.OrderByClause.Clause, Is.EqualTo("added"));
        }
    }

    [Test]
    public void Call_ArgumentsByPositionAndByName_AreRead()
    {
        var call = ProcedureBreakdown.Parse("CALL sales.close_month(2026, month = 12)");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(call.IsCall, Is.True);
            Assert.That(call.ProcedureName.Clause, Is.EqualTo("sales.close_month"));
            Assert.That(call.PositionalParameters, Is.EqualTo(new[] { "2026" }));
            Assert.That(call.Parameters["month"], Is.EqualTo("12"));
            Assert.That(Written(call), Is.EqualTo("CALL sales.close_month(2026, month = 12)"));
        }
    }

    [TestCase("CALL refresh_stats", "CALL refresh_stats()")]
    [TestCase("CALL refresh_stats()", "CALL refresh_stats()")]
    [TestCase("CALL r = next_id('orders')", "CALL r = next_id('orders')")]
    [TestCase("CALL p(LIST(a, ','), (1 + 2))", "CALL p(LIST(a, ','), (1 + 2))")]
    public void Call_IsWrittenBack(string sql, string written)
    {
        Assert.That(Written(ProcedureBreakdown.Parse(sql)), Is.EqualTo(written));
    }

    [Test]
    public void Call_ReturnValue_IsTheVariable()
    {
        var call = ProcedureBreakdown.Parse("CALL r = next_id('orders')");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(call.ReturnStatusVariable, Is.EqualTo("r"));
            Assert.That(call.ProcedureName.Clause, Is.EqualTo("next_id"));
            Assert.That(call.PositionalParameters, Is.EqualTo(new[] { "'orders'" }));
        }
    }

    [Test]
    public void Exec_InTransactSql_IsReadAsSapAsesIs()
    {
        var call = ProcedureBreakdown.Parse("EXEC @status = dba.close_month 2026, @month = 12, @total = @t OUTPUT WITH RECOMPILE", SqlAnywhereSyntax.TransactSql);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(call.IsCall, Is.False);
            Assert.That(call.ReturnStatusVariable, Is.EqualTo("@status"));
            Assert.That(call.ProcedureName.Clause, Is.EqualTo("dba.close_month"));
            Assert.That(call.PositionalParameters, Is.EqualTo(new[] { "2026" }));
            Assert.That(call.Parameters["@month"], Is.EqualTo("12"));
            Assert.That(call.Parameters["@total"], Is.EqualTo("@t OUTPUT"));
            Assert.That(call.IsRecompiled, Is.True);
            Assert.That(Written(call), Does.StartWith("EXEC @status = dba.close_month\n"));
        }
    }

    [Test]
    public void ExecuteImmediate_IsNotACall()
    {
        Assert.That(ProcedureBreakdown.TryParse("EXECUTE IMMEDIATE 'SELECT 1'", out _, out _), Is.False);
    }

    [Test]
    public void Clone_CopiesTheirOwnClauses()
    {
        var update = UpdateBreakdown.Parse("UPDATE t SET a = 1 ORDER BY id");
        var clone = (UpdateBreakdown)update.Clone();
        clone.OrderByClause.Clause = "a";
        var insert = InsertBreakdown.Parse("INSERT INTO t ON EXISTING SKIP VALUES (1)");
        var insertClone = (InsertBreakdown)insert.Clone();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(update.OrderByClause.Clause, Is.EqualTo("id"));
            Assert.That(insertClone.OnExisting, Is.EqualTo("SKIP"));
            Assert.That(Written(insertClone), Is.EqualTo(Written(insert)));
        }
    }
}
