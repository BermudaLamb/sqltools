using SqlTools.Breakdowns.SqlServer;
using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.SqlBreakdown.Tests.SqlServer;

/// <summary>
/// #138: <see cref="QueryBreakdown.Clone"/> hid the base method rather than overriding it, so a
/// clone made through <see cref="ICloneable"/> was shallow and shared its clauses with the original.
/// </summary>
[TestFixture]
public class QueryBreakdownCloneTests
{
    private static QueryBreakdown OrdersQuery() => new("ID, Name", "Orders", "Active = 1", "Name");

    [Test]
    public void Clone_ThroughICloneable_IsAQueryBreakdown()
    {
        object clone = ((ICloneable)OrdersQuery()).Clone();

        Assert.That(clone, Is.InstanceOf<QueryBreakdown>());
    }

    [Test]
    public void Clone_ThroughICloneable_CopiesTheClausesRatherThanSharingThem()
    {
        var original = OrdersQuery();
        var clone = (QueryBreakdown)((ICloneable)original).Clone();

        clone.SelectClause.Clause = "COUNT(*)";
        clone.FromClause.Clause = "Customers";
        clone.WhereClause.Clause = "Active = 0";
        clone.OrderByClause.Clause = "ID";

        Assert.Multiple(() =>
        {
            Assert.That(original.SelectClause.Clause, Is.EqualTo("ID, Name"));
            Assert.That(original.FromClause.Clause, Is.EqualTo("Orders"));
            Assert.That(original.WhereClause.Clause, Is.EqualTo("Active = 1"));
            Assert.That(original.OrderByClause.Clause, Is.EqualTo("Name"));
        });
    }

    [Test]
    public void Clone_ThroughTheBaseClass_IsAsDeepAsTheQueryBreakdownsOwn()
    {
        var original = OrdersQuery();
        SqlBreakdownBase asBase = original;

        var clone = (QueryBreakdown)asBase.Clone();
        clone.SelectClause.Clause = "COUNT(*)";

        Assert.That(original.SelectClause.Clause, Is.EqualTo("ID, Name"));
    }

    [Test]
    public void Clone_WithACte_CopiesTheCtesQueryToo()
    {
        var original = OrdersQuery();
        original.AddWithClause("Recent", new QueryBreakdown("ID", "Orders", "OrderDate > '2026-01-01'"));

        var clone = (QueryBreakdown)original.Clone();
        ((QueryBreakdown)clone.WithClauses[0].Query!).WhereClause.Clause = "1 = 0";

        // The CTE's query is cloned through ICloneable, which was shallow before #138.
        Assert.That(((QueryBreakdown)original.WithClauses[0].Query!).WhereClause.Clause, Is.EqualTo("OrderDate > '2026-01-01'"));
    }
}
