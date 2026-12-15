using SqlTools.Breakdowns.MySql;

namespace SqlTools.MySql.Tests;

/// <summary>
/// #178: MySQL INSERT, UPDATE and DELETE breakdowns.
/// </summary>
[TestFixture]
public class DmlBreakdownTests
{
    private const string InsertFormat = "Could not parse INSERT statement. Expected format: INSERT [IGNORE] [INTO] table [(columns)] VALUES (values)[, (values)] [ON DUPLICATE KEY UPDATE ...]";
    private const string UpdateFormat = "Could not parse UPDATE statement. Expected format: UPDATE [IGNORE] table SET column = value [WHERE condition] [ORDER BY ...] [LIMIT n]";
    private const string DeleteFormat = "Could not parse DELETE statement. Expected format: DELETE [targets] FROM table [WHERE condition] [ORDER BY ...] [LIMIT n]";

    private static string Lines(string sql) => sql.ReplaceLineEndings("\n");

    [Test]
    public void Insert_Parse_ReadsEveryRow_AndKeepsBracketsAndCommasInValues()
    {
        var insert = InsertBreakdown.Parse(
            "INSERT INTO `orders` (id, note, made) VALUES (?, 'it''s, (fine)', NOW()), (@id, \"x\", NULL);");

        Assert.Multiple(() =>
        {
            Assert.That(insert.Modifiers, Is.Empty);
            Assert.That(insert.TableName.Clause, Is.EqualTo("`orders`"));
            Assert.That(insert.InsertIntoClause.Clause, Is.EqualTo("id, note, made"));
            Assert.That(insert.ValuesClause.Clause, Is.EqualTo("?, 'it''s, (fine)', NOW()"));
            Assert.That(insert.AdditionalRows, Is.EqualTo(new[] { "@id, \"x\", NULL" }));
            Assert.That(insert.IsUsingOnDuplicateKeyUpdate, Is.False);
            Assert.That(Lines(insert.GetSql(includeSetupFinish: false)),
                Is.EqualTo("INSERT INTO \n     `orders` (id, note, made)\n     VALUES (?, 'it''s, (fine)', NOW()), (@id, \"x\", NULL)\n"));
        });
    }

    [Test]
    public void Insert_Parse_IgnoreWithoutAColumnList()
    {
        var insert = InsertBreakdown.Parse("insert ignore into t values (1, 2)");

        Assert.Multiple(() =>
        {
            Assert.That(insert.Modifiers, Is.EqualTo("IGNORE"));
            Assert.That(insert.TableName.Clause, Is.EqualTo("t"));
            Assert.That(insert.InsertIntoClause.Clause, Is.Empty);
            Assert.That(insert.ValuesClause.Clause, Is.EqualTo("1, 2"));
            Assert.That(Lines(insert.GetSql(includeSetupFinish: false)), Is.EqualTo("INSERT IGNORE INTO \n     t\n     VALUES (1, 2)\n"));
        });
    }

    [Test]
    public void Insert_Parse_ModifiersWithoutInto_AndValue()
    {
        var insert = InsertBreakdown.Parse("INSERT LOW_PRIORITY IGNORE t VALUE (1)");

        Assert.Multiple(() =>
        {
            Assert.That(insert.Modifiers, Is.EqualTo("LOW_PRIORITY IGNORE"));
            Assert.That(insert.TableName.Clause, Is.EqualTo("t"));
            Assert.That(insert.ValuesClause.Clause, Is.EqualTo("1"));
        });
    }

    [Test]
    public void Insert_Parse_OnDuplicateKeyUpdate_IsKeptAsText()
    {
        var insert = InsertBreakdown.Parse("INSERT INTO t (id, n) VALUES (1, 1) ON DUPLICATE KEY UPDATE n = n + VALUES(n), m = 'x'");

        Assert.Multiple(() =>
        {
            Assert.That(insert.IsUsingOnDuplicateKeyUpdate, Is.True);
            Assert.That(insert.OnDuplicateKeyUpdateClause.Clause, Is.EqualTo("n = n + VALUES(n), m = 'x'"));
            Assert.That(Lines(insert.GetSql(includeSetupFinish: false)),
                Is.EqualTo("INSERT INTO \n     t (id, n)\n     VALUES (1, 1)\nON DUPLICATE KEY UPDATE \n     n = n + VALUES(n), m = 'x'\n"));
        });
    }

    [Test]
    public void Insert_BuiltInCode_WritesItsParts()
    {
        var insert = new InsertBreakdown("t", "", "1") { Modifiers = "IGNORE", AdditionalRows = ["2"] };
        insert.OnDuplicateKeyUpdateClause.Clause = "a = 1";

        Assert.That(Lines(insert.GetSql(includeSetupFinish: false)),
            Is.EqualTo("INSERT IGNORE INTO \n     t\n     VALUES (1), (2)\nON DUPLICATE KEY UPDATE \n     a = 1\n"));
    }

