using SqlTools.Breakdowns.PostgreSql;
using SqlTools.SqlBreakdown.Expressions;

namespace SqlTools.PostgreSql.Tests.PostgreSql;

/// <summary>Each parameter of a query has one number, whatever adds it (#240).</summary>
[TestFixture]
[Category("Unit")]
public class ParameterNumberTests
{
    private static Expression Equal(string column, string parameter)
        => new GenericColumnExpression(column, "t") == new ParameterExpression(parameter);

    [Test]
    public void AddWhereExpression_TwoParameters_HaveTheirOwnNumbers()
    {
        var query = new QueryBreakdown("id", "t");
        query.AddWhereExpression(Equal("a", "x"));
        query.AddWhereExpression(Equal("b", "y"));
        query.AddWhereExpression(Equal("c", "x"));

        Assert.That(query.WhereClause.Clause, Does.Contain("= $1").And.Contain("= $2").And.EndWith("= $1"));
    }

    [Test]
    public void AddWhereExpression_ParsedQueryWithParameters_GoesOnFromItsHighestNumber()
    {
        var query = QueryBreakdown.Parse("SELECT id FROM t WHERE a = $1 AND b = $3 AND c = '$9'");
        query.AddWhereExpression(Equal("d", "x"));

        Assert.That(query.WhereClause.Clause, Does.EndWith("= $4"));
    }

    [Test]
    public void AddParameter_BeforeOrAfterItsCondition_HasTheSameNumber()
    {
        var query = new QueryBreakdown("id", "t");
        query.AddParameter("x", 10);
        query.AddParameter("y", 20);
        query.AddWhereExpression(Equal("b", "y"));
        query.AddWhereExpression(Equal("c", "z"));
        query.AddParameter("z", 30);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.WhereClause.Clause, Does.Contain("= $2").And.EndWith("= $3"));
            Assert.That(query.Parameters["$2"], Is.EqualTo(20));
            Assert.That(query.Parameters["$3"], Is.EqualTo(30));
        }
    }
}
