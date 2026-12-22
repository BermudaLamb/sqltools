using SqlTools.Breakdowns.PostgreSql;
using SqlTools.SqlBreakdown.Expressions.Literals;

namespace SqlTools.PostgreSql.Tests;

/// <summary>
/// #41: parameters referenced in parsed SQL are listed in <c>ParameterList</c>.
/// </summary>
[TestFixture]
public class ParsedParameterTests
{
    private static string[] Names(QueryBreakdown query) => query.ParameterList.Select(p => p.Name).ToArray();

    [Test]
    public void Parse_ListsPositionalParameters_Once()
    {
        var query = QueryBreakdown.Parse("SELECT id, name FROM users WHERE id = $1 OR parent_id = $1 OR owner_id = $2");

        Assert.Multiple(() =>
        {
            Assert.That(Names(query), Is.EquivalentTo(new[] { "$1", "$2" }));
            Assert.That(query.ParameterList.All(p => p.Value == null), Is.True);
        });
    }

    [Test]
    public void Parse_ListsNamedParameters_ButNotTypeCasts()
    {
        var query = QueryBreakdown.Parse("SELECT id, created_at::date AS day FROM users WHERE name = :name");

        Assert.That(Names(query), Is.EqualTo(new[] { ":name" }));
    }

    [Test]
    public void Parse_NoParameters_ListsNone() =>
        Assert.That(QueryBreakdown.Parse("SELECT id FROM users WHERE id = 1").ParameterList, Is.Empty);

    // #239: the clauses are read back with PostgreSQL's expression parser, through the base type too.
    [Test]
    public void GetSelectExpressions_ThroughTheBaseType_ReadsAPositionalParameter()
    {
        SqlTools.Breakdowns.SqlServer.QueryBreakdown query = QueryBreakdown.Parse("SELECT $1 FROM users");

        var expressions = query.GetSelectExpressions().ToList();

        Assert.That(expressions, Has.Count.EqualTo(1));
        Assert.That((expressions[0] as ParameterLiteralExpression)?.Value, Is.EqualTo("$1"));
    }
}
