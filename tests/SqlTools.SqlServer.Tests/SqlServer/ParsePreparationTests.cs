using SqlTools.Statements.SqlServer;

namespace SqlTools.SqlServer.Tests.SqlServer;

[TestFixture]
public class ParsePreparationTests
{
    private const string InsertPrefix = @"^\s*INSERT\s+INTO\b";
    private const string ParseError = "Could not parse INSERT statement. Expected format: INSERT INTO table (columns) VALUES (values)";

    private static readonly StatementParser Parser = new();

    // ---- TryRunPrelude ----

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   \n ")]
    public void TryRunPrelude_EmptySql_FailsBeforeDoingAnything(string? sql)
    {
        var ok = ParsePreparation.TryRunPrelude(sql!, Parser, InsertPrefix, "INSERT INTO",
            out var normalized, out var setup, out var finish, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.False);
            Assert.That(error, Is.EqualTo("SQL statement cannot be null or empty."));
            Assert.That(normalized, Is.Null);
            Assert.That(setup, Is.Null);
            Assert.That(finish, Is.Null);
        });
    }

    [Test]
    public void TryRunPrelude_WrongPrefix_SaysWhatWasExpected()
    {
        var ok = ParsePreparation.TryRunPrelude("UPDATE t SET a = 1", Parser, InsertPrefix, "INSERT INTO",
            out var normalized, out var setup, out var finish, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.False);
            Assert.That(error, Is.EqualTo("SQL statement must start with INSERT INTO."));
            Assert.That(normalized, Is.EqualTo("UPDATE t SET a = 1"));
            Assert.That(setup, Is.Null);
            Assert.That(finish, Is.Null);
        });
    }

    [Test]
    public void TryRunPrelude_MatchingPrefix_NormalizesWhitespace_IgnoringCase()
    {
        var ok = ParsePreparation.TryRunPrelude("  insert   into t\n     (a)\tvalues (1)  ", Parser, InsertPrefix, "INSERT INTO",
            out var normalized, out var setup, out var finish, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True);
            Assert.That(normalized, Is.EqualTo("insert into t\n(a) values (1)"));
            Assert.That(setup, Is.Empty);
            Assert.That(finish, Is.Empty);
            Assert.That(error, Is.Null);
        });
    }

    [Test]
    public void TryRunPrelude_KeepsComments()
    {
        var ok = ParsePreparation.TryRunPrelude("INSERT INTO t (a) -- note\nVALUES (1)", Parser, InsertPrefix, "INSERT INTO",
            out var normalized, out _, out _, out _);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True);
            Assert.That(normalized, Does.Contain("-- note"));
        });
    }

    [Test]
    public void TryRunPrelude_PullsOutFinishClauses()
    {
        var ok = ParsePreparation.TryRunPrelude("INSERT INTO t (a) VALUES (1); DROP TABLE #tmp; DROP PROCEDURE p", Parser, InsertPrefix, "INSERT INTO",
            out var normalized, out var setup, out var finish, out _);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True);
            Assert.That(normalized, Is.EqualTo("INSERT INTO t (a) VALUES (1)"));
            Assert.That(setup, Is.Empty);
            Assert.That(finish, Is.EqualTo(new[] { "DROP TABLE #tmp", "DROP PROCEDURE p" }));
        });
    }

    [Test]
    public void TryRunPrelude_PullsOutSetupClauses_BeforeTheSelect()
    {
        var ok = ParsePreparation.TryRunPrelude("DECLARE @x INT; SET @x = 1; SELECT @x", Parser, @"^\s*DECLARE\b", "DECLARE",
            out var normalized, out var setup, out var finish, out _);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True);
            Assert.That(normalized, Is.EqualTo("SELECT @x"));
            Assert.That(setup, Is.EqualTo(new[] { "DECLARE @x INT;", "SET @x = 1;" }));
            Assert.That(finish, Is.Empty);
        });
    }

    // ---- TryMatchInsertSql ----

    [TestCase("INSERT INTO Users (id, name) VALUES (1, 'a')", "Users", "id, name", "1, 'a'")]
    [TestCase("INSERT INTO [dbo].[Users] ( id ) VALUES ( 1 )", "[dbo].[Users]", "id", "1")]
    [TestCase("insert into dbo.Users(id)values(@id)", "dbo.Users", "id", "@id")]
    [TestCase("INSERT INTO t\n(a,\nb)\nVALUES\n(1,\n2)", "t", "a,\nb", "1,\n2")]
    public void TryMatchInsertSql_ValidInsert_ReturnsTheParts(string sql, string table, string columns, string values)
    {
        var ok = ParsePreparation.TryMatchInsertSql(sql, out var tableName, out var columnsClause, out var valuesClause, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True);
            Assert.That(tableName, Is.EqualTo(table));
            Assert.That(columnsClause, Is.EqualTo(columns));
            Assert.That(valuesClause, Is.EqualTo(values));
            Assert.That(error, Is.Null);
        });
    }

    [TestCase("INSERT INTO t VALUES (1)")]                 // no column list
    [TestCase("INSERT INTO t (a) SELECT a FROM s")]        // no VALUES
    [TestCase("UPDATE t SET a = 1")]                       // not an INSERT
    [TestCase("")]
    public void TryMatchInsertSql_NotTheExpectedShape_Fails(string sql)
    {
        var ok = ParsePreparation.TryMatchInsertSql(sql, out var tableName, out var columnsClause, out var valuesClause, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.False);
            Assert.That(error, Is.EqualTo(ParseError));
            Assert.That(tableName, Is.Null);
            Assert.That(columnsClause, Is.Null);
            Assert.That(valuesClause, Is.Null);
        });
    }

    // Callers only pass SQL that has been through TryRunPrelude, which rejects null first.
    [Test]
    public void TryMatchInsertSql_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => ParsePreparation.TryMatchInsertSql(null!, out _, out _, out _, out _));

    // The values list stops at the first ')', so a function call in it is cut short.
    // Pinned as it is today.
    [Test]
    public void TryMatchInsertSql_AFunctionCallInTheValues_IsCutAtItsParenthesis()
    {
        var ok = ParsePreparation.TryMatchInsertSql("INSERT INTO t (a, b) VALUES (GETDATE(), 1)", out _, out _, out var values, out _);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True);
            Assert.That(values, Is.EqualTo("GETDATE("));
        });
    }
}
