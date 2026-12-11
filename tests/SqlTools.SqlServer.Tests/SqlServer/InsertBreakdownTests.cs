using SqlTools.Breakdowns.SqlServer;

namespace SqlTools.SqlServer.Tests.SqlServer;

[TestFixture]
public class InsertBreakdownTests
{
    private static readonly string NL = Environment.NewLine;

    // ---- Parse ----

    [Test]
    public void Parse_SimpleInsert_SplitsTableColumnsAndValues()
    {
        var insert = InsertBreakdown.Parse("INSERT INTO dbo.Users (Id, Name) VALUES (@Id, @Name)");

        Assert.Multiple(() =>
        {
            Assert.That(insert.TableName.Clause, Is.EqualTo("dbo.Users"));
            Assert.That(insert.InsertIntoClause.Clause, Is.EqualTo("Id, Name"));
            Assert.That(insert.ValuesClause.Clause, Is.EqualTo("@Id, @Name"));
            Assert.That(insert.TableName.Comment, Is.Null);
            Assert.That(insert.InsertIntoClause.Comment, Is.Null);
            Assert.That(insert.ValuesClause.Comment, Is.Null);
            Assert.That(insert.SetupClauses, Is.Empty);
            Assert.That(insert.FinishClauses, Is.Empty);
        });
    }

    [Test]
    public void Parse_LowercaseMultiLineInsert_Parses()
    {
        var insert = InsertBreakdown.Parse("insert into Users\n  (Id)\n  values (1)");

        Assert.Multiple(() =>
        {
            Assert.That(insert.TableName.Clause, Is.EqualTo("Users"));
            Assert.That(insert.InsertIntoClause.Clause, Is.EqualTo("Id"));
            Assert.That(insert.ValuesClause.Clause, Is.EqualTo("1"));
        });
    }

    [Test]
    public void Parse_BlockCommentInColumns_MovesItToTheComment()
    {
        var insert = InsertBreakdown.Parse("INSERT INTO Users (Id, /* key */ Name) VALUES (1, 'a')");

        Assert.Multiple(() =>
        {
            Assert.That(insert.InsertIntoClause.Comment, Is.EqualTo("/* key */"));
            Assert.That(insert.InsertIntoClause.Clause, Does.Not.Contain("key"));
            Assert.That(insert.InsertIntoClause.Clause, Does.StartWith("Id,"));
            Assert.That(insert.InsertIntoClause.Clause, Does.EndWith("Name"));
        });
    }

    [Test]
    public void Parse_LineCommentInColumns_MovesItToTheComment()
    {
        var insert = InsertBreakdown.Parse("INSERT INTO Users (Id, -- first\nName) VALUES (1, 'a')");

        Assert.Multiple(() =>
        {
            Assert.That(insert.InsertIntoClause.Comment, Is.EqualTo("-- first"));
            Assert.That(insert.InsertIntoClause.Clause, Does.Not.Contain("first"));
        });
    }

    [Test]
    public void Parse_TrailingDropTable_IsAFinishClause()
    {
        var insert = InsertBreakdown.Parse("INSERT INTO #tmp (a) VALUES (1); DROP TABLE #tmp");

        Assert.Multiple(() =>
        {
            Assert.That(insert.TableName.Clause, Is.EqualTo("#tmp"));
            Assert.That(insert.ValuesClause.Clause, Is.EqualTo("1"));
            Assert.That(insert.FinishClauses, Is.EqualTo(new[] { "DROP TABLE #tmp" }));
            Assert.That(insert.IsUsingFinishClause, Is.True);
            Assert.That(insert.GetSql(), Does.Contain("DROP TABLE #tmp"));
            Assert.That(insert.GetSql(includeSetupFinish: false), Does.Not.Contain("DROP TABLE"));
        });
    }

    [TestCase("")]
    [TestCase("   ")]
    public void Parse_EmptySql_ThrowsArgumentNullException(string sql) =>
        Assert.Throws<ArgumentNullException>(() => InsertBreakdown.Parse(sql));

    [Test]
    public void Parse_NotAnInsert_ThrowsFormatExceptionNamingThePrefix()
    {
        var ex = Assert.Throws<FormatException>(() => InsertBreakdown.Parse("UPDATE Users SET Name = 'a'"));

        Assert.That(ex?.Message, Is.EqualTo("Failed to parse INSERT statement: SQL statement must start with INSERT INTO."));
    }

