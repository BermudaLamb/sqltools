using SqlTools.Breakdowns.SqlServer;

namespace SqlTools.SqlServer.Tests.SqlServer;

[TestFixture]
public class UpdateBreakdownTests
{
    private static readonly string NL = Environment.NewLine;

    // ---- Parse ----

    [Test]
    public void Parse_UpdateWithWhere_SplitsTableSetAndWhere()
    {
        var update = UpdateBreakdown.Parse("UPDATE Users SET Name = @Name WHERE Id = @Id");

        Assert.Multiple(() =>
        {
            Assert.That(update.TableName.Clause, Is.EqualTo("Users"));
            Assert.That(update.SetClause.Clause, Is.EqualTo("Name = @Name"));
            Assert.That(update.WhereClause.Clause, Is.EqualTo("Id = @Id"));
            Assert.That(update.FromClause.Clause, Is.Empty);
            Assert.That(update.IsUsingWhereClause, Is.True);
            Assert.That(update.IsUsingFromClause, Is.False);
        });
    }

    [Test]
    public void Parse_UpdateWithFromAndWhere_SplitsAllFourParts()
    {
        var update = UpdateBreakdown.Parse(
            "UPDATE u SET u.Name = s.Name FROM Users u INNER JOIN Staging s ON s.Id = u.Id WHERE s.Active = 1");

        Assert.Multiple(() =>
        {
            Assert.That(update.TableName.Clause, Is.EqualTo("u"));
            Assert.That(update.SetClause.Clause, Is.EqualTo("u.Name = s.Name"));
            Assert.That(update.FromClause.Clause, Is.EqualTo("Users u INNER JOIN Staging s ON s.Id = u.Id"));
            Assert.That(update.WhereClause.Clause, Is.EqualTo("s.Active = 1"));
            Assert.That(update.IsUsingFromClause, Is.True);
            Assert.That(update.IsUsingWhereClause, Is.True);
        });
    }

    [Test]
    public void Parse_UpdateWithoutWhere_HasNoWhereClause()
    {
        var update = UpdateBreakdown.Parse("UPDATE Users SET Active = 0");

        Assert.Multiple(() =>
        {
            Assert.That(update.TableName.Clause, Is.EqualTo("Users"));
            Assert.That(update.SetClause.Clause, Is.EqualTo("Active = 0"));
            Assert.That(update.IsUsingWhereClause, Is.False);
            Assert.That(update.IsUsingFromClause, Is.False);
        });
    }

    [Test]
    public void Parse_Lowercase_Parses()
    {
        var update = UpdateBreakdown.Parse("update Users set Active = 0 where Id = 1");

        Assert.Multiple(() =>
        {
            Assert.That(update.SetClause.Clause, Is.EqualTo("Active = 0"));
            Assert.That(update.WhereClause.Clause, Is.EqualTo("Id = 1"));
        });
    }

    [Test]
    public void Parse_SubqueryInWhere_StaysInTheWhereClause()
    {
        var update = UpdateBreakdown.Parse("UPDATE Users SET Active = 0 WHERE Id IN (SELECT UserId FROM Banned)");

        Assert.Multiple(() =>
        {
            Assert.That(update.SetClause.Clause, Is.EqualTo("Active = 0"));
            Assert.That(update.FromClause.Clause, Is.Empty);
            Assert.That(update.WhereClause.Clause, Is.EqualTo("Id IN (SELECT UserId FROM Banned)"));
        });
    }

    [Test]
    public void Parse_CommentInFrom_MovesItToTheComment()
    {
        var update = UpdateBreakdown.Parse("UPDATE u SET u.Active = 0 FROM Users u /* src */ WHERE u.Id = 1");

        Assert.Multiple(() =>
        {
            Assert.That(update.FromClause.Clause, Is.EqualTo("Users u"));
            Assert.That(update.FromClause.Comment, Is.EqualTo("/* src */"));
            Assert.That(update.WhereClause.Clause, Is.EqualTo("u.Id = 1"));
        });
    }

