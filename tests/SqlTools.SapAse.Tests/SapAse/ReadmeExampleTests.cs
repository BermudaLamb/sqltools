using SqlTools.Breakdowns.SapAse;
using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.SapAse.Tests.SapAse;

/// <summary>
/// #183: the examples in the package's README and in docs/SqlUtilities.SapAse.md do what they say.
/// </summary>
[TestFixture]
public class ReadmeExampleTests
{
    [Test]
    public void Query_Example_IsReadAsDocumented()
    {
        var query = QueryBreakdown.Parse(
            "SELECT TOP 10 c.name, ISNULL(o.total, 0) AS total FROM customers c, orders o "
            + "WHERE c.id *= o.customer_id AND c.region = @region ORDER BY c.name COMPUTE SUM(ISNULL(o.total, 0))");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.FetchClause.Clause, Is.EqualTo("10"));
            Assert.That(query.GetSql().TrimStart().ReplaceLineEndings("\n"), Does.StartWith("SELECT \n     TOP 10 c.name"));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("c.id *= o.customer_id AND c.region = @region"));
            Assert.That(query.Notes.Single(), Does.Contain("*="));
            Assert.That(query.ComputeClause.Clause, Is.EqualTo("COMPUTE SUM(ISNULL(o.total, 0))"));
        }
    }

    [Test]
    public void Refused_Example_SaysWhatToUseInstead()
    {
        QueryBreakdown.TryParse("WITH c AS (SELECT id FROM t) SELECT id FROM c", out _, out var error);

        Assert.That(error, Is.EqualTo("SAP ASE has no common table expressions (WITH ... AS): use a derived table or a #temp table instead."));
    }

    [Test]
    public void Docs_Examples_AreReadAsDocumented()
    {
        QueryBreakdown.TryParse("SELECT TRY_CONVERT(int, code) FROM t", out _, out var error);
        var update = UpdateBreakdown.Parse("UPDATE TOP 100 o SET o.status = 'late' FROM orders o, customers c WHERE c.id = o.customer_id");
        var call = ProcedureBreakdown.Parse("EXEC @status = sales..close_month 2026, @month = 12 WITH RECOMPILE");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(error, Is.EqualTo("SAP ASE has no TRY_CONVERT function, which is SQL Server's: use CONVERT instead."));
            Assert.That(update.TopRows, Is.EqualTo("100"));
            Assert.That(update.TableName.Clause, Is.EqualTo("o"));
            Assert.That(update.FromClause.Clause, Is.EqualTo("orders o, customers c"));
            Assert.That(call.ReturnStatusVariable, Is.EqualTo("@status"));
            Assert.That(call.PositionalParameters[0], Is.EqualTo("2026"));
            Assert.That(call.IsRecompiled, Is.True);
        }
    }

    [Test]
    public void Dml_Examples_AreReadAsDocumented()
    {
        var insert = InsertBreakdown.Parse("INSERT INTO #totals (region, total) EXEC sales_by_region @year = 2026");
        var delete = DeleteBreakdown.Parse("DELETE TOP 100 orders FROM orders, customers WHERE customers.id = orders.cid AND customers.closed = 1");
        var call = ProcedureBreakdown.Parse("EXEC @status = sales..close_month 2026, @month = 12, @total = @t OUTPUT");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(insert.SourceQuery.Clause, Is.EqualTo("EXEC sales_by_region @year = 2026"));
            Assert.That(delete.TopRows, Is.EqualTo("100"));
            Assert.That(delete.FromClause.Clause, Is.EqualTo("orders"));
            Assert.That(delete.FromTablesClause.Clause, Is.EqualTo("orders, customers"));
            Assert.That(call.ReturnStatusVariable, Is.EqualTo("@status"));
            Assert.That(call.PositionalParameters[0], Is.EqualTo("2026"));
            Assert.That(call.Parameters["@month"], Is.EqualTo("12"));
            Assert.That(call.Parameters["@total"], Is.EqualTo("@t OUTPUT"));
        }
    }

    [Test]
    public void Script_Example_IsSplitAsDocumented()
    {
        var script = new QueryBreakdownCollection();
        script.ParseScript("""
            SET ROWCOUNT 100
            BEGIN TRAN
            UPDATE orders SET flag = 1 WHERE placed < @cutoff
            IF @@error <> 0 ROLLBACK TRAN ELSE COMMIT TRAN
            go
            SELECT COUNT(*) FROM orders WHERE flag = 1
            go
            """);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(script.Breakdowns.Select(breakdown => breakdown.GetType().Name), Is.EqualTo(new[]
            {
                nameof(RawSqlBreakdown), nameof(TransactionBreakdown), nameof(UpdateBreakdown), nameof(RawSqlBreakdown), nameof(QueryBreakdown),
            }));
            Assert.That(script.Breakdowns[0].RawSql, Is.EqualTo("SET ROWCOUNT 100"));
            Assert.That(script.Breakdowns[3].RawSql, Is.EqualTo("IF @@error <> 0 ROLLBACK TRAN ELSE COMMIT TRAN"));
            Assert.That(script.GetAseScript().ReplaceLineEndings("\n").Split('\n').Count(line => line == "go"), Is.EqualTo(2));
        }
    }
}
