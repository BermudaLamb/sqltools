using SqlTools.Breakdowns.SqlServer;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.Statements.SqlServer;

namespace SqlTools.SqlServer.Tests.SqlServer;

/// <summary>A clause set from text and read as text (#246).</summary>
[TestFixture]
[Category("Unit")]
public class ClauseTextTests
{
    [Test]
    public void AClause_IsReadAsItsText()
    {
        var query = new QueryBreakdown("a", "t", "a = 1");
        string where = query.WhereClause;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(where, Is.EqualTo("a = 1"));
            Assert.That($"{query.FromClause}", Is.EqualTo("t"));
            Assert.That(query.WhereClause == "a = 1", Is.True);
            Assert.That(string.IsNullOrEmpty(query.HavingClause), Is.True);
        }
    }

    [Test]
    public void AClauseWithNoText_IsEmptyAndNotNull()
    {
        var clause = new SqlClause { Clause = null };
        SqlClause? none = null;
        string? noText = none;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(clause.ToString(), Is.Empty);
            Assert.That(clause == null, Is.False);
            Assert.That(noText, Is.Null);
            Assert.That(SqlClause.FromString(null).Clause, Is.Empty);
        }
    }

    [Test]
    public void SelectAndGroupBy_SetFromText_AreListsOfColumns()
    {
        var query = new QueryBreakdown { SelectClause = "1, 2", GroupByClause = "1, 2, 3" };
        var clauses = new SqlClauses { SelectClause = "1, 2", GroupByClause = "1, 2, 3" };
        var parser = new StatementExpressionParser();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.SelectClause.GetExpressions(parser).Count(), Is.EqualTo(2));
            Assert.That(query.GroupByClause.GetExpressions(parser).Count(), Is.EqualTo(3));
            Assert.That(clauses.SelectClause.GetExpressions(parser).Count(), Is.EqualTo(2));
            Assert.That(clauses.GroupByClause.GetExpressions(parser).Count(), Is.EqualTo(3));
        }
    }

    [Test]
    public void SettingAClause_ReplacesItsComment_AndSettingItsText_KeepsIt()
    {
        var query = new QueryBreakdown("a", "t");
        query.WhereClause.Comment = "why";
        query.WhereClause.Clause = "a = 1";
        var kept = query.WhereClause.Comment;
        query.WhereClause = "a = 2";

        using (Assert.EnterMultipleScope())
        {
            Assert.That(kept, Is.EqualTo("why"));
            Assert.That(query.WhereClause.Comment, Is.Null);
        }
    }

    [Test]
    public void AClause_CanBeAddedTo()
    {
        var query = new QueryBreakdown("a", "t");
        query.SelectClause += ", b";
        query.OrderByClause = "a";
        query.OrderByClause.Add("b");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("a, b"));
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("a, b"));
        }
    }
}
