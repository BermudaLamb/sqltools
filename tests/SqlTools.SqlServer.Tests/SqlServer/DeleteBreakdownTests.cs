using SqlTools.Breakdowns.SqlServer;

namespace SqlTools.SqlServer.Tests.SqlServer;

[TestFixture]
public class DeleteBreakdownTests
{
    private static readonly string NL = Environment.NewLine;

    // ---- Parse ----

    [Test]
    public void Parse_DeleteFromWithWhere_SplitsFromAndWhere()
    {
        var delete = DeleteBreakdown.Parse("DELETE FROM Orders WHERE Id = @Id");

        Assert.Multiple(() =>
        {
            Assert.That(delete.FromClause.Clause, Is.EqualTo("Orders"));
            Assert.That(delete.WhereClause.Clause, Is.EqualTo("Id = @Id"));
            Assert.That(delete.DeleteClause.Clause, Is.Empty);
            Assert.That(delete.IsUsingWhereClause, Is.True);
        });
    }

    [Test]
    public void Parse_DeleteFromWithoutWhere_HasNoWhereClause()
    {
        var delete = DeleteBreakdown.Parse("DELETE FROM Orders");

        Assert.Multiple(() =>
        {
            Assert.That(delete.FromClause.Clause, Is.EqualTo("Orders"));
            Assert.That(delete.IsUsingWhereClause, Is.False);
        });
    }

    [Test]
    public void Parse_DeleteWithAliasAndJoin_KeepsTheAlias()
    {
        var delete = DeleteBreakdown.Parse(
            "DELETE o FROM Orders o INNER JOIN Customers c ON c.Id = o.CustomerId WHERE c.Inactive = 1");

        Assert.Multiple(() =>
        {
            Assert.That(delete.DeleteClause.Clause, Is.EqualTo("o"));
            Assert.That(delete.FromClause.Clause, Is.EqualTo("Orders o INNER JOIN Customers c ON c.Id = o.CustomerId"));
            Assert.That(delete.WhereClause.Clause, Is.EqualTo("c.Inactive = 1"));
        });
    }

    [Test]
    public void Parse_CommentOnTheAlias_MovesItToTheComment()
    {
        var delete = DeleteBreakdown.Parse("DELETE o /* alias */ FROM Orders o WHERE o.Id = 1");

        Assert.Multiple(() =>
        {
            Assert.That(delete.DeleteClause.Clause, Is.EqualTo("o"));
            Assert.That(delete.DeleteClause.Comment, Is.EqualTo("/* alias */"));
            Assert.That(delete.FromClause.Clause, Is.EqualTo("Orders o"));
        });
    }

    [Test]
    public void Parse_TrailingDropTable_IsAFinishClause()
    {
        var delete = DeleteBreakdown.Parse("DELETE FROM #tmp WHERE Id = 1; DROP TABLE #tmp");

        Assert.Multiple(() =>
        {
            Assert.That(delete.FromClause.Clause, Is.EqualTo("#tmp"));
            Assert.That(delete.WhereClause.Clause, Is.EqualTo("Id = 1"));
            Assert.That(delete.FinishClauses, Is.EqualTo(new[] { "DROP TABLE #tmp" }));
        });
    }

    [TestCase("")]
    [TestCase("   ")]
    public void Parse_EmptySql_ThrowsArgumentNullException(string sql) =>
        Assert.Throws<ArgumentNullException>(() => DeleteBreakdown.Parse(sql));

    [Test]
    public void Parse_NotADelete_ThrowsFormatExceptionNamingThePrefix()
    {
        var ex = Assert.Throws<FormatException>(() => DeleteBreakdown.Parse("SELECT 1"));

        Assert.That(ex?.Message, Is.EqualTo("Failed to parse DELETE statement: SQL statement must start with DELETE."));
    }

    // ---- TryParse ----

