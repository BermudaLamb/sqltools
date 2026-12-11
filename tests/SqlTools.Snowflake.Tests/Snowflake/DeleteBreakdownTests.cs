using SqlTools.Breakdowns.Snowflake;

namespace SqlTools.Snowflake.Tests.Snowflake;

[TestFixture]
public class DeleteBreakdownTests
{
    private static readonly string NL = Environment.NewLine;

    // ---- Parse (Snowflake) ----

    [Test]
    public void Parse_DeleteFromWithWhere_SplitsFromAndWhere()
    {
        var delete = DeleteBreakdown.Parse("DELETE FROM orders WHERE id = :id");

        Assert.Multiple(() =>
        {
            Assert.That(delete.FromClause.Clause, Is.EqualTo("orders"));
            Assert.That(delete.WhereClause.Clause, Is.EqualTo("id = :id"));
            Assert.That(delete.DeleteClause.Clause, Is.Empty);
            Assert.That(delete.IsUsingWhereClause, Is.True);
        });
    }

    [Test]
    public void Parse_DeleteFromWithoutWhere_HasNoWhereClause()
    {
        var delete = DeleteBreakdown.Parse("delete from orders");

        Assert.Multiple(() =>
        {
            Assert.That(delete.FromClause.Clause, Is.EqualTo("orders"));
            Assert.That(delete.IsUsingWhereClause, Is.False);
        });
    }

    [Test]
    public void Parse_DeleteUsing_KeepsUsingInTheFromClause()
    {
        var delete = DeleteBreakdown.Parse("DELETE FROM orders USING archived a WHERE orders.id = a.id");

        Assert.Multiple(() =>
        {
            Assert.That(delete.FromClause.Clause, Is.EqualTo("orders USING archived a"));
            Assert.That(delete.WhereClause.Clause, Is.EqualTo("orders.id = a.id"));
        });
    }

    [Test]
    public void Parse_CommentInWhere_MovesItToTheComment()
    {
        var delete = DeleteBreakdown.Parse("DELETE FROM orders WHERE id = 1 /* stale */");

        Assert.Multiple(() =>
        {
            Assert.That(delete.WhereClause.Clause, Is.EqualTo("id = 1"));
            Assert.That(delete.WhereClause.Comment, Is.EqualTo("/* stale */"));
        });
    }

    [Test]
    public void Parse_TrailingDropTable_IsAFinishClause()
    {
        var delete = DeleteBreakdown.Parse("DELETE FROM tmp_orders WHERE id = 1; DROP TABLE tmp_orders");

        Assert.Multiple(() =>
        {
            Assert.That(delete.WhereClause.Clause, Is.EqualTo("id = 1"));
            Assert.That(delete.FinishClauses, Is.EqualTo(new[] { "DROP TABLE tmp_orders" }));
        });
    }

    [Test]
    public void Parse_TSqlAliasSyntax_ThrowsFormatException()
    {
        var ex = Assert.Throws<FormatException>(() => DeleteBreakdown.Parse("DELETE o FROM orders o WHERE o.id = 1"));

        Assert.That(ex?.Message, Is.EqualTo(
            "Failed to parse Snowflake SQL DELETE statement: Could not parse DELETE statement. Expected format: DELETE FROM table [WHERE condition]"));
    }

    [TestCase("")]
    [TestCase("   ")]
    public void Parse_EmptySql_ThrowsArgumentNullException(string sql) =>
        Assert.Throws<ArgumentNullException>(() => DeleteBreakdown.Parse(sql));

    [Test]
    public void Parse_NotADelete_ThrowsFormatExceptionNamingThePrefix()
    {
        var ex = Assert.Throws<FormatException>(() => DeleteBreakdown.Parse("SELECT 1"));

        Assert.That(ex?.Message, Is.EqualTo("Failed to parse Snowflake SQL DELETE statement: SQL statement must start with DELETE."));
    }

    // ---- Parse (T-SQL mode) ----

    [Test]
    public void Parse_MicrosoftSql_KeepsTheAlias()
    {
        var delete = DeleteBreakdown.Parse("DELETE o FROM dbo.Orders o WHERE o.Id = 1", isMicrosoftSql: true);

        Assert.Multiple(() =>
        {
            Assert.That(delete.DeleteClause.Clause, Is.EqualTo("o"));
            Assert.That(delete.FromClause.Clause, Is.EqualTo("dbo.Orders o"));
            Assert.That(delete.WhereClause.Clause, Is.EqualTo("o.Id = 1"));
        });
    }

    [Test]
    public void Parse_MicrosoftSql_NotADelete_ThrowsFormatExceptionNamingTSql()
    {
        var ex = Assert.Throws<FormatException>(() => DeleteBreakdown.Parse("SELECT 1", isMicrosoftSql: true));

        Assert.That(ex?.Message, Is.EqualTo("Failed to parse T-SQL DELETE statement: SQL statement must start with DELETE."));
    }

    // ---- TryParse ----

    [Test]
    public void TryParse_ValidDelete_ReturnsTrue()
    {
        var ok = DeleteBreakdown.TryParse("DELETE FROM orders", out var delete);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True);
            Assert.That(delete.FromClause.Clause, Is.EqualTo("orders"));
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

    [TestCase(false)]
    [TestCase(true)]
    public void Constructor_WithClauses_TrimsAndExtractsComments(bool isMicrosoftSql)
    {
        var delete = new DeleteBreakdown(" orders -- table", " id = 1 ", isMicrosoftSql);

        Assert.Multiple(() =>
        {
            Assert.That(delete.FromClause.Clause, Is.EqualTo("orders"));
            Assert.That(delete.FromClause.Comment, Is.EqualTo("-- table"));
            Assert.That(delete.WhereClause.Clause, Is.EqualTo("id = 1"));
            Assert.That(delete.WhereClause.Comment, Is.Null);
        });
    }

    // ---- GetSql ----

    [Test]
    public void GetSql_WithWhere_WritesDeleteFrom()
    {
        var delete = DeleteBreakdown.Parse("DELETE FROM orders WHERE id = :id");

        var expected =
            "DELETE FROM " + NL +
            "     orders" + NL +
            "WHERE " + NL +
            "     id = :id" + NL;

        Assert.That(delete.GetSql(includeSetupFinish: false), Is.EqualTo(expected));
    }

    [Test]
    public void GetSql_WithoutWhere_LeavesOutWhere()
    {
        var delete = new DeleteBreakdown("orders", string.Empty);

        Assert.That(delete.GetSql(includeSetupFinish: false), Is.EqualTo("DELETE FROM " + NL + "     orders" + NL));
    }
}
