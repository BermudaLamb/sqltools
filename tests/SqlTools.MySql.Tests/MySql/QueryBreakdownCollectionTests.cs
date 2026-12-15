using SqlTools.Breakdowns.MySql;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;

namespace SqlTools.MySql.Tests;

/// <summary>
/// #178: splitting a MySQL script on semicolons and on the delimiter a DELIMITER line sets.
/// </summary>
[TestFixture]
public class QueryBreakdownCollectionTests
{
    private static readonly string Script = string.Join("\n",
        "SELECT 1;",
        "INSERT INTO t (a) VALUES ('x;y');",
        "# a comment; with a semicolon",
        "CREATE PROCEDURE p()",
        "BEGIN",
        "  SELECT 1;",
        "END;",
        "DELIMITER //",
        "CREATE TRIGGER tr BEFORE INSERT ON t FOR EACH ROW",
        "BEGIN",
        "  SET NEW.a = 1;",
        "END//",
        "DELIMITER ;",
        "CALL p()");

    private static string Lines(string sql) => sql.ReplaceLineEndings("\n");

    [Test]
    public void SplitStatements_SplitsOnSemicolonsAndTheDelimiter_NotInsideStringsCommentsOrBlocks()
    {
        var statements = QueryBreakdownCollection.SplitStatements(Script);

        Assert.That(statements, Is.EqualTo(new[]
        {
            "SELECT 1",
            "INSERT INTO t (a) VALUES ('x;y')",
            "# a comment; with a semicolon\nCREATE PROCEDURE p()\nBEGIN\n  SELECT 1;\nEND",
            "CREATE TRIGGER tr BEFORE INSERT ON t FOR EACH ROW\nBEGIN\n  SET NEW.a = 1;\nEND",
            "CALL p()",
        }));
    }

    [Test]
    public void ParseScript_BreaksDownEachStatement()
    {
        var collection = new QueryBreakdownCollection();

        collection.ParseScript(Script);

        Assert.Multiple(() =>
        {
            Assert.That(collection.Breakdowns.Select(breakdown => breakdown.GetType()), Is.EqualTo(new[]
            {
                typeof(QueryBreakdown),
                typeof(InsertBreakdown),
                typeof(RawSqlBreakdown),
                typeof(RawSqlBreakdown),
                typeof(ProcedureBreakdown),
            }));
            Assert.That(collection.QueryBreakdowns, Has.Count.EqualTo(1));
            Assert.That(collection.Breakdowns[4].RawSql, Is.EqualTo("CALL p()"));
        });
    }

    [Test]
    public void ParseScript_ReplacesWhatWasThere()
    {
        var collection = new QueryBreakdownCollection();
        collection.ParseScript("SELECT 1; SELECT 2;");

        collection.ParseScript("SELECT 3");

        Assert.That(collection.Breakdowns, Has.Count.EqualTo(1));
    }

    [Test]
    public void GetMySqlScript_WritesStatementsWithSemicolonsBetweenDelimiterLines()
    {
        var collection = new QueryBreakdownCollection();
        collection.ParseScript(Script);

        var script = Lines(collection.GetMySqlScript());

        Assert.Multiple(() =>
        {
            Assert.That(script, Is.EqualTo(string.Join("\n",
                "SELECT ",
                "     1;",
                "INSERT INTO ",
                "     t (a)",
                "     VALUES ('x;y');",
                "DELIMITER //",
                "# a comment; with a semicolon",
                "CREATE PROCEDURE p()",
                "BEGIN",
                "  SELECT 1;",
                "END//",
                "DELIMITER ;",
                "DELIMITER //",
                "CREATE TRIGGER tr BEFORE INSERT ON t FOR EACH ROW",
                "BEGIN",
                "  SET NEW.a = 1;",
                "END//",
                "DELIMITER ;",
                "CALL p();")));
            Assert.That(QueryBreakdownCollection.SplitStatements(script), Has.Count.EqualTo(5));
        });
    }

    [Test]
    public void GetMySqlScript_LeavesOutEmptyStatements_AndAClosingSemicolon()
    {
        var collection = new QueryBreakdownCollection(new ISqlBreakdown[]
        {
            new RawSqlBreakdown { RawSql = " " },
            new RawSqlBreakdown { RawSql = "SELECT 1;" },
        });

        Assert.That(collection.GetMySqlScript(), Is.EqualTo("SELECT 1;"));
    }

    [Test]
    public void SplitStatements_BeginAsATransaction_EndsAtItsSemicolon()
    {
        var statements = QueryBreakdownCollection.SplitStatements("START TRANSACTION; BEGIN; UPDATE t SET a = 1; BEGIN WORK; COMMIT;");

        Assert.That(statements, Is.EqualTo(new[] { "START TRANSACTION", "BEGIN", "UPDATE t SET a = 1", "BEGIN WORK", "COMMIT" }));
    }

    [Test]
    public void ParseScript_BeginAsATransaction_IsKeptAsText()
    {
        var collection = new QueryBreakdownCollection();

        collection.ParseScript("BEGIN; COMMIT;");

        Assert.Multiple(() =>
        {
            Assert.That(collection.Breakdowns[0], Is.InstanceOf<RawSqlBreakdown>());
            Assert.That(collection.Breakdowns[0].RawSql, Is.EqualTo("BEGIN"));
        });
    }

    [Test]
    public void SplitStatements_IfFunctionInACase_DoesNotHoldTheStatementOpen() =>
        Assert.That(QueryBreakdownCollection.SplitStatements("SELECT CASE WHEN a THEN IF(b, 1, 2) END FROM t; SELECT 2;"),
            Is.EqualTo(new[] { "SELECT CASE WHEN a THEN IF(b, 1, 2) END FROM t", "SELECT 2" }));

    [Test]
    public void SplitStatements_DollarDelimiter_EndsRightAfterEnd() =>
        Assert.That(QueryBreakdownCollection.SplitStatements("DELIMITER $$\nCREATE PROCEDURE p()\nBEGIN\n  SELECT 1;\nEND$$\nDELIMITER ;\nSELECT 2;"),
            Is.EqualTo(new[] { "CREATE PROCEDURE p()\nBEGIN\n  SELECT 1;\nEND", "SELECT 2" }));

    [Test]
    public void SplitStatements_DelimiterInAStringOrComment_DoesNotEndTheStatement() =>
        Assert.That(QueryBreakdownCollection.SplitStatements("delimiter //\nSELECT '//' /* // */ FROM t//\nDELIMITER ;"),
            Is.EqualTo(new[] { "SELECT '//' /* // */ FROM t" }));

    [Test]
    public void SplitStatements_DelimiterWithoutAValue_IsNotTheCommand() =>
        Assert.That(QueryBreakdownCollection.SplitStatements("DELIMITER\nSELECT 1;"), Is.EqualTo(new[] { "DELIMITER\nSELECT 1" }));

    [Test]
    public void SplitStatements_DelimiterAfterCode_IsNotTheCommand() =>
        Assert.That(QueryBreakdownCollection.SplitStatements("SELECT 1\nDELIMITER //"), Is.EqualTo(new[] { "SELECT 1\nDELIMITER //" }));

    [Test]
    public void SplitStatements_OnlyDelimitersAndComments_GivesNone() =>
        Assert.That(QueryBreakdownCollection.SplitStatements(" ; -- nothing\n ; "), Is.Empty);

    [Test]
    public void SplitStatements_Null_Throws() =>
        Assert.That(() => QueryBreakdownCollection.SplitStatements(null!), Throws.ArgumentNullException);
}