    // ---- TryParse ----

    [Test]
    public void TryParse_ValidInsert_ReturnsTrue()
    {
        var ok = InsertBreakdown.TryParse("INSERT INTO Users (Id) VALUES (1)", out var insert);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True);
            Assert.That(insert, Is.Not.Null);
            Assert.That(insert.TableName.Clause, Is.EqualTo("Users"));
        });
    }

    [Test]
    public void TryParse_NoColumnList_FailsWithTheExpectedFormat()
    {
        var ok = InsertBreakdown.TryParse("INSERT INTO Users VALUES (1)", out var insert, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.False);
            Assert.That(insert, Is.Null);
            Assert.That(error, Is.EqualTo("Could not parse INSERT statement. Expected format: INSERT INTO table (columns) VALUES (values)"));
        });
    }

    [Test]
    public void TryParse_Null_FailsWithoutThrowing()
    {
        var ok = InsertBreakdown.TryParse(null!, out var insert, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.False);
            Assert.That(insert, Is.Null);
            Assert.That(error, Is.EqualTo("SQL statement cannot be null or empty."));
        });
    }

    // ---- Constructors ----

    [Test]
    public void Constructor_Default_HasEmptyClauses()
    {
        var insert = new InsertBreakdown();

        Assert.Multiple(() =>
        {
            Assert.That(insert.TableName.Clause, Is.Empty);
            Assert.That(insert.InsertIntoClause.Clause, Is.Empty);
            Assert.That(insert.ValuesClause.Clause, Is.Empty);
            Assert.That(insert.IsUsingSetupClause, Is.False);
            Assert.That(insert.IsUsingFinishClause, Is.False);
        });
    }

    [Test]
    public void Constructor_WithClauses_TrimsAndExtractsComments()
    {
        var insert = new InsertBreakdown("  Users -- target ", " Id ", " 1 /* one */ ");

        Assert.Multiple(() =>
        {
            Assert.That(insert.TableName.Clause, Is.EqualTo("Users"));
            Assert.That(insert.TableName.Comment, Is.EqualTo("-- target "));
            Assert.That(insert.InsertIntoClause.Clause, Is.EqualTo("Id"));
            Assert.That(insert.InsertIntoClause.Comment, Is.Null);
            Assert.That(insert.ValuesClause.Clause, Is.EqualTo("1"));
            Assert.That(insert.ValuesClause.Comment, Is.EqualTo("/* one */"));
        });
    }

    [Test]
    public void Constructor_WithColumnNames_BracketsColumnsAndMakesAtParameters()
    {
        var insert = new InsertBreakdown("Users", new List<string> { "Id", "Name" });

        Assert.Multiple(() =>
        {
            Assert.That(insert.TableName.Clause, Is.EqualTo("Users"));
            Assert.That(insert.InsertIntoClause.Clause, Is.EqualTo("[Id],[Name]"));
            Assert.That(insert.ValuesClause.Clause, Is.EqualTo("@Id,@Name"));
        });
    }

    // ---- GetSql ----

    [Test]
    public void GetSql_WithoutSetupFinish_WritesTheInsert()
    {
        var insert = InsertBreakdown.Parse("INSERT INTO dbo.Users (Id, Name) VALUES (@Id, @Name)");

        var expected =
            "INSERT INTO " + NL +
            "     dbo.Users (Id, Name)" + NL +
            "     VALUES (@Id, @Name)" + NL;

        Assert.That(insert.GetSql(includeSetupFinish: false), Is.EqualTo(expected));
    }

    [Test]
    public void GetSql_WithSetupClause_WritesItBeforeTheInsert()
    {
        var insert = new InsertBreakdown("Users", "Id", "1");
        insert.SetupClauses.Add("SET NOCOUNT ON");

        var sql = insert.GetSql();

        Assert.Multiple(() =>
        {
            Assert.That(insert.IsUsingSetupClause, Is.True);
            Assert.That(sql.IndexOf("SET NOCOUNT ON", StringComparison.Ordinal), Is.LessThan(sql.IndexOf("INSERT INTO", StringComparison.Ordinal)));
        });
    }

    [Test]
    public void ToString_IsGetSqlWithSetupFinish()
    {
        var insert = new InsertBreakdown("Users", "Id", "1");

        Assert.That(insert.ToString(), Is.EqualTo(insert.GetSql()));
    }
}
