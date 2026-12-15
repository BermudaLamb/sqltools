using SqlTools.Breakdowns.BigQuery;
using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.BigQuery.Tests;

/// <summary>
/// #181: BigQuery's INSERT, UPDATE, DELETE and CALL, read and written back.
/// </summary>
[TestFixture]
public class DmlBreakdownTests
{
    private static string Written(SqlBreakdownBase breakdown) => breakdown.GetSql(includeSetupFinish: false).ReplaceLineEndings("\n");

    [TestCase("INSERT INTO")]
    [TestCase("INSERT")]
    public void Insert_Rows_AreReadEach(string verb)
    {
        var insert = InsertBreakdown.Parse($"{verb} my-project.d.t (id, `values`) VALUES (1, 'a), (b'), (2, DEFAULT), (F(3, 4), [5, 6]);");

        Assert.Multiple(() =>
        {
            Assert.That(insert.TableName.Clause, Is.EqualTo("my-project.d.t"));
            Assert.That(insert.InsertIntoClause.Clause, Is.EqualTo("id, `values`"));
            Assert.That(insert.ValuesClause.Clause, Is.EqualTo("1, 'a), (b'"));
            Assert.That(insert.AdditionalRows, Is.EqualTo(new[] { "2, DEFAULT", "F(3, 4), [5, 6]" }));
            Assert.That(Written(insert), Is.EqualTo(
                "INSERT INTO \n     my-project.d.t (id, `values`)\nVALUES \n     (1, 'a), (b'),\n     (2, DEFAULT),\n     (F(3, 4), [5, 6])\n"));
        });
    }

    [TestCase("INSERT INTO d.t (a) SELECT a FROM s WHERE a > 1", "SELECT a FROM s WHERE a > 1")]
    [TestCase("INSERT d.t (a) WITH c AS (SELECT 1 AS a) SELECT a FROM c", "WITH c AS (SELECT 1 AS a) SELECT a FROM c")]
    [TestCase("INSERT d.t (a) (SELECT 1) UNION ALL (SELECT 2)", "(SELECT 1) UNION ALL (SELECT 2)")]
    public void Insert_Query_IsKeptAsWritten(string sql, string query)
    {
        var insert = InsertBreakdown.Parse(sql);

        Assert.Multiple(() =>
        {
            Assert.That(insert.InsertIntoClause.Clause, Is.EqualTo("a"));
            Assert.That(insert.SourceQuery.Clause, Is.EqualTo(query));
            Assert.That(Written(insert), Is.EqualTo($"INSERT INTO \n     d.t (a)\n{query}\n"));
        });
    }

    [Test]
    public void Insert_QueryInBracketsWithoutColumns_IsNotAColumnList()
    {
        var insert = InsertBreakdown.Parse("INSERT INTO d.t (SELECT 1)");

        Assert.Multiple(() =>
        {
            Assert.That(insert.InsertIntoClause.Clause, Is.Empty);
            Assert.That(insert.SourceQuery.Clause, Is.EqualTo("(SELECT 1)"));
        });
    }

    [Test]
    public void Insert_Comments_AreKept()
    {
        var insert = InsertBreakdown.Parse("-- load\nINSERT INTO d.t (a, -- key\n b) /* rows */ VALUES (1, 2), -- one\n (3, 4) # two");

        Assert.Multiple(() =>
        {
            Assert.That(insert.TableName.Comment, Is.EqualTo("-- load"));
            Assert.That(insert.InsertIntoClause.Comment, Is.EqualTo("-- key\n/* rows */"));
            Assert.That(insert.ValuesClause.Comment, Is.EqualTo("-- one\n# two"));
            Assert.That(Written(InsertBreakdown.Parse(Written(insert))), Is.EqualTo(Written(insert)));
        });
    }

    [TestCase("INSERT INTO t")]
    [TestCase("INSERT")]
    [TestCase("INSERT VALUES (1)")]
    [TestCase("INSERT INTO t (a)")]
    [TestCase("INSERT INTO t (a")]
    [TestCase("INSERT INTO t (a) DEFAULT")]
    [TestCase("INSERT INTO t (a) VALUES")]
    [TestCase("INSERT INTO t (a) VALUES (1")]
    [TestCase("INSERT INTO t (a) VALUES (1) (2)")]
    [TestCase("UPDATE t SET a = 1")]
    public void Insert_WhatItCannotRead_IsRefused(string sql) => Assert.That(InsertBreakdown.TryParse(sql, out _), Is.False);

    [Test]
    public void Insert_Clone_SharesNothing()
    {
        var insert = new InsertBreakdown("t", "a", "1") { AdditionalRows = ["2"] };

        var clone = (InsertBreakdown)insert.Clone();
        clone.AdditionalRows.Add("3");
        clone.ValuesClause.Clause = "9";

        Assert.That(Written(insert), Is.EqualTo("INSERT INTO \n     t (a)\nVALUES \n     (1),\n     (2)\n"));
    }

