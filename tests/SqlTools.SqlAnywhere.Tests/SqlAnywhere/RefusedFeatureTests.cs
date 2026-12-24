using SqlTools.Breakdowns.SqlAnywhere;
using SqlTools.SqlBreakdown.Classes;
using SaCollection = SqlTools.Breakdowns.SqlAnywhere.QueryBreakdownCollection;

namespace SqlTools.SqlAnywhere.Tests.SqlAnywhere;

/// <summary>
/// #184: what SQL Anywhere doesn't have, or this package doesn't read, isn't read in either syntax, and the error says
/// what it is and what to use instead; in a script, such a statement is kept as its text.
/// </summary>
[TestFixture]
public class RefusedFeatureTests
{
    private static readonly SqlAnywhereSyntax[] Syntaxes = [SqlAnywhereSyntax.Watcom, SqlAnywhereSyntax.TransactSql];

    [TestCase("SELECT id FROM t ORDER BY id OFFSET 10 ROWS FETCH NEXT 5 ROWS ONLY", "no OFFSET ... FETCH")]
    [TestCase("SELECT id FROM t ORDER BY id OFFSET 10 ROWS", "no OFFSET ... FETCH")]
    [TestCase("SELECT id FROM t ORDER BY id FETCH FIRST 5 ROWS ONLY", "no OFFSET ... FETCH")]
    [TestCase("SELECT a.id FROM a, b WHERE a.id *= b.id", "LEFT OUTER JOIN")]
    [TestCase("SELECT a.id FROM a, b WHERE a.id =* b.id", "RIGHT OUTER JOIN")]
    [TestCase("SELECT TRY_CONVERT(int, code) FROM t", "TRY_CONVERT function, which is SQL Server's: use CAST or CONVERT")]
    [TestCase("SELECT IIF(a > 1, 'x', 'y') FROM t", "IIF function")]
    [TestCase("SELECT STRING_AGG(name, ',') FROM t", "use LIST")]
    [TestCase("SELECT GROUP_CONCAT(name) FROM t", "MySQL's")]
    [TestCase("SELECT id FROM t WHERE x IN (SELECT TRY_CONVERT(int, y) FROM u)", "TRY_CONVERT")]
    [TestCase("SELECT TOP 10 PERCENT id FROM t", "PERCENT")]
    [TestCase("SELECT TOP (5) id FROM t", "TOP (expression)")]
    [TestCase("SELECT TOP 5 WITH TIES id FROM t ORDER BY id", "WITH TIES")]
    [TestCase("SELECT TOP 5 id FROM t ORDER BY id LIMIT 5", "both TOP or FIRST and LIMIT")]
    [TestCase("SELECT id FROM t // a note", "//")]
    public void Query_WithWhatSqlAnywhereDoesNotHave_IsRefusedSayingSo(string sql, string note)
    {
        foreach (var syntax in Syntaxes)
        {
            var isRead = QueryBreakdown.TryParse(sql, syntax, out _, out var error);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(isRead, Is.False, syntax.ToString());
                Assert.That(error, Does.Contain(note), syntax.ToString());
                Assert.That(() => QueryBreakdown.Parse(sql, syntax), Throws.InstanceOf<FormatException>().With.Message.Contains(note), syntax.ToString());
            }
        }
    }

    [TestCase("SELECT TOP 5 START AT 0 id FROM t ORDER BY id", "START AT counts rows from 1")]
    public void Query_StartAtZero_IsRefusedSayingSo(string sql, string note)
    {
        Assert.That(() => QueryBreakdown.Parse(sql), Throws.InstanceOf<FormatException>().With.Message.Contains(note));
    }

    [TestCase("INSERT INTO t (a) OUTPUT inserted.a VALUES (1)", "OUTPUT clause")]
    [TestCase("INSERT INTO t (a, b) VALUES (1, 2), (3, 4)", "one row of VALUES")]
    [TestCase("INSERT INTO t (a) SELECT TRY_CONVERT(int, b) FROM u", "TRY_CONVERT")]
    public void Insert_WithWhatSqlAnywhereDoesNotHave_IsRefusedSayingSo(string sql, string note)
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
    public void Update_WithWhatSqlAnywhereDoesNotHave_IsRefusedSayingSo(string sql, string note)
    {
        var isRead = UpdateBreakdown.TryParse(sql, out _, out var error);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(isRead, Is.False);
            Assert.That(error, Does.Contain(note));
        }
    }

    [TestCase("DELETE FROM t OUTPUT deleted.id WHERE id = 2", "OUTPUT clause")]
    [TestCase("DELETE FROM t WHERE GROUP_CONCAT(x) = ''", "GROUP_CONCAT")]
    public void Delete_WithWhatSqlAnywhereDoesNotHave_IsRefusedSayingSo(string sql, string note)
    {
        var isRead = DeleteBreakdown.TryParse(sql, out _, out var error);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(isRead, Is.False);
            Assert.That(error, Does.Contain(note));
        }
    }

    [Test]
    public void Exec_InWatcomSql_IsRefusedSayingToUseCall()
    {
        var isRead = ProcedureBreakdown.TryParse("EXEC refresh_stats", out _, out var error);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(isRead, Is.False);
            Assert.That(error, Does.Contain("CALL").And.Contain("SqlAnywhereSyntax.TransactSql"));
        }
    }

    [Test]
    public void Call_WithAnotherDialectsFunction_IsRefusedSayingSo()
    {
        var isRead = ProcedureBreakdown.TryParse("CALL p(TRY_CONVERT(date, s))", out _, out var error);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(isRead, Is.False);
            Assert.That(error, Does.Contain("TRY_CONVERT"));
        }
    }

    [TestCase("SELECT id FROM t ORDER BY id OFFSET 10 ROWS FETCH NEXT 5 ROWS ONLY")]
    [TestCase("SELECT TOP (5) id FROM t")]
    [TestCase("MERGE INTO t USING s ON t.id = s.id WHEN MATCHED THEN UPDATE SET a = s.a WHEN NOT MATCHED THEN INSERT (id, a) VALUES (s.id, s.a)")]
    public void Script_StatementThatIsNotRead_IsKeptAsItsText(string statement)
    {
        foreach (var (syntax, between) in new[] { (SqlAnywhereSyntax.Watcom, ";\n"), (SqlAnywhereSyntax.TransactSql, "\n") })
        {
            var script = new SaCollection(syntax);
            script.ParseScript($"{statement}{between}SELECT 2\n");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(script.Breakdowns, Has.Count.EqualTo(2), syntax.ToString());
                Assert.That(script.Breakdowns[0], Is.InstanceOf<RawSqlBreakdown>(), syntax.ToString());
                Assert.That(script.Breakdowns[0].RawSql, Is.EqualTo(statement), syntax.ToString());
                Assert.That(script.Breakdowns[1], Is.InstanceOf<QueryBreakdown>(), syntax.ToString());
            }
        }
    }

    [TestCase("SELECT 'OFFSET 5 FETCH NEXT', [offset], \"iif\" FROM t -- TRY_CONVERT(, *=\n")]
    [TestCase("SELECT id FROM t /* TOP (5) // */")]
    [TestCase("SELECT ISNULL(x, 0) AS iif, 'http://x' AS link FROM t")]
    public void Query_WordsInStringsNamesAndComments_RefuseNothing(string sql)
    {
        foreach (var syntax in Syntaxes)
        {
            Assert.That(QueryBreakdown.TryParse(sql, syntax, out _, out var error), Is.True, $"{syntax}: {error}");
        }
    }
}
