using SqlTools.Breakdowns.Snowflake;

namespace SqlTools.Snowflake.Tests.Snowflake;

/// <summary>
/// #41: parameters referenced in parsed SQL are listed in <c>ParameterList</c>.
/// </summary>
[TestFixture]
public class ParsedParameterTests
{
    private static string[] Names(QueryBreakdown query) => query.ParameterList.Select(p => p.Name).ToArray();

    [Test]
    public void Parse_ListsANamedParameter_Once_WithNoValue()
    {
        var query = QueryBreakdown.Parse("SELECT ID, NAME FROM USERS WHERE ID = :id OR PARENT_ID = :id");

        Assert.Multiple(() =>
        {
            Assert.That(Names(query), Is.EqualTo(new[] { ":id" }));
            Assert.That(query.ParameterList.Single().Value, Is.Null);
        });
    }

    [Test]
    public void Parse_DoesNotListTypeCasts()
    {
        var query = QueryBreakdown.Parse("SELECT ID, CREATED::DATE AS DAY FROM USERS WHERE ID = :id");

        Assert.That(Names(query), Is.EqualTo(new[] { ":id" }));
    }

    [Test]
    public void Parse_ListsParametersInCtes()
    {
        var query = QueryBreakdown.Parse(
            "WITH RECENT AS (SELECT ID FROM ORDERS WHERE REGION = :region) SELECT ID FROM RECENT WHERE ID > :min");

        Assert.That(Names(query), Is.EquivalentTo(new[] { ":region", ":min" }));
    }

    [Test]
    public void Parse_InSqlServerMode_ListsTheSqlServerParameters()
    {
        var query = QueryBreakdown.Parse("SELECT id FROM t WHERE id = @id", isMicrosoftSql: true);

        Assert.That(Names(query), Is.EqualTo(new[] { "@id" }));
    }
}