    [Test]
    public void Insert_NewBreakdown_HasNoModifiersOrRows()
    {
        var insert = new InsertBreakdown();

        Assert.Multiple(() =>
        {
            Assert.That(insert.Modifiers, Is.Empty);
            Assert.That(insert.AdditionalRows, Is.Empty);
            Assert.That(insert.IsUsingOnDuplicateKeyUpdate, Is.False);
        });
    }

    [TestCase("INSERT INTO t SELECT * FROM s")]
    [TestCase("INSERT INTO t (a) SELECT 1")]
    [TestCase("INSERT INTO (a) VALUES (1)")]
    [TestCase("INSERT INTO t (a VALUES (1)")]
    [TestCase("INSERT INTO t (a) VALUES")]
    [TestCase("INSERT INTO t (a) VALUES (1")]
    [TestCase("INSERT INTO t (a) VALUES (1) ON")]
    [TestCase("INSERT INTO t (a) VALUES (1) RETURNING a")]
    [TestCase("INSERT INTO t (a) VALUES (1) ON DUPLICATE KEY UPDATE")]
    public void Insert_TryParse_NotAnInsertItReads_Fails(string sql)
    {
        var parsed = InsertBreakdown.TryParse(sql, out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(error, Is.EqualTo(InsertFormat));
        });
    }

    [Test]
    public void Insert_TryParse_NotAnInsert_SaysWhatItMustStartWith()
    {
        var parsed = InsertBreakdown.TryParse("REPLACE INTO t VALUES (1)", out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(error, Is.EqualTo("SQL statement must start with INSERT."));
        });
    }

    [Test]
    public void Update_Parse_ReadsModifiersOrderByAndLimit_NotKeywordsInStringsOrSubqueries()
    {
        var update = UpdateBreakdown.Parse(
            "UPDATE LOW_PRIORITY IGNORE `orders` SET note = 'SET; WHERE', total = total * 1.1 "
            + "WHERE id IN (SELECT id FROM late WHERE days > 3) ORDER BY created DESC LIMIT 10;");

        Assert.Multiple(() =>
        {
            Assert.That(update.Modifiers, Is.EqualTo("LOW_PRIORITY IGNORE"));
            Assert.That(update.TableName.Clause, Is.EqualTo("`orders`"));
            Assert.That(update.SetClause.Clause, Is.EqualTo("note = 'SET; WHERE', total = total * 1.1"));
            Assert.That(update.WhereClause.Clause, Is.EqualTo("id IN (SELECT id FROM late WHERE days > 3)"));
            Assert.That(update.OrderByClause.Clause, Is.EqualTo("created DESC"));
            Assert.That(update.LimitClause.Clause, Is.EqualTo("10"));
            Assert.That(update.IsUsingFromClause, Is.False);
            Assert.That(Lines(update.GetSql(includeSetupFinish: false)), Is.EqualTo(
                "UPDATE LOW_PRIORITY IGNORE \n     `orders`\nSET \n     note = 'SET; WHERE', total = total * 1.1\n"
                + "WHERE \n     id IN (SELECT id FROM late WHERE days > 3)\nORDER BY \n     created DESC\nLIMIT 10\n"));
        });
    }

    [Test]
    public void Update_Parse_MultipleTables_AreKeptWhole()
    {
        var update = UpdateBreakdown.Parse("UPDATE items i JOIN orders o ON o.id = i.order_id SET i.done = 1 WHERE o.closed = 1");

        Assert.Multiple(() =>
        {
            Assert.That(update.Modifiers, Is.Empty);
            Assert.That(update.TableName.Clause, Is.EqualTo("items i JOIN orders o ON o.id = i.order_id"));
            Assert.That(update.SetClause.Clause, Is.EqualTo("i.done = 1"));
            Assert.That(update.WhereClause.Clause, Is.EqualTo("o.closed = 1"));
            Assert.That(update.OrderByClause.Clause, Is.Empty);
            Assert.That(update.LimitClause.Clause, Is.Empty);
        });
    }

    [Test]
    public void Update_Parse_LimitWithoutWhere()
    {
        var update = UpdateBreakdown.Parse("UPDATE t SET a = 1 LIMIT 5");

        Assert.Multiple(() =>
        {
            Assert.That(update.SetClause.Clause, Is.EqualTo("a = 1"));
            Assert.That(update.WhereClause.Clause, Is.Empty);
            Assert.That(update.LimitClause.Clause, Is.EqualTo("5"));
            Assert.That(Lines(update.GetSql(includeSetupFinish: false)), Is.EqualTo("UPDATE \n     t\nSET \n     a = 1\nLIMIT 5\n"));
        });
    }

    [Test]
    public void Update_BuiltInCode_WritesNoModifiers() =>
        Assert.That(Lines(new UpdateBreakdown("t", "a = 1", "b = 2").GetSql(includeSetupFinish: false)),
            Is.EqualTo("UPDATE \n     t\nSET \n     a = 1\nWHERE \n     b = 2\n"));

    [TestCase("UPDATE t")]
    [TestCase("UPDATE SET a = 1")]
    [TestCase("UPDATE t SET")]
    [TestCase("UPDATE t SET WHERE a = 1")]
    public void Update_TryParse_NotAnUpdateItReads_Fails(string sql)
    {
        var parsed = UpdateBreakdown.TryParse(sql, out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(error, Is.EqualTo(UpdateFormat));
        });
    }

    [Test]
    public void Delete_Parse_ReadsModifiersOrderByAndLimit()
    {
        var delete = DeleteBreakdown.Parse("DELETE LOW_PRIORITY QUICK FROM logs WHERE created < NOW() - INTERVAL 30 DAY ORDER BY created LIMIT 1000");

        Assert.Multiple(() =>
        {
            Assert.That(delete.DeleteClause.Clause, Is.EqualTo("LOW_PRIORITY QUICK"));
            Assert.That(delete.FromClause.Clause, Is.EqualTo("logs"));
            Assert.That(delete.WhereClause.Clause, Is.EqualTo("created < NOW() - INTERVAL 30 DAY"));
            Assert.That(delete.OrderByClause.Clause, Is.EqualTo("created"));
            Assert.That(delete.LimitClause.Clause, Is.EqualTo("1000"));
            Assert.That(Lines(delete.GetSql(includeSetupFinish: false)), Is.EqualTo(
                "DELETE \n     LOW_PRIORITY QUICK\nFROM \n     logs\nWHERE \n     created < NOW() - INTERVAL 30 DAY\nORDER BY \n     created\nLIMIT 1000\n"));
        });
    }

    [Test]
    public void Delete_Parse_MultipleTables_KeepsTheTargets()
    {
        var delete = DeleteBreakdown.Parse("DELETE t1, t2 FROM t1 INNER JOIN t2 ON t1.id = t2.id WHERE t1.id = ?");

        Assert.Multiple(() =>
        {
            Assert.That(delete.DeleteClause.Clause, Is.EqualTo("t1, t2"));
            Assert.That(delete.FromClause.Clause, Is.EqualTo("t1 INNER JOIN t2 ON t1.id = t2.id"));
            Assert.That(delete.WhereClause.Clause, Is.EqualTo("t1.id = ?"));
        });
    }

    [Test]
    public void Delete_Parse_FromATableAlone() =>
        Assert.That(Lines(DeleteBreakdown.Parse("DELETE FROM t").GetSql(includeSetupFinish: false)), Is.EqualTo("DELETE \nFROM \n     t\n"));

    [Test]
    public void Delete_BuiltInCode_WritesTheLimit()
    {
        var delete = new DeleteBreakdown("t", "");
        delete.LimitClause.Clause = "1";

        Assert.That(Lines(delete.GetSql(includeSetupFinish: false)), Is.EqualTo("DELETE \nFROM \n     t\nLIMIT 1\n"));
    }

    [TestCase("DELETE t")]
    [TestCase("DELETE FROM WHERE a = 1")]
    public void Delete_TryParse_NotADeleteItReads_Fails(string sql)
    {
        var parsed = DeleteBreakdown.TryParse(sql, out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(error, Is.EqualTo(DeleteFormat));
        });
    }

    [Test]
    public void Parse_Comments_FollowMySqlsRules()
    {
        // a--1 is a minus minus 1, not a comment.
        var update = UpdateBreakdown.Parse("UPDATE t SET a = a--1 # up\nWHERE b = 2 -- two");
        var insert = InsertBreakdown.Parse("INSERT INTO t VALUES (1 # one\n), (2 # two\n)");

        Assert.Multiple(() =>
        {
            Assert.That(update.SetClause.Clause, Is.EqualTo("a = a--1"));
            Assert.That(update.SetClause.Comment, Is.EqualTo("# up"));
            Assert.That(update.WhereClause.Clause, Is.EqualTo("b = 2"));
            Assert.That(update.WhereClause.Comment, Is.EqualTo("-- two"));
            Assert.That(insert.ValuesClause.Clause, Is.EqualTo("1"));
            Assert.That(insert.AdditionalRows, Is.EqualTo(new[] { "2" }));
        });
    }

    [Test]
    public void NewBreakdowns_HaveEmptyOrderByAndLimit()
    {
        var update = new UpdateBreakdown();
        var delete = new DeleteBreakdown();

        Assert.Multiple(() =>
        {
            Assert.That(update.Modifiers, Is.Empty);
            Assert.That(update.OrderByClause.Clause, Is.Null.Or.Empty);
            Assert.That(delete.LimitClause.Clause, Is.Null.Or.Empty);
        });
    }
}
