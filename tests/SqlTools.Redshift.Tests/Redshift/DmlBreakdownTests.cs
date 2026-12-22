using SqlTools.Breakdowns.Redshift;
using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.Redshift.Tests.Redshift;

/// <summary>
/// #182: Redshift's INSERT, UPDATE, DELETE and CALL, read and written back, and the RETURNING and ON CONFLICT that
/// Redshift doesn't have.
/// </summary>
[TestFixture]
public class DmlBreakdownTests
{
    private static string Written(SqlBreakdownBase breakdown) => breakdown.GetSql(includeSetupFinish: false).ReplaceLineEndings("\n");

    [Test]
    public void Insert_Rows_AreReadEach()
    {
        var insert = InsertBreakdown.Parse("INSERT INTO sales.orders (id, \"note\") VALUES (1, 'a), (b'), (2, DEFAULT), ($1, JSON_PARSE('[1, 2]'));");

        Assert.Multiple(() =>
        {
            Assert.That(insert.TableName.Clause, Is.EqualTo("sales.orders"));
            Assert.That(insert.InsertIntoClause.Clause, Is.EqualTo("id, \"note\""));
            Assert.That(insert.ValuesClause.Clause, Is.EqualTo("1, 'a), (b'"));
            Assert.That(insert.AdditionalRows, Is.EqualTo(new[] { "2, DEFAULT", "$1, JSON_PARSE('[1, 2]')" }));
            Assert.That(Written(insert), Is.EqualTo(
                "INSERT INTO \n     sales.orders (id, \"note\")\nVALUES \n     (1, 'a), (b'),\n     (2, DEFAULT),\n     ($1, JSON_PARSE('[1, 2]'))\n"));
        });
    }

    [TestCase("INSERT INTO t (a) SELECT a FROM s WHERE a > 1", "SELECT a FROM s WHERE a > 1")]
    [TestCase("INSERT INTO t (a) WITH c AS (SELECT 1 AS a) SELECT a FROM c", "WITH c AS (SELECT 1 AS a) SELECT a FROM c")]
    [TestCase("INSERT INTO t (a) (SELECT 1) UNION ALL (SELECT 2)", "(SELECT 1) UNION ALL (SELECT 2)")]
    public void Insert_Query_IsKeptAsWritten(string sql, string query)
    {
        var insert = InsertBreakdown.Parse(sql);

        Assert.Multiple(() =>
        {
            Assert.That(insert.InsertIntoClause.Clause, Is.EqualTo("a"));
            Assert.That(insert.SourceQuery.Clause, Is.EqualTo(query));
            Assert.That(Written(insert), Is.EqualTo($"INSERT INTO \n     t (a)\n{query}\n"));
        });
    }

    [Test]
    public void Insert_DefaultValues_IsWrittenBack()
    {
        var insert = InsertBreakdown.Parse("INSERT INTO audit DEFAULT VALUES");

        Assert.Multiple(() =>
        {
            Assert.That(insert.IsDefaultValues, Is.True);
            Assert.That(Written(insert), Is.EqualTo("INSERT INTO \n     audit\nDEFAULT VALUES\n"));
        });
    }

    [Test]
    public void Insert_Comments_AreKept()
    {
        var insert = InsertBreakdown.Parse("-- load\nINSERT INTO t /* cols */ (a) VALUES (1) -- one");

        Assert.Multiple(() =>
        {
            Assert.That(insert.TableName.Comment, Is.EqualTo("-- load"));
            Assert.That(insert.InsertIntoClause.Comment, Is.EqualTo("/* cols */"));
            Assert.That(insert.ValuesClause.Comment, Is.EqualTo("-- one"));
        });
    }

    [Test]
    public void Update_Clauses_AreEachInTheirPlace()
    {
        var update = UpdateBreakdown.Parse("UPDATE sales AS s SET amount = n.amount, note = 'it''s' FROM new_sales n WHERE s.id = n.id");

        Assert.Multiple(() =>
        {
            Assert.That(update.TableName.Clause, Is.EqualTo("sales AS s"));
            Assert.That(update.SetClause.Clause, Is.EqualTo("amount = n.amount, note = 'it''s'"));
            Assert.That(update.FromClause.Clause, Is.EqualTo("new_sales n"));
            Assert.That(update.WhereClause.Clause, Is.EqualTo("s.id = n.id"));
            Assert.That(Written(update), Is.EqualTo(
                "UPDATE \n     sales AS s\nSET \n     amount = n.amount, note = 'it''s'\nFROM \n     new_sales n\nWHERE \n     s.id = n.id\n"));
        });
    }

    [Test]
    public void Update_WithoutWhere_IsEveryRow()
    {
        var update = UpdateBreakdown.Parse("UPDATE t SET a = (SELECT MAX(b) FROM u WHERE u.id = 1)");

        Assert.Multiple(() =>
        {
            Assert.That(update.SetClause.Clause, Is.EqualTo("a = (SELECT MAX(b) FROM u WHERE u.id = 1)"));
            Assert.That(update.WhereClause.Clause, Is.Empty);
        });
    }

