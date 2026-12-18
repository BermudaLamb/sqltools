using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.SqlBreakdown.Tests.Utilities;

/// <summary><see cref="TopLevelSql"/> (#142).</summary>
[TestFixture]
public class TopLevelSqlTests
{
    [TestCase("SELECT a FROM t", "FROM", 9)]
    [TestCase("select a from t", "FROM", 9)]
    [TestCase("SELECT (SELECT b FROM s) FROM t", "FROM", 25)]
    [TestCase("SELECT 'FROM' FROM t", "FROM", 14)]
    [TestCase("SELECT \"FROM\" FROM t", "FROM", 14)]
    [TestCase("SELECT [FROM] FROM t", "FROM", 14)]
    [TestCase("SELECT 'it''s FROM' FROM t", "FROM", 20)]
    [TestCase("SELECT $$it's FROM$$ FROM t", "FROM", 21)]
    [TestCase("SELECT q'[it's FROM]' FROM t", "FROM", 22)]
    [TestCase("SELECT a -- FROM x\nFROM t", "FROM", 19)]
    [TestCase("SELECT a /* FROM x */ FROM t", "FROM", 22)]
    [TestCase("SELECT FromDate FROM t", "FROM", 16)]
    [TestCase("SELECT @from FROM t", "FROM", 13)]
    [TestCase("SELECT a", "FROM", -1)]
    [TestCase("SELECT (a FROM", "FROM", -1)]
    public void IndexOfKeyword_FindsOnlyTheTopLevelWholeWord(string sql, string keyword, int expected)
    {
        Assert.That(TopLevelSql.IndexOfKeyword(sql, keyword), Is.EqualTo(expected));
    }

    [Test]
    public void IndexOfKeyword_FromAStart_SkipsEarlierOnes()
    {
        const string sql = "DELETE FROM a FROM b";

        Assert.That(TopLevelSql.IndexOfKeyword(sql, "FROM", 8), Is.EqualTo(14));
    }

    [TestCase("UPDATE t SET a = 1;", "UPDATE t SET a = 1")]
    [TestCase("UPDATE t SET a = 1 ; \r\n", "UPDATE t SET a = 1")]
    [TestCase("UPDATE t SET a = 1;;", "UPDATE t SET a = 1")]
    [TestCase("UPDATE t SET a = ';'", "UPDATE t SET a = ';'")]
    [TestCase("UPDATE t SET a = 1", "UPDATE t SET a = 1")]
    public void TrimTrailingSemicolons_RemovesOnlyTheClosingOnes(string sql, string expected)
    {
        Assert.That(TopLevelSql.TrimTrailingSemicolons(sql), Is.EqualTo(expected));
    }

    [Test]
    public void Split_AtTopLevelCommas_KeepsQuotedAndNestedCommas()
    {
        var parts = TopLevelSql.Split("1, 'x,y', COALESCE(a, b), [c,d], \"e,f\"", ',');

        Assert.That(parts, Is.EqualTo(new[] { "1", "'x,y'", "COALESCE(a, b)", "[c,d]", "\"e,f\"" }));
    }

    [TestCase("")]
    [TestCase("   ")]
    public void Split_EmptyText_GivesNoParts(string sql)
    {
        Assert.That(TopLevelSql.Split(sql, ','), Is.Empty);
    }
}
