using SqlTools.Breakdowns.SapAse;
using SqlTools.SqlBreakdown.Classes;
using AseCollection = SqlTools.Breakdowns.SapAse.QueryBreakdownCollection;

namespace SqlTools.SapAse.Tests.SapAse;

/// <summary>
/// #183: what SQL Server has and SAP ASE doesn't isn't read, and the error says what it is and what to use instead;
/// in a script, such a statement is kept as its text.
/// </summary>
[TestFixture]
public class RefusedFeatureTests
{
    [TestCase("WITH c AS (SELECT id FROM t) SELECT id FROM c", "common table expressions")]
    [TestCase("SELECT id FROM t ORDER BY id OFFSET 10 ROWS FETCH NEXT 5 ROWS ONLY", "no OFFSET ... FETCH")]
    [TestCase("SELECT id FROM t ORDER BY id OFFSET 10 ROWS", "16.0 SP03")]
    [TestCase("SELECT id FROM t ORDER BY id FETCH FIRST 5 ROWS ONLY", "no OFFSET ... FETCH")]
    [TestCase("SELECT id FROM t ORDER BY id LIMIT 5", "no LIMIT clause")]
    [TestCase("SELECT c.id, o.total FROM customers c CROSS APPLY (SELECT TOP 1 total FROM orders o WHERE o.cid = c.id) o", "CROSS APPLY or OUTER APPLY")]
    [TestCase("SELECT c.id FROM customers c OUTER APPLY (SELECT 1 AS x) o", "CROSS APPLY or OUTER APPLY")]
    [TestCase("SELECT * FROM a FULL OUTER JOIN b ON b.id = a.id", "FULL OUTER JOIN")]
    [TestCase("SELECT * FROM a FULL JOIN b ON b.id = a.id", "FULL OUTER JOIN")]
    [TestCase("SELECT * FROM a CROSS JOIN b", "CROSS JOIN")]
    [TestCase("SELECT id FROM a INTERSECT SELECT id FROM b", "INTERSECT")]
    [TestCase("SELECT id FROM a EXCEPT SELECT id FROM b", "EXCEPT")]
    [TestCase("SELECT id, ROW_NUMBER() OVER (ORDER BY id) AS n FROM t", "window functions")]
    [TestCase("SELECT region, SUM(amount) OVER (PARTITION BY region) FROM sales", "window functions")]
    [TestCase("SELECT TRY_CONVERT(int, code) FROM t", "TRY_CONVERT function, which is SQL Server's: use CONVERT")]
    [TestCase("SELECT TRY_CAST(code AS int) FROM t", "TRY_CAST")]
    [TestCase("SELECT IIF(a > 1, 'x', 'y') FROM t", "IIF function")]
    [TestCase("SELECT STRING_AGG(name, ',') FROM t", "STRING_AGG function")]
    [TestCase("SELECT FORMAT(GETDATE(), 'yyyy') FROM t", "FORMAT function")]
    [TestCase("SELECT id FROM t WHERE x IN (SELECT TRY_CONVERT(int, y) FROM u)", "TRY_CONVERT")]
    [TestCase("SELECT id FROM t WITH (NOLOCK)", "table hints")]
    [TestCase("SELECT id FROM t OPTION (MAXDOP 1)", "OPTION (...) query hints")]
    [TestCase("SELECT TOP 10 PERCENT id FROM t", "PERCENT")]
    [TestCase("SELECT TOP (5) id FROM t", "TOP (expression)")]
    [TestCase("SELECT TOP 5 WITH TIES id FROM t ORDER BY id", "WITH TIES")]
    public void Query_WithWhatOnlySqlServerHas_IsRefusedSayingSo(string sql, string note)
    {
        var isRead = QueryBreakdown.TryParse(sql, out _, out var error);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(isRead, Is.False);
            Assert.That(error, Does.Contain(note));
            Assert.That(() => QueryBreakdown.Parse(sql), Throws.InstanceOf<FormatException>().With.Message.Contains(note));
        }
    }

    [TestCase("INSERT INTO t (a) OUTPUT inserted.a VALUES (1)", "OUTPUT clause")]
    [TestCase("INSERT INTO t (a, b) VALUES (1, 2), (3, 4)", "one row of VALUES")]
    [TestCase("INSERT INTO t (a) SELECT TRY_CONVERT(int, b) FROM u", "TRY_CONVERT")]
    public void Insert_WithWhatOnlySqlServerHas_IsRefusedSayingSo(string sql, string note)
    {
        var isRead = InsertBreakdown.TryParse(sql, out _, out var error);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(isRead, Is.False);
            Assert.That(error, Does.Contain(note));
        }
    }

    [TestCase("UPDATE t SET a = 1 OUTPUT deleted.a WHERE id = 2", "OUTPUT clause")]
    [TestCase("UPDATE t SET a = IIF(b > 1, 1, 0)", "IIF")]
    public void Update_WithWhatOnlySqlServerHas_IsRefusedSayingSo(string sql, string note)
    {
        var isRead = UpdateBreakdown.TryParse(sql, out _, out var error);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(isRead, Is.False);
            Assert.That(error, Does.Contain(note));
        }
    }

    [TestCase("DELETE FROM t OUTPUT deleted.id WHERE id = 2", "OUTPUT clause")]
    [TestCase("DELETE t FROM t CROSS APPLY (SELECT 1 AS x) a", "APPLY")]
    public void Delete_WithWhatOnlySqlServerHas_IsRefusedSayingSo(string sql, string note)
    {
        var isRead = DeleteBreakdown.TryParse(sql, out _, out var error);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(isRead, Is.False);
            Assert.That(error, Does.Contain(note));
        }
    }

    [Test]
    public void Exec_WithASqlServerFunction_IsRefusedSayingSo()
    {
        var isRead = ProcedureBreakdown.TryParse("EXEC p @d = TRY_CONVERT(date, @s)", out _, out var error);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(isRead, Is.False);
            Assert.That(error, Does.Contain("TRY_CONVERT"));
        }
    }

    [TestCase("WITH c AS (SELECT id FROM t) SELECT id FROM c")]
    [TestCase("SELECT id FROM t ORDER BY id OFFSET 10 ROWS FETCH NEXT 5 ROWS ONLY")]
    [TestCase("MERGE INTO t USING s ON t.id = s.id WHEN MATCHED THEN UPDATE SET a = s.a WHEN NOT MATCHED THEN INSERT (id, a) VALUES (s.id, s.a)")]
    public void Script_StatementThatIsNotRead_IsKeptAsItsText(string statement)
    {
        var script = new AseCollection();
        script.ParseScript($"{statement}\nSELECT 2\n");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(script.Breakdowns, Has.Count.EqualTo(2));
            Assert.That(script.Breakdowns[0], Is.InstanceOf<RawSqlBreakdown>());
            Assert.That(script.Breakdowns[0].RawSql, Is.EqualTo(statement));
            Assert.That(script.Breakdowns[1], Is.InstanceOf<QueryBreakdown>());
        }
    }

    [TestCase("SELECT 'WITH c AS (x)', [OFFSET], \"limit\" FROM t -- CROSS APPLY, TRY_CONVERT(\n")]
    [TestCase("SELECT id FROM t /* OVER (PARTITION BY x) */")]
    [TestCase("SELECT ISNULL(x, 0) AS iif FROM t")]
    public void Query_WordsInStringsNamesAndComments_RefuseNothing(string sql)
    {
        Assert.That(QueryBreakdown.TryParse(sql, out _, out var error), Is.True, error);
    }
}
