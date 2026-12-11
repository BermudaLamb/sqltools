using SqlTools.Breakdowns.Snowflake;

namespace SqlTools.Snowflake.Tests.Snowflake;

[TestFixture]
public class UpdateBreakdownTests
{
    private static readonly string NL = Environment.NewLine;

    // ---- Parse (Snowflake) ----

    [Test]
    public void Parse_UpdateWithWhere_SplitsTableSetAndWhere()
    {
        var update = UpdateBreakdown.Parse("UPDATE users SET name = :name WHERE id = :id");

        Assert.Multiple(() =>
        {
            Assert.That(update.TableName.Clause, Is.EqualTo("users"));
            Assert.That(update.SetClause.Clause, Is.EqualTo("name = :name"));
            Assert.That(update.WhereClause.Clause, Is.EqualTo("id = :id"));
            Assert.That(update.IsUsingFromClause, Is.False);
            Assert.That(update.IsUsingWhereClause, Is.True);
        });
    }

    [Test]
    public void Parse_UpdateWithFrom_SplitsAllFourParts()
    {
        var update = UpdateBreakdown.Parse("UPDATE target SET target.v = s.v FROM staging s WHERE target.id = s.id");

        Assert.Multiple(() =>
        {
            Assert.That(update.TableName.Clause, Is.EqualTo("target"));
            Assert.That(update.SetClause.Clause, Is.EqualTo("target.v = s.v"));
            Assert.That(update.FromClause.Clause, Is.EqualTo("staging s"));
            Assert.That(update.WhereClause.Clause, Is.EqualTo("target.id = s.id"));
            Assert.That(update.IsUsingFromClause, Is.True);
        });
    }

    [Test]
    public void Parse_CommentInFrom_MovesItToTheComment()
    {
        var update = UpdateBreakdown.Parse("UPDATE t SET t.v = s.v FROM staging s -- source\nWHERE t.id = s.id");

        Assert.Multiple(() =>
        {
            Assert.That(update.FromClause.Clause, Is.EqualTo("staging s"));
            Assert.That(update.FromClause.Comment, Is.EqualTo("-- source"));
            Assert.That(update.WhereClause.Clause, Is.EqualTo("t.id = s.id"));
        });
    }

    [Test]
    public void Parse_UpdateWithoutWhere_HasNoWhereClause()
    {
        var update = UpdateBreakdown.Parse("UPDATE users SET active = FALSE");

        Assert.Multiple(() =>
        {
            Assert.That(update.SetClause.Clause, Is.EqualTo("active = FALSE"));
            Assert.That(update.IsUsingWhereClause, Is.False);
        });
    }

    [Test]
    public void Parse_TrailingDropView_IsAFinishClause()
    {
        var update = UpdateBreakdown.Parse("UPDATE users SET a = 1 WHERE b = 2; DROP VIEW v_users");

        Assert.Multiple(() =>
        {
            Assert.That(update.WhereClause.Clause, Is.EqualTo("b = 2"));
            Assert.That(update.FinishClauses, Is.EqualTo(new[] { "DROP VIEW v_users" }));
        });
    }

    [TestCase("")]
    [TestCase("   ")]
    public void Parse_EmptySql_ThrowsArgumentNullException(string sql) =>
        Assert.Throws<ArgumentNullException>(() => UpdateBreakdown.Parse(sql));

    [Test]
    public void Parse_NotAnUpdate_ThrowsFormatExceptionNamingSnowflake()
    {
        var ex = Assert.Throws<FormatException>(() => UpdateBreakdown.Parse("DELETE FROM users"));

        Assert.That(ex?.Message, Is.EqualTo("Failed to parse Snowflake SQL UPDATE statement: SQL statement must start with UPDATE."));
    }

    // ---- Parse (T-SQL mode) ----

    [Test]
    public void Parse_MicrosoftSql_ReturnsASnowflakeBreakdown()
    {
        var update = UpdateBreakdown.Parse(
            "UPDATE u SET u.Name = s.Name FROM Users u JOIN Staging s ON s.Id = u.Id WHERE u.Id = @Id",
            isMicrosoftSql: true);

        Assert.Multiple(() =>
        {
            Assert.That(update.TableName.Clause, Is.EqualTo("u"));
            Assert.That(update.SetClause.Clause, Is.EqualTo("u.Name = s.Name"));
            Assert.That(update.FromClause.Clause, Is.EqualTo("Users u JOIN Staging s ON s.Id = u.Id"));
            Assert.That(update.WhereClause.Clause, Is.EqualTo("u.Id = @Id"));
        });
    }

    [Test]
    public void Parse_MicrosoftSql_NoSet_ThrowsFormatExceptionNamingTSql()
    {
        var ex = Assert.Throws<FormatException>(() => UpdateBreakdown.Parse("UPDATE Users", isMicrosoftSql: true));

        Assert.That(ex?.Message, Does.StartWith("Failed to parse T-SQL UPDATE statement: Could not parse UPDATE statement."));
    }

    // ---- TryParse ----

    [Test]
    public void TryParse_ValidUpdate_ReturnsTrue()
    {
        var ok = UpdateBreakdown.TryParse("UPDATE users SET a = 1", out var update);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True);
            Assert.That(update.TableName.Clause, Is.EqualTo("users"));
        });
    }

    [Test]
    public void TryParse_NoSet_FailsWithTheExpectedFormat()
    {
        var ok = UpdateBreakdown.TryParse("UPDATE users", out var update, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.False);
            Assert.That(update, Is.Null);
            Assert.That(error, Does.StartWith("Could not parse UPDATE statement."));
        });
    }

    [Test]
    public void TryParse_Null_FailsWithoutThrowing()
    {
        var ok = UpdateBreakdown.TryParse(null!, out var update, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.False);
            Assert.That(update, Is.Null);
            Assert.That(error, Is.EqualTo("SQL statement cannot be null or empty."));
        });
    }

    // ---- Constructors ----

    [Test]
    public void Constructor_Default_HasEmptyClauses()
    {
        var update = new UpdateBreakdown();

        Assert.Multiple(() =>
        {
            Assert.That(update.TableName.Clause, Is.Empty);
            Assert.That(update.SetClause.Clause, Is.Empty);
            Assert.That(update.IsUsingFromClause, Is.False);
            Assert.That(update.IsUsingWhereClause, Is.False);
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Constructor_WithClauses_TrimsAndExtractsComments(bool isMicrosoftSql)
    {
        var update = new UpdateBreakdown(" users ", "name = 'x' -- set", "id = 1 /* key */", isMicrosoftSql);

        Assert.Multiple(() =>
        {
            Assert.That(update.TableName.Clause, Is.EqualTo("users"));
            Assert.That(update.SetClause.Clause, Is.EqualTo("name = 'x'"));
            Assert.That(update.SetClause.Comment, Is.EqualTo("-- set"));
            Assert.That(update.WhereClause.Clause, Is.EqualTo("id = 1"));
            Assert.That(update.WhereClause.Comment, Is.EqualTo("/* key */"));
        });
    }

    // ---- GetSql ----

    [Test]
    public void GetSql_WithFromAndWhere_WritesTheUpdate()
    {
        var update = UpdateBreakdown.Parse("UPDATE target SET target.v = s.v FROM staging s WHERE target.id = s.id");

        var expected =
            "UPDATE " + NL +
            "     target" + NL +
            "SET " + NL +
            "     target.v = s.v" + NL +
            "FROM " + NL +
            "     staging s" + NL +
            "WHERE " + NL +
            "     target.id = s.id" + NL;

        Assert.That(update.GetSql(includeSetupFinish: false), Is.EqualTo(expected));
    }
}
