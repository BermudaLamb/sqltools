using SqlTools.Breakdowns.Snowflake;

namespace SqlTools.SqlBreakdown.Tests.Snowflake;

/// <summary>
/// #210: text in quotes keeps its spaces, and a backslash escapes a quote.
/// </summary>
[TestFixture]
public class QuotedTextTests
{
    [TestCase("NAME = 'a   b'")]
    [TestCase("NAME = 'it\\'s   here'")]
    public void Parse_KeepsQuotedText(string where) =>
        Assert.That(QueryBreakdown.Parse($"SELECT ID  FROM  T  WHERE  {where}").WhereClause.Clause, Is.EqualTo(where));
}