    [Test]
    public void Update_WithFrom_IsCutAtItsOwnKeywords()
    {
        const string sql = "UPDATE data-set.d.t AS t SET a = (SELECT MAX(x) FROM u WHERE y = 1), b = t.c IS DISTINCT FROM s.c FROM s WHERE t.id = s.id";

        var update = UpdateBreakdown.Parse(sql);

        Assert.Multiple(() =>
        {
            Assert.That(update.TableName.Clause, Is.EqualTo("data-set.d.t AS t"));
            Assert.That(update.SetClause.Clause, Is.EqualTo("a = (SELECT MAX(x) FROM u WHERE y = 1), b = t.c IS DISTINCT FROM s.c"));
            Assert.That(update.FromClause.Clause, Is.EqualTo("s"));
            Assert.That(update.WhereClause.Clause, Is.EqualTo("t.id = s.id"));
            Assert.That(Written(update).Replace("\n", "").Replace("     ", ""), Is.EqualTo(sql.Replace(" SET ", "SET ").Replace(" FROM s W", "FROM sW")));
        });
    }

    [TestCase("UPDATE t WHERE a = 1")]
    [TestCase("UPDATE SET a = 1")]
    [TestCase("DELETE FROM t")]
    public void Update_WhatItCannotRead_IsRefused(string sql) => Assert.That(UpdateBreakdown.TryParse(sql, out _), Is.False);

    [TestCase("DELETE FROM my-table t WHERE a IN (SELECT a FROM s WHERE b)", "my-table t", "a IN (SELECT a FROM s WHERE b)")]
    [TestCase("DELETE `p-1.d.t` WHERE TRUE;", "`p-1.d.t`", "TRUE")]
    public void Delete_WithOrWithoutFrom_IsWrittenWithIt(string sql, string table, string where)
    {
        var delete = DeleteBreakdown.Parse(sql);

        Assert.Multiple(() =>
        {
            Assert.That(delete.FromClause.Clause, Is.EqualTo(table));
            Assert.That(delete.WhereClause.Clause, Is.EqualTo(where));
            Assert.That(delete.FromClause.Comment, Is.Null);
            Assert.That(Written(delete), Is.EqualTo($"DELETE FROM \n     {table}\nWHERE \n     {where}\n"));
        });
    }

    [Test]
    public void Delete_Comments_AreKept()
        => Assert.That(
            DeleteBreakdown.Parse("-- old\nDELETE /* rows */ FROM t -- table\nWHERE a").FromClause.Comment,
            Is.EqualTo("-- old\n/* rows */\n-- table"));

    [TestCase("DELETE")]
    [TestCase("DELETE WHERE a = 1")]
    [TestCase("DELETE t FROM t WHERE a = 1")]
    public void Delete_WhatItCannotRead_IsRefused(string sql) => Assert.That(DeleteBreakdown.TryParse(sql, out _), Is.False);

    [Test]
    public void BuiltStatements_AreWritten()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Written(new UpdateBreakdown("t", "a = 1", "b = 2 # x")), Is.EqualTo("UPDATE \n     t\nSET \n     a = 1\nWHERE \n     # x\n     b = 2\n"));
            Assert.That(Written(new DeleteBreakdown("t", "b = 2")), Is.EqualTo("DELETE FROM \n     t\nWHERE \n     b = 2\n"));
        });
    }

    [Test]
    public void Call_Arguments_AreInOrder()
    {
        var call = ProcedureBreakdown.Parse("-- month end\nCALL `my-project.d`.close(DATE '2026-01-01', F(1, 2), [3, 4], 'a,b', total /* out */);");

        Assert.Multiple(() =>
        {
            Assert.That(call.ProcedureName.Clause, Is.EqualTo("`my-project.d`.close"));
            Assert.That(call.PositionalParameters, Is.EqualTo(new[] { "DATE '2026-01-01'", "F(1, 2)", "[3, 4]", "'a,b'", "total" }));
            Assert.That(Written(call), Is.EqualTo(
                "-- month end\n/* out */\nCALL `my-project.d`.close(DATE '2026-01-01', F(1, 2), [3, 4], 'a,b', total)"));
        });
    }

    [Test]
    public void Call_WithoutArguments_HasNone()
        => Assert.That(ProcedureBreakdown.Parse("CALL d.p()").PositionalParameters, Is.Empty);

    [Test]
    public void Call_Built_WritesItsArguments()
    {
        var call = new ProcedureBreakdown("d.p");
        call.PositionalParameters.Add("1");
        call.AddParameter("x", "2");

        Assert.That(Written(call), Is.EqualTo("CALL d.p(1, 2)"));
    }

    [TestCase("CALL d.p")]
    [TestCase("CALL (1)")]
    [TestCase("CALL d.p(1, )")]
    [TestCase("CALL d.p(1) x")]
    [TestCase("SELECT f(1)")]
    public void Call_WhatItCannotRead_IsRefused(string sql) => Assert.That(ProcedureBreakdown.TryParse(sql, out _), Is.False);
}
