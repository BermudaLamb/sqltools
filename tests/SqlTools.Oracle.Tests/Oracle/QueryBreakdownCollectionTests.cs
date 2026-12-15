using SqlTools.Breakdowns.Oracle;
using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.Oracle.Tests;

/// <summary>
/// #170: splitting an Oracle script on semicolons and SQL*Plus's / lines.
/// </summary>
[TestFixture]
public class QueryBreakdownCollectionTests
{
    private static readonly string Script = string.Join("\n",
        "SELECT 1 FROM dual;",
        "INSERT INTO t (a) VALUES ('x;y');",
        "-- a comment; with a semicolon",
        "BEGIN",
        "  NULL;",
        "END;",
        "/",
        "CREATE OR REPLACE PROCEDURE p AS",
        "BEGIN",
        "  NULL;",
        "END;",
        "/",
        "CALL p()");

    [Test]
    public void SplitStatements_SplitsOnSemicolonsAndSlashLines_NotInsideStringsCommentsOrBlocks()
    {
        var statements = QueryBreakdownCollection.SplitStatements(Script);

        Assert.That(statements, Is.EqualTo(new[]
        {
            "SELECT 1 FROM dual",
            "INSERT INTO t (a) VALUES ('x;y')",
            "-- a comment; with a semicolon\nBEGIN\n  NULL;\nEND",
            "CREATE OR REPLACE PROCEDURE p AS\nBEGIN\n  NULL;\nEND;",
            "CALL p()",
        }));
    }

    [Test]
    public void SplitStatements_DeclareBlock_IsOneStatement()
    {
        var statements = QueryBreakdownCollection.SplitStatements(
            "DECLARE\n  v NUMBER := 1;\nBEGIN\n  v := v + 1;\nEND;\nSELECT v FROM dual;");

        Assert.That(statements, Is.EqualTo(new[]
        {
            "DECLARE\n  v NUMBER := 1;\nBEGIN\n  v := v + 1;\nEND",
            "SELECT v FROM dual",
        }));
    }

    [Test]
    public void ParseScript_BreaksDownEachStatement()
    {
        var collection = new QueryBreakdownCollection();

        collection.ParseScript(Script);

        Assert.Multiple(() =>
        {
            Assert.That(collection.Breakdowns.Select(b => b.GetType()), Is.EqualTo(new[]
            {
                typeof(QueryBreakdown),
                typeof(InsertBreakdown),
                typeof(BlockBreakdown),
                typeof(RawSqlBreakdown),
                typeof(ProcedureBreakdown),
            }));
            Assert.That(collection.QueryBreakdowns, Has.Count.EqualTo(1));
            Assert.That(collection.QueryBreakdowns[0].FromClause.Clause, Is.EqualTo("dual"));
            Assert.That(collection.RawStatements[3], Does.StartWith("CREATE OR REPLACE PROCEDURE p AS"));
        });
    }

    [Test]
    public void GetOracleScript_EndsBlocksAndUnitsWithASlashLine()
    {
        var collection = new QueryBreakdownCollection();
        collection.ParseScript(Script);

        var script = collection.GetOracleScript().ReplaceLineEndings("\n");

        Assert.Multiple(() =>
        {
            Assert.That(script, Does.Contain("     VALUES ('x;y');\nBEGIN\n     NULL;\nEND;\n/\nCREATE OR REPLACE PROCEDURE p AS\n"));
            Assert.That(script, Does.EndWith("END;\n/\nCALL p();"));
        });
    }
}
