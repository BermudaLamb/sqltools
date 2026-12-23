using SqlTools.Breakdowns.SapAse;

namespace SqlTools.SapAse.Tests.SapAse;

/// <summary>
/// #183: SAP ASE's INSERT, UPDATE and DELETE, with T-SQL's FROM in UPDATE and DELETE and their TOP, and its EXEC.
/// </summary>
[TestFixture]
public class DmlBreakdownTests
{
    private static string Written(SqlTools.SqlBreakdown.Classes.SqlBreakdownBase breakdown)
        => breakdown.GetSql(includeSetupFinish: false).ReplaceLineEndings("\n");

    [Test]
    public void Insert_Values_IsOneRow()
    {
        var insert = InsertBreakdown.Parse("INSERT INTO orders (id, placed) VALUES (@id, GETDATE())");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(insert.TableName.Clause, Is.EqualTo("orders"));
            Assert.That(insert.InsertIntoClause.Clause, Is.EqualTo("id, placed"));
            Assert.That(insert.ValuesClause.Clause, Is.EqualTo("@id, GETDATE()"));
            Assert.That(Written(insert), Is.EqualTo("INSERT INTO \n     orders (id, placed)\nVALUES \n     (@id, GETDATE())\n"));
        }
    }

    [Test]
    public void Insert_WithoutInto_IsRead()
    {
        var insert = InsertBreakdown.Parse("INSERT #work VALUES (1, 'a')");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(insert.TableName.Clause, Is.EqualTo("#work"));
            Assert.That(insert.InsertIntoClause.Clause, Is.Empty);
            Assert.That(insert.ValuesClause.Clause, Is.EqualTo("1, 'a'"));
        }
    }

    [TestCase("INSERT INTO archive (id) SELECT id FROM orders WHERE placed < @cutoff", "SELECT id FROM orders WHERE placed < @cutoff")]
    [TestCase("INSERT INTO archive SELECT * FROM orders UNION ALL SELECT * FROM returns", "SELECT * FROM orders UNION ALL SELECT * FROM returns")]
    [TestCase("INSERT INTO #totals (region, total) EXEC sales_by_region @year = 2026", "EXEC sales_by_region @year = 2026")]
    public void Insert_FromAQueryOrAnExec_IsTheSource(string sql, string source)
    {
        var insert = InsertBreakdown.Parse(sql);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(insert.SourceQuery.Clause, Is.EqualTo(source));
            Assert.That(Written(insert), Does.EndWith($"{source}\n"));
        }
    }

    [Test]
    public void Insert_Comments_GoToTheirClauses()
    {
        var insert = InsertBreakdown.Parse("-- new order\nINSERT INTO orders (id) /* the key */ VALUES (1)");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(insert.TableName.Comment, Is.EqualTo("-- new order"));
            Assert.That(insert.InsertIntoClause.Comment, Is.EqualTo("/* the key */"));
        }
    }

    [Test]
    public void Update_WithFromAndTop_IsEachInItsPlace()
    {
        var update = UpdateBreakdown.Parse(
            "UPDATE TOP 100 o SET o.status = 'late' FROM orders o, customers c WHERE c.id = o.customer_id AND o.due < GETDATE()");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(update.TopRows, Is.EqualTo("100"));
            Assert.That(update.TableName.Clause, Is.EqualTo("o"));
            Assert.That(update.SetClause.Clause, Is.EqualTo("o.status = 'late'"));
            Assert.That(update.FromClause.Clause, Is.EqualTo("orders o, customers c"));
            Assert.That(update.WhereClause.Clause, Is.EqualTo("c.id = o.customer_id AND o.due < GETDATE()"));
            Assert.That(Written(update), Does.StartWith("UPDATE TOP 100 \n     o\nSET \n"));
        }
    }

    [Test]
    public void Update_SubqueryInSet_KeepsItsFromAndWhere()
    {
        var update = UpdateBreakdown.Parse("UPDATE t SET total = (SELECT SUM(x) FROM u WHERE u.id = t.id) WHERE t.kind = @kind");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(update.SetClause.Clause, Is.EqualTo("total = (SELECT SUM(x) FROM u WHERE u.id = t.id)"));
            Assert.That(update.FromClause.Clause, Is.Null.Or.Empty);
            Assert.That(update.WhereClause.Clause, Is.EqualTo("t.kind = @kind"));
        }
    }

    [TestCase("DELETE FROM orders WHERE id = @id", "orders", "", "id = @id")]
    [TestCase("DELETE orders WHERE id = @id", "orders", "", "id = @id")]
    [TestCase("DELETE orders FROM orders, customers WHERE customers.id = orders.cid AND customers.closed = 1", "orders", "orders, customers", "customers.id = orders.cid AND customers.closed = 1")]
    [TestCase("DELETE FROM #work", "#work", "", "")]
    public void Delete_Forms_AreEachRead(string sql, string table, string tables, string where)
    {
        var delete = DeleteBreakdown.Parse(sql);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(delete.FromClause.Clause, Is.EqualTo(table));
            Assert.That(delete.FromTablesClause.Clause ?? string.Empty, Is.EqualTo(tables));
            Assert.That(delete.WhereClause.Clause ?? string.Empty, Is.EqualTo(where));
        }
    }

    [Test]
    public void Delete_Top_IsWrittenBack()
    {
        var delete = DeleteBreakdown.Parse("DELETE TOP 10 FROM log WHERE logged < @cutoff");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(delete.TopRows, Is.EqualTo("10"));
            Assert.That(Written(delete), Is.EqualTo("DELETE TOP 10 FROM \n     log\nWHERE \n     logged < @cutoff\n"));
        }
    }

    [Test]
    public void Delete_Clone_HasItsOwnClauses()
    {
        var delete = DeleteBreakdown.Parse("DELETE t FROM t, u WHERE u.id = t.id");
        var clone = (DeleteBreakdown)delete.Clone();
        clone.FromTablesClause.Clause = "t";

        Assert.That(delete.FromTablesClause.Clause, Is.EqualTo("t, u"));
    }

    [Test]
    public void Exec_NamedAndPositionalArguments_AreEachKept()
    {
        var call = ProcedureBreakdown.Parse("EXEC @status = sales..close_month 2026, @month = 12, @total = @t OUTPUT WITH RECOMPILE");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(call.ReturnStatusVariable, Is.EqualTo("@status"));
            Assert.That(call.ProcedureName.Clause, Is.EqualTo("sales..close_month"));
            Assert.That(call.PositionalParameters, Is.EqualTo(new[] { "2026" }));
            Assert.That(call.Parameters, Is.EqualTo(new Dictionary<string, string> { ["@month"] = "12", ["@total"] = "@t OUTPUT" }));
            Assert.That(call.IsRecompiled, Is.True);
            Assert.That(Written(call), Is.EqualTo(
                "EXEC @status = sales..close_month\n     2026,\n     @month = 12,\n     @total = @t OUTPUT\nWITH RECOMPILE"));
        }
    }

    [TestCase("EXECUTE dbo.refresh", "dbo.refresh")]
    [TestCase("exec [my proc] 'a, b', (1)", "[my proc]")]
    public void Exec_Name_IsRead(string sql, string name)
    {
        Assert.That(ProcedureBreakdown.Parse(sql).ProcedureName.Clause, Is.EqualTo(name));
    }

    [Test]
    public void Exec_ArgumentWithAComma_IsOneArgument()
    {
        var call = ProcedureBreakdown.Parse("EXEC p 'a, b', CONVERT(varchar(10), @d, 101)");

        Assert.That(call.PositionalParameters, Is.EqualTo(new[] { "'a, b'", "CONVERT(varchar(10), @d, 101)" }));
    }

    [Test]
    public void Exec_OfAString_IsNotAProcedureCall()
    {
        Assert.That(ProcedureBreakdown.TryParse("EXEC ('SELECT 1')", out _, out _), Is.False);
    }

    [Test]
    public void Exec_CommentAbove_IsTheNamesComment()
    {
        var call = ProcedureBreakdown.Parse("-- nightly\nEXEC refresh_stats");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(call.ProcedureName.Comment, Is.EqualTo("-- nightly"));
            Assert.That(Written(call), Is.EqualTo("-- nightly\nEXEC refresh_stats"));
        }
    }
}