    [Test]
    public void TryParse_ValidDelete_ReturnsTrue()
    {
        var ok = DeleteBreakdown.TryParse("DELETE FROM Orders WHERE Id = 1", out var delete);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True);
            Assert.That(delete.FromClause.Clause, Is.EqualTo("Orders"));
        });
    }

    [Test]
    public void TryParse_NoFrom_FailsWithTheExpectedFormat()
    {
        var ok = DeleteBreakdown.TryParse("DELETE Orders", out var delete, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.False);
            Assert.That(delete, Is.Null);
            Assert.That(error, Is.EqualTo("Could not parse DELETE statement. Expected format: DELETE [alias] FROM table [WHERE condition]"));
        });
    }

    [Test]
    public void TryParse_Null_FailsWithoutThrowing()
    {
        var ok = DeleteBreakdown.TryParse(null!, out var delete, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.False);
            Assert.That(delete, Is.Null);
            Assert.That(error, Is.EqualTo("SQL statement cannot be null or empty."));
        });
    }

    // ---- Constructors ----

    [Test]
    public void Constructor_Default_HasEmptyClauses()
    {
        var delete = new DeleteBreakdown();

        Assert.Multiple(() =>
        {
            Assert.That(delete.FromClause.Clause, Is.Empty);
            Assert.That(delete.WhereClause.Clause, Is.Empty);
            Assert.That(delete.DeleteClause.Clause, Is.Empty);
            Assert.That(delete.IsUsingWhereClause, Is.False);
        });
    }

    [Test]
    public void Constructor_WithClauses_TrimsAndExtractsComments()
    {
        var delete = new DeleteBreakdown(" Orders -- table", " Id = 1 ");

        Assert.Multiple(() =>
        {
            Assert.That(delete.FromClause.Clause, Is.EqualTo("Orders"));
            Assert.That(delete.FromClause.Comment, Is.EqualTo("-- table"));
            Assert.That(delete.WhereClause.Clause, Is.EqualTo("Id = 1"));
            Assert.That(delete.WhereClause.Comment, Is.Null);
        });
    }

    // ---- GetSql ----

    [Test]
    public void GetSql_DeleteFromWithWhere_WritesTheDelete()
    {
        var delete = DeleteBreakdown.Parse("DELETE FROM Orders WHERE Id = @Id");

        var expected =
            "DELETE " + NL +
            "FROM " + NL +
            "     Orders" + NL +
            "WHERE " + NL +
            "     Id = @Id" + NL;

        Assert.That(delete.GetSql(includeSetupFinish: false), Is.EqualTo(expected));
    }

    [Test]
    public void GetSql_WithAlias_WritesTheAliasAfterDelete()
    {
        var delete = DeleteBreakdown.Parse("DELETE o FROM Orders o WHERE o.Id = 1");

        var expected =
            "DELETE " + NL +
            "     o" + NL +
            "FROM " + NL +
            "     Orders o" + NL +
            "WHERE " + NL +
            "     o.Id = 1" + NL;

        Assert.That(delete.GetSql(includeSetupFinish: false), Is.EqualTo(expected));
    }

    [Test]
    public void GetSql_MultiLineWhere_IndentsEveryLine()
    {
        var delete = DeleteBreakdown.Parse("DELETE FROM Orders\nWHERE Id = 1\nAND Status = 'X'");

        Assert.Multiple(() =>
        {
            Assert.That(delete.WhereClause.Clause, Is.EqualTo("Id = 1\nAND Status = 'X'"));
            Assert.That(delete.GetSql(includeSetupFinish: false), Does.Contain("     Id = 1" + NL + "     AND Status = 'X'"));
        });
    }

    [Test]
    public void GetSql_WithoutWhere_LeavesOutWhere()
    {
        var delete = DeleteBreakdown.Parse("DELETE FROM Orders");

        Assert.That(delete.GetSql(), Does.Not.Contain("WHERE"));
    }
}
