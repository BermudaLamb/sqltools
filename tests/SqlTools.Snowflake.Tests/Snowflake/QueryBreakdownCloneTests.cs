using SqlTools.Breakdowns.Snowflake;

namespace SqlTools.SqlBreakdown.Tests.Snowflake;

/// <summary>
/// #138: Snowflake's <see cref="QueryBreakdown.Clone"/> hid the base method, so a clone made through
/// <see cref="ICloneable"/> skipped it.
/// </summary>
[TestFixture]
public class QueryBreakdownCloneTests
{
    [Test]
    public void Clone_ThroughICloneable_IsASnowflakeQueryBreakdown()
    {
        object clone = ((ICloneable)new QueryBreakdown("*", "USERS")).Clone();

        Assert.That(clone, Is.InstanceOf<QueryBreakdown>());
    }

    [Test]
    public void Clone_ThroughICloneable_CopiesTheClausesRatherThanSharingThem()
    {
        var original = new QueryBreakdown("ID, NAME", "USERS");
        original.WhereClause.Clause = "ACTIVE = 1";
        string? select = original.SelectClause.Clause;

        var clone = (QueryBreakdown)((ICloneable)original).Clone();
        clone.SelectClause.Clause = "COUNT(*)";
        clone.WhereClause.Clause = "ACTIVE = 0";

        Assert.Multiple(() =>
        {
            Assert.That(original.SelectClause.Clause, Is.EqualTo(select));
            Assert.That(original.WhereClause.Clause, Is.EqualTo("ACTIVE = 1"));
        });
    }
}
