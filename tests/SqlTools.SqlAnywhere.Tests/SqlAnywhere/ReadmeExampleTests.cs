using SqlTools.Breakdowns.SqlAnywhere;
using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.SqlAnywhere.Tests.SqlAnywhere;

/// <summary>
/// #184: the examples in the package's README and in docs/SqlUtilities.SqlAnywhere.md do what they say.
/// </summary>
[TestFixture]
public class ReadmeExampleTests
{
    [Test]
    public void Query_Example_IsReadAsDocumented()
    {
        var query = QueryBreakdown.Parse(
            "SELECT TOP 10 START AT 21 c.name, IFNULL(o.total, 0) AS total FROM customers c KEY JOIN orders o "
            + "WHERE c.region = :region ORDER BY c.name FOR READ ONLY");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.FetchClause.Clause, Is.EqualTo("10"));
            Assert.That(query.OffsetClause.Clause, Is.EqualTo("20"));
            Assert.That(query.GetSql().TrimStart().ReplaceLineEndings("\n"), Does.StartWith("SELECT \n     TOP 10 START AT 21 c.name"));
            Assert.That(query.FromClause.Clause, Is.EqualTo("customers c KEY JOIN orders o"));
            Assert.That(query.Parameters.Keys, Is.EqualTo(new[] { ":region" }));
            Assert.That(query.OptionsClause.Clause, Is.EqualTo("FOR READ ONLY"));
        }
    }

    [Test]
    public void TransactSql_Example_IsReadAsDocumented()
    {
        var query = QueryBreakdown.Parse("SELECT TOP 5 name FROM #recent WHERE added > @since ORDER BY added DESC", SqlAnywhereSyntax.TransactSql);

        Assert.That(query.Parameters.Keys, Is.EqualTo(new[] { "@since" }));
    }

    [Test]
    public void Refused_Examples_SayWhatToUseInstead()
    {
        QueryBreakdown.TryParse("SELECT TRY_CONVERT(int, code) FROM t", out _, out var function);
        QueryBreakdown.TryParse("SELECT id FROM t ORDER BY id OFFSET 10 ROWS FETCH NEXT 5 ROWS ONLY", out _, out var paging);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(function, Is.EqualTo("SQL Anywhere has no TRY_CONVERT function, which is SQL Server's: use CAST or CONVERT instead."));
            Assert.That(paging, Is.EqualTo("SQL Anywhere has no OFFSET ... FETCH: use TOP n START AT m, or LIMIT n OFFSET m."));
        }
    }

    [Test]
    public void Dml_Examples_AreReadAsDocumented()
    {
        var insert = InsertBreakdown.Parse("INSERT INTO prices (id, price) ON EXISTING UPDATE VALUES (1, 9.5)");
        var delete = DeleteBreakdown.Parse("DELETE TOP 100 FROM work WHERE done = 1 ORDER BY added");
        var call = ProcedureBreakdown.Parse("CALL sales.close_month(2026, month = 12)");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(insert.OnExisting, Is.EqualTo("UPDATE"));
            Assert.That(insert.ValuesClause.Clause, Is.EqualTo("1, 9.5"));
            Assert.That(delete.TopRows, Is.EqualTo("100"));
            Assert.That(delete.OrderByClause.Clause, Is.EqualTo("added"));
            Assert.That(call.ProcedureName.Clause, Is.EqualTo("sales.close_month"));
            Assert.That(call.PositionalParameters[0], Is.EqualTo("2026"));
            Assert.That(call.Parameters["month"], Is.EqualTo("12"));
        }
    }

    [Test]
    public void Docs_Examples_AreReadAsDocumented()
    {
        var update = UpdateBreakdown.Parse("UPDATE FIRST orders SET status = 'late' WHERE due < CURRENT DATE ORDER BY due");
        var call = ProcedureBreakdown.Parse("CALL r = next_id('orders')");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(update.TopRows, Is.EqualTo("1"));
            Assert.That(update.TableName.Clause, Is.EqualTo("orders"));
            Assert.That(update.GetSql(includeSetupFinish: false).TrimStart(), Does.StartWith("UPDATE TOP 1"));
            Assert.That(update.OrderByClause.Clause, Is.EqualTo("due"));
            Assert.That(call.ReturnStatusVariable, Is.EqualTo("r"));
            Assert.That(call.ProcedureName.Clause, Is.EqualTo("next_id"));
            Assert.That(call.PositionalParameters[0], Is.EqualTo("'orders'"));
        }
    }

    [Test]
    public void Script_Example_IsSplitAsDocumented()
    {
        var script = new QueryBreakdownCollection();
        script.ParseScript("""
            DECLARE cutoff DATE;
            SET cutoff = CURRENT DATE - 30;
            BEGIN TRANSACTION;
            UPDATE orders SET flag = 1 WHERE placed < cutoff;
            COMMIT;
            SELECT COUNT(*) FROM orders WHERE flag = 1;
            """);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(script.Breakdowns.Select(breakdown => breakdown.GetType().Name), Is.EqualTo(new[]
            {
                nameof(RawSqlBreakdown), nameof(RawSqlBreakdown), nameof(TransactionBreakdown), nameof(UpdateBreakdown),
                nameof(TransactionBreakdown), nameof(QueryBreakdown),
            }));
            Assert.That(script.Breakdowns[0].RawSql, Is.EqualTo("DECLARE cutoff DATE"));
            Assert.That(script.GetScript().ReplaceLineEndings("\n").Split('\n').Count(line => line.EndsWith(';')), Is.EqualTo(6));
        }
    }
}
