using SqlTools.Breakdowns.SqlServer;

namespace SqlTools.SqlServer.Tests.SqlServer;

/// <summary>
/// #41: parameters referenced in parsed SQL are listed in <see cref="QueryBreakdown.ParameterList"/>.
/// </summary>
[TestFixture]
public class ParsedParameterTests
{
    private static string[] Names(QueryBreakdown query) => query.ParameterList.Select(p => p.Name).ToArray();

    [Test]
    public void Parse_ListsAParameterInTheWhereClause_WithNoValue()
    {
        var query = QueryBreakdown.Parse("SELECT o.OrderId FROM dbo.Orders o WHERE o.OrderDate >= @since");

        Assert.Multiple(() =>
        {
            Assert.That(Names(query), Is.EqualTo(new[] { "@since" }));
            Assert.That(query.ParameterList.Single().Value, Is.Null);
        });
    }

    [Test]
    public void Parse_ListsEachParameterOnce()
    {
        var query = QueryBreakdown.Parse("SELECT id FROM t WHERE a = @id OR b = @id ORDER BY id");

        Assert.That(Names(query), Is.EqualTo(new[] { "@id" }));
    }

    [Test]
    public void Parse_ListsParametersInCtes()
    {
        var query = QueryBreakdown.Parse(
            "WITH recent AS (SELECT id FROM orders WHERE region = @region) SELECT id FROM recent WHERE id > @min");

        Assert.That(Names(query), Is.EquivalentTo(new[] { "@region", "@min" }));
    }

    [Test]
    public void Parse_DoesNotListSystemVariables()
    {
        var query = QueryBreakdown.Parse("SELECT @@ROWCOUNT AS n, id FROM t WHERE id = @id");

        Assert.Multiple(() =>
        {
            Assert.That(Names(query), Is.EqualTo(new[] { "@id" }));
            Assert.That(query.Parameters.Keys, Is.EqualTo(new[] { "@id" }));
        });
    }

    [Test]
    public void Parse_NoParameters_ListsNone() =>
        Assert.That(QueryBreakdown.Parse("SELECT id FROM t WHERE id = 1").ParameterList, Is.Empty);

    [Test]
    public void AddParameter_AfterParse_GivesTheListedParameterItsValue()
    {
        var query = QueryBreakdown.Parse("SELECT id FROM t WHERE id = @id");

        query.AddParameter("@id", 5);

        Assert.Multiple(() =>
        {
            Assert.That(Names(query), Is.EqualTo(new[] { "@id" }));
            Assert.That(query.ParameterList.Single().Value, Is.EqualTo(5));
        });
    }
}
