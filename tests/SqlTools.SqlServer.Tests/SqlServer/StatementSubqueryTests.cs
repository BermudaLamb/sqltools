using SqlTools.Breakdowns.SqlServer;

namespace SqlTools.SqlServer.Tests.SqlServer;

/// <summary>
/// #142: DELETE and UPDATE split at their own keywords, so a FROM or WHERE in a subquery stays in
/// its clause, and a statement's closing semicolon isn't part of its last clause.
/// </summary>
[TestFixture]
public class StatementSubqueryTests
{
    [Test]
    public void Delete_WithAFromInAWhereSubquery_KeepsTheSubqueryInTheWhere()
    {
        var ok = DeleteBreakdown.TryParse("DELETE FROM Orders WHERE Id IN (SELECT OrderId FROM Archive)", out var delete);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True);
            Assert.That(delete.DeleteClause.Clause, Is.Empty);
            Assert.That(delete.FromClause.Clause, Is.EqualTo("Orders"));
            Assert.That(delete.WhereClause.Clause, Is.EqualTo("Id IN (SELECT OrderId FROM Archive)"));
        });
    }

    [Test]
    public void Delete_WithATarget_StillSplitsTargetTablesAndWhere()
    {
        var ok = DeleteBreakdown.TryParse("DELETE o FROM Orders o INNER JOIN Archive a ON a.Id = o.Id WHERE a.Done = 1", out var delete);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True);
            Assert.That(delete.DeleteClause.Clause, Is.EqualTo("o"));
            Assert.That(delete.FromClause.Clause, Is.EqualTo("Orders o INNER JOIN Archive a ON a.Id = o.Id"));
            Assert.That(delete.WhereClause.Clause, Is.EqualTo("a.Done = 1"));
        });
    }

    [Test]
    public void Delete_FromThenFrom_KeepsTheFirstFromAsTheTarget()
    {
        var ok = DeleteBreakdown.TryParse("DELETE FROM Orders FROM Orders o INNER JOIN Archive a ON a.Id = o.Id", out var delete);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True);
            Assert.That(delete.DeleteClause.Clause, Is.EqualTo("FROM Orders"));
            Assert.That(delete.FromClause.Clause, Is.EqualTo("Orders o INNER JOIN Archive a ON a.Id = o.Id"));
        });
    }

    [Test]
    public void Delete_WithAFromInAQuotedValue_IgnoresIt()
    {
        var ok = DeleteBreakdown.TryParse("DELETE FROM Notes WHERE Body = 'moved FROM here'", out var delete);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True);
            Assert.That(delete.FromClause.Clause, Is.EqualTo("Notes"));
            Assert.That(delete.WhereClause.Clause, Is.EqualTo("Body = 'moved FROM here'"));
        });
    }

    [Test]
    public void Update_WithASubqueryInSet_KeepsItInTheSet()
    {
        var ok = UpdateBreakdown.TryParse("UPDATE t SET a = (SELECT MAX(x) FROM s) WHERE id = 1", out var update);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True);
            Assert.That(update.TableName.Clause, Is.EqualTo("t"));
            Assert.That(update.SetClause.Clause, Is.EqualTo("a = (SELECT MAX(x) FROM s)"));
            Assert.That(update.FromClause.Clause, Is.Empty);
            Assert.That(update.WhereClause.Clause, Is.EqualTo("id = 1"));
        });
    }

    [Test]
    public void Update_WithASubqueryInWhere_KeepsItInTheWhere()
    {
        var ok = UpdateBreakdown.TryParse("UPDATE t SET a = 1 WHERE id IN (SELECT id FROM s WHERE b = 2)", out var update);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True);
            Assert.That(update.SetClause.Clause, Is.EqualTo("a = 1"));
            Assert.That(update.FromClause.Clause, Is.Empty);
            Assert.That(update.WhereClause.Clause, Is.EqualTo("id IN (SELECT id FROM s WHERE b = 2)"));
        });
    }

    [Test]
    public void Update_WithAFrom_StillSplitsSetFromAndWhere()
    {
        var ok = UpdateBreakdown.TryParse("UPDATE u SET u.Total = (SELECT SUM(x) FROM s) FROM Users u WHERE u.Id = 1", out var update);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True);
            Assert.That(update.SetClause.Clause, Is.EqualTo("u.Total = (SELECT SUM(x) FROM s)"));
            Assert.That(update.FromClause.Clause, Is.EqualTo("Users u"));
            Assert.That(update.WhereClause.Clause, Is.EqualTo("u.Id = 1"));
        });
    }

    [Test]
    public void Update_WithATrailingSemicolon_LeavesItOutOfTheLastClause()
    {
        var ok = UpdateBreakdown.TryParse("UPDATE t SET a = 1;", out var update);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True);
            Assert.That(update.SetClause.Clause, Is.EqualTo("a = 1"));
        });
    }

    [Test]
    public void Delete_WithATrailingSemicolon_LeavesItOutOfTheLastClause()
    {
        var ok = DeleteBreakdown.TryParse("DELETE FROM Orders WHERE Id = 1;", out var delete);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True);
            Assert.That(delete.WhereClause.Clause, Is.EqualTo("Id = 1"));
        });
    }

    [Test]
    public void Update_WithoutASetClause_StillFails()
    {
        var ok = UpdateBreakdown.TryParse("UPDATE t WHERE id = 1", out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.False);
            Assert.That(error, Does.StartWith("Could not parse UPDATE statement."));
        });
    }
}
