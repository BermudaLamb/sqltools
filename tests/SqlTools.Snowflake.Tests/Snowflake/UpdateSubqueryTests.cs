using SqlTools.Breakdowns.Snowflake;

namespace SqlTools.Snowflake.Tests.Snowflake;

/// <summary>#142: Snowflake's UPDATE splits at its own keywords, as SQL Server's does.</summary>
[TestFixture]
public class UpdateSubqueryTests
{
    [Test]
    public void Update_WithASubqueryInSet_KeepsItInTheSet()
    {
        var ok = UpdateBreakdown.TryParse("UPDATE t SET a = (SELECT MAX(x) FROM s) WHERE id = 1", out var update);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True);
            Assert.That(update.SetClause.Clause, Is.EqualTo("a = (SELECT MAX(x) FROM s)"));
            Assert.That(update.FromClause.Clause, Is.Empty);
            Assert.That(update.WhereClause.Clause, Is.EqualTo("id = 1"));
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
}