    [Test]
    public void Parse_TrailingDropTable_IsAFinishClause()
    {
        var update = UpdateBreakdown.Parse("UPDATE #tmp SET a = 1 WHERE b = 2; DROP TABLE #tmp");

        Assert.Multiple(() =>
        {
            Assert.That(update.WhereClause.Clause, Is.EqualTo("b = 2"));
            Assert.That(update.FinishClauses, Is.EqualTo(new[] { "DROP TABLE #tmp" }));
        });
    }

    [TestCase("")]
    [TestCase("   ")]
    public void Parse_EmptySql_ThrowsArgumentNullException(string sql) =>
        Assert.Throws<ArgumentNullException>(() => UpdateBreakdown.Parse(sql));

    [Test]
    public void Parse_NotAnUpdate_ThrowsFormatExceptionNamingThePrefix()
    {
        var ex = Assert.Throws<FormatException>(() => UpdateBreakdown.Parse("DELETE FROM Users"));

        Assert.That(ex?.Message, Is.EqualTo("Failed to parse UPDATE statement: SQL statement must start with UPDATE."));
    }

    // ---- TryParse ----

    [Test]
    public void TryParse_ValidUpdate_ReturnsTrue()
    {
        var ok = UpdateBreakdown.TryParse("UPDATE Users SET Active = 0", out var update);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True);
            Assert.That(update.TableName.Clause, Is.EqualTo("Users"));
        });
    }

    [Test]
    public void TryParse_NoSet_FailsWithTheExpectedFormat()
    {
        var ok = UpdateBreakdown.TryParse("UPDATE Users", out var update, out var error);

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

    [Test]
    public void Constructor_WithClauses_TrimsAndExtractsComments()
    {
        var update = new UpdateBreakdown(" Users ", "Name = 'x' -- set", "Id = 1 /* key */");

        Assert.Multiple(() =>
        {
            Assert.That(update.TableName.Clause, Is.EqualTo("Users"));
            Assert.That(update.TableName.Comment, Is.Null);
            Assert.That(update.SetClause.Clause, Is.EqualTo("Name = 'x'"));
            Assert.That(update.SetClause.Comment, Is.EqualTo("-- set"));
            Assert.That(update.WhereClause.Clause, Is.EqualTo("Id = 1"));
            Assert.That(update.WhereClause.Comment, Is.EqualTo("/* key */"));
        });
    }

    // ---- GetSql ----

    [Test]
    public void GetSql_WithWhere_WritesTheUpdate()
    {
        var update = UpdateBreakdown.Parse("UPDATE Users SET Name = @Name WHERE Id = @Id");

        var expected =
            "UPDATE " + NL +
            "     Users" + NL +
            "SET " + NL +
            "     Name = @Name" + NL +
            "WHERE " + NL +
            "     Id = @Id" + NL;

        Assert.That(update.GetSql(includeSetupFinish: false), Is.EqualTo(expected));
    }

    [Test]
    public void GetSql_WithFrom_WritesTheFromClause()
    {
        var update = new UpdateBreakdown("t", "t.a = s.a", string.Empty);
        update.FromClause.Clause = "t JOIN s ON s.id = t.id";

        var expected =
            "UPDATE " + NL +
            "     t" + NL +
            "SET " + NL +
            "     t.a = s.a" + NL +
            "FROM " + NL +
            "     t JOIN s ON s.id = t.id" + NL;

        Assert.That(update.GetSql(includeSetupFinish: false), Is.EqualTo(expected));
    }

    [Test]
    public void GetSql_WithoutWhere_LeavesOutWhere()
    {
        var update = UpdateBreakdown.Parse("UPDATE Users SET Active = 0");

        Assert.That(update.GetSql(), Does.Not.Contain("WHERE"));
    }
}
