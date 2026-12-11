using SqlTools.Breakdowns.Snowflake;

namespace SqlTools.Snowflake.Tests.Snowflake;

[TestFixture]
public class InsertBreakdownTests
{
    private static readonly string NL = Environment.NewLine;

    // ---- Parse (Snowflake) ----

    [Test]
    public void Parse_SimpleInsert_SplitsTableColumnsAndValues()
    {
        var insert = InsertBreakdown.Parse("INSERT INTO my_db.public.users (id, name) VALUES (:id, :name)");

        Assert.Multiple(() =>
        {
            Assert.That(insert.TableName.Clause, Is.EqualTo("my_db.public.users"));
            Assert.That(insert.InsertIntoClause.Clause, Is.EqualTo("id, name"));
            Assert.That(insert.ValuesClause.Clause, Is.EqualTo(":id, :name"));
            Assert.That(insert.SetupClauses, Is.Empty);
            Assert.That(insert.FinishClauses, Is.Empty);
        });
    }

    [Test]
    public void Parse_CommentInValues_MovesItToTheComment()
    {
        var insert = InsertBreakdown.Parse("INSERT INTO users (id, name) VALUES (1, /* who */ 'a')");

        Assert.Multiple(() =>
        {
            Assert.That(insert.ValuesClause.Comment, Is.EqualTo("/* who */"));
            Assert.That(insert.ValuesClause.Clause, Does.Not.Contain("who"));
            Assert.That(insert.ValuesClause.Clause, Does.EndWith("'a'"));
        });
    }

    [Test]
    public void Parse_TrailingDropStage_IsAFinishClause()
    {
        var insert = InsertBreakdown.Parse("INSERT INTO users (id) VALUES (1); DROP STAGE my_stage");

        Assert.Multiple(() =>
        {
            Assert.That(insert.ValuesClause.Clause, Is.EqualTo("1"));
            Assert.That(insert.FinishClauses, Is.EqualTo(new[] { "DROP STAGE my_stage" }));
        });
    }

    [TestCase("")]
    [TestCase("   ")]
    public void Parse_EmptySql_ThrowsArgumentNullException(string sql) =>
        Assert.Throws<ArgumentNullException>(() => InsertBreakdown.Parse(sql));

    [Test]
    public void Parse_NotAnInsert_ThrowsFormatExceptionNamingSnowflake()
    {
        var ex = Assert.Throws<FormatException>(() => InsertBreakdown.Parse("UPDATE users SET a = 1"));

        Assert.That(ex?.Message, Is.EqualTo("Failed to parse Snowflake SQL INSERT statement: SQL statement must start with INSERT INTO."));
    }

    // ---- Parse (T-SQL mode) ----

    [Test]
    public void Parse_MicrosoftSql_ReturnsASnowflakeBreakdown()
    {
        var insert = InsertBreakdown.Parse("INSERT INTO dbo.Users (Id) VALUES (@Id); DROP TABLE #t", isMicrosoftSql: true);

        Assert.Multiple(() =>
        {
            Assert.That(insert, Is.InstanceOf<InsertBreakdown>());
            Assert.That(insert.TableName.Clause, Is.EqualTo("dbo.Users"));
            Assert.That(insert.InsertIntoClause.Clause, Is.EqualTo("Id"));
            Assert.That(insert.ValuesClause.Clause, Is.EqualTo("@Id"));
            Assert.That(insert.FinishClauses, Is.EqualTo(new[] { "DROP TABLE #t" }));
        });
    }

    [Test]
    public void Parse_MicrosoftSql_NotAnInsert_ThrowsFormatExceptionNamingTSql()
    {
        var ex = Assert.Throws<FormatException>(() => InsertBreakdown.Parse("UPDATE t SET a = 1", isMicrosoftSql: true));

        Assert.That(ex?.Message, Does.StartWith("Failed to parse T-SQL INSERT statement:"));
    }

    // ---- TryParse ----

    [Test]
    public void TryParse_ValidInsert_ReturnsTrue()
    {
        var ok = InsertBreakdown.TryParse("INSERT INTO users (id) VALUES (1)", out var insert);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True);
            Assert.That(insert.TableName.Clause, Is.EqualTo("users"));
        });
    }

    [Test]
    public void TryParse_NoColumnList_FailsWithTheExpectedFormat()
    {
        var ok = InsertBreakdown.TryParse("INSERT INTO users VALUES (1)", out var insert, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.False);
            Assert.That(insert, Is.Null);
            Assert.That(error, Is.EqualTo("Could not parse INSERT statement. Expected format: INSERT INTO table (columns) VALUES (values)"));
        });
    }

    [Test]
    public void TryParse_MicrosoftSql_NoColumnList_Fails()
    {
        var ok = InsertBreakdown.TryParse("INSERT INTO Users VALUES (1)", out var insert, out var error, isMicrosoftSql: true);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.False);
            Assert.That(insert, Is.Null);
            Assert.That(error, Does.StartWith("Could not parse INSERT statement."));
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
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Constructor_WithClauses_TrimsAndExtractsComments(bool isMicrosoftSql)
    {
        var insert = new InsertBreakdown(" users -- target", " id ", " 1 /* one */ ", isMicrosoftSql);

        Assert.Multiple(() =>
        {
            Assert.That(insert.TableName.Clause, Is.EqualTo("users"));
            Assert.That(insert.TableName.Comment, Is.EqualTo("-- target"));
            Assert.That(insert.InsertIntoClause.Clause, Is.EqualTo("id"));
            Assert.That(insert.InsertIntoClause.Comment, Is.Null);
            Assert.That(insert.ValuesClause.Clause, Is.EqualTo("1"));
            Assert.That(insert.ValuesClause.Comment, Is.EqualTo("/* one */"));
        });
    }

    [Test]
    public void Constructor_WithColumnNames_MakesColonParameters()
    {
        var insert = new InsertBreakdown("users", new List<string> { "id", "name" });

        Assert.Multiple(() =>
        {
            Assert.That(insert.TableName.Clause, Is.EqualTo("users"));
            Assert.That(insert.ValuesClause.Clause, Is.EqualTo(":id,:name"));
        });
    }

    // ---- GetSql ----

    [Test]
    public void GetSql_WithoutSetupFinish_WritesTheInsert()
    {
        var insert = InsertBreakdown.Parse("INSERT INTO users (id, name) VALUES (:id, :name)");

        var expected =
            "INSERT INTO " + NL +
            "     users (id, name)" + NL +
            "     VALUES (:id, :name)" + NL;

        Assert.That(insert.GetSql(includeSetupFinish: false), Is.EqualTo(expected));
    }
}
