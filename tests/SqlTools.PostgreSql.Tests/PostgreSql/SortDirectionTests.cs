using SqlTools.Breakdowns.PostgreSql;
using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Expressions;

namespace SqlTools.PostgreSql.Tests.PostgreSql;

/// <summary>Each ORDER BY column has its own direction, ascending when none is given (#237).</summary>
[TestFixture]
[Category("Unit")]
public class SortDirectionTests
{
    [Test]
    public void Add_Columns_AreOrderedAsGiven()
    {
        var query = Query();
        query.OrderByClause.Add("a");
        query.OrderByClause.Add(" b ", SortDirection.Descending);
        query.OrderByClause.Add("c", SortDirection.Ascending);

        Assert.That(OneLine(query.GetSql()), Does.Contain("ORDER BY a, b DESC, c"));
    }

    [Test]
    public void Add_AfterText_FollowsIt()
    {
        var query = Query();
        query.OrderByClause.Clause = "a DESC";
        query.OrderByClause.Add("b");

        Assert.That(query.OrderByClause.Clause, Is.EqualTo("a DESC, b"));
    }

    [Test]
    public void Add_ToAParsedQuery_FollowsItsColumns()
    {
        var query = QueryBreakdown.Parse("SELECT id FROM t ORDER BY a");
        query.OrderByClause.Add("b", SortDirection.Descending);

        Assert.That(OneLine(query.GetSql()), Does.Contain("ORDER BY a, b DESC"));
    }

    [Test]
    public void Add_Blank_IsRefused() =>
        Assert.That(() => Query().OrderByClause.Add(" "), Throws.ArgumentException);

    [Test]
    public void AddOrderByExpression_Descending_AddsDescToThatColumnOnly()
    {
        var column = new GenericColumnExpression("id", "t");
        var plain = Query();
        plain.AddOrderByExpression(column);
        var query = Query();
        query.AddOrderByExpression(column, SortDirection.Descending, "newest first");
        query.AddOrderByExpression(column, SortDirection.Ascending);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.OrderByClause.Clause, Is.EqualTo($"{plain.OrderByClause.Clause} DESC, {plain.OrderByClause.Clause}"));
            Assert.That(query.OrderByClause.Comment, Does.Contain("newest first"));
        }
    }

    private static QueryBreakdown Query()
    {
        var query = new QueryBreakdown();
        query.SelectClause.Clause = "id";
        query.FromClause.Clause = "t";
        return query;
    }

    private static string OneLine(string sql) => string.Join(' ', sql.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