    [TestCase("DELETE FROM events USING old_users u WHERE events.user_id = u.id", "events", "old_users u")]
    [TestCase("DELETE events WHERE id = $1", "events", "")]
    public void Delete_Clauses_AreEachInTheirPlace(string sql, string table, string usingTables)
    {
        var delete = DeleteBreakdown.Parse(sql);

        Assert.Multiple(() =>
        {
            Assert.That(delete.FromClause.Clause, Is.EqualTo(table));
            Assert.That(delete.UsingClause.Clause, Is.EqualTo(usingTables));
            Assert.That(delete.WhereClause.Clause, Is.Not.Empty);
            Assert.That(Written(delete), Does.StartWith("DELETE FROM \n     events\n"));
        });
    }

    [Test]
    public void Delete_WithoutWhere_IsEveryRow()
    {
        var delete = DeleteBreakdown.Parse("DELETE FROM staging");

        Assert.That(Written(delete), Is.EqualTo("DELETE FROM \n     staging\n"));
    }

    [TestCase("INSERT INTO t (a) VALUES (1) RETURNING a", "RETURNING")]
    [TestCase("UPDATE t SET a = 1 WHERE b = 2 RETURNING *", "RETURNING")]
    [TestCase("DELETE FROM t WHERE a = 1 RETURNING a", "RETURNING")]
    [TestCase("INSERT INTO t (a) VALUES (1) ON CONFLICT (a) DO NOTHING", "ON CONFLICT")]
    [TestCase("INSERT INTO t (a) VALUES (1) ON CONFLICT (a) DO UPDATE SET a = 2", "ON CONFLICT")]
    public void TryParse_WhatRedshiftDoesNotHave_IsRefusedSayingSo(string sql, string clause)
    {
        string error;
        var isParsed = sql.Split(' ')[0] switch
        {
            "INSERT" => InsertBreakdown.TryParse(sql, out _, out error),
            "UPDATE" => UpdateBreakdown.TryParse(sql, out _, out error),
            _ => DeleteBreakdown.TryParse(sql, out _, out error),
        };

        Assert.Multiple(() =>
        {
            Assert.That(isParsed, Is.False);
            Assert.That(error, Does.Contain($"Redshift has no {clause}"));
            Assert.That(StatementBreakdown.Parse(sql), Is.InstanceOf<RawSqlBreakdown>());
            Assert.That(() => InsertBreakdown.Parse("INSERT INTO t (a) VALUES (1) RETURNING a"),
                Throws.InstanceOf<FormatException>().With.Message.Contains("RETURNING"));
        });
    }

    [Test]
    public void Returning_InAStringOrASubquery_IsNotRefused()
    {
        Assert.Multiple(() =>
        {
            Assert.That(InsertBreakdown.TryParse("INSERT INTO t (a) VALUES ('RETURNING a')", out _), Is.True);
            Assert.That(UpdateBreakdown.TryParse("UPDATE t SET \"returning\" = 1", out _), Is.True);
        });
    }

    [Test]
    public void Call_Arguments_AreByPosition()
    {
        var call = ProcedureBreakdown.Parse("-- nightly\nCALL etl.load_day('2026-12-01', $1, NULL)");

        Assert.Multiple(() =>
        {
            Assert.That(call.ProcedureName.Clause, Is.EqualTo("etl.load_day"));
            Assert.That(call.ProcedureName.Comment, Is.EqualTo("-- nightly"));
            Assert.That(call.PositionalParameters, Is.EqualTo(new[] { "'2026-12-01'", "$1", "NULL" }));
            Assert.That(Written(call), Is.EqualTo("-- nightly\nCALL etl.load_day('2026-12-01', $1, NULL)"));
        });
    }

    [Test]
    public void Parse_SetupAndFinish_AreKept()
    {
        var update = UpdateBreakdown.Parse("SET search_path TO etl; UPDATE t SET a = 1; DROP TABLE tmp");

        Assert.Multiple(() =>
        {
            Assert.That(update.SetupClauses, Is.EqualTo(new[] { "SET search_path TO etl;" }));
            Assert.That(update.FinishClauses, Is.EqualTo(new[] { "DROP TABLE tmp" }));
            Assert.That(update.SetClause.Clause, Is.EqualTo("a = 1"));
        });
    }

    [Test]
    public void Clone_Statements_AreDeepCopies()
    {
        var update = UpdateBreakdown.Parse("UPDATE t SET a = 1 WHERE b = 2");
        var delete = DeleteBreakdown.Parse("DELETE FROM t USING u WHERE t.id = u.id");
        var call = ProcedureBreakdown.Parse("CALL p(1)");

        var updateClone = (UpdateBreakdown)update.Clone();
        var deleteClone = (DeleteBreakdown)delete.Clone();
        var callClone = (ProcedureBreakdown)call.Clone();
        updateClone.SetClause.Clause = "a = 2";
        deleteClone.UsingClause.Clause = "v";
        callClone.PositionalParameters.Add("2");

        Assert.Multiple(() =>
        {
            Assert.That(update.SetClause.Clause, Is.EqualTo("a = 1"));
            Assert.That(delete.UsingClause.Clause, Is.EqualTo("u"));
            Assert.That(call.PositionalParameters, Has.Count.EqualTo(1));
        });
    }
}
