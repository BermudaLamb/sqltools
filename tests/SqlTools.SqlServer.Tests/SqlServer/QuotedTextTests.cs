using SqlTools.Breakdowns.SqlServer;
using SqlTools.Statements.SqlServer;

namespace SqlTools.SqlBreakdown.Tests.SqlServer;

/// <summary>
/// #210: text in quotes keeps its spaces when the SQL around it is tidied.
/// </summary>
[TestFixture]
public class QuotedTextTests
{
    [TestCase("Name = 'a   b'")]
    [TestCase("Name = 'it''s   here'")]
    [TestCase("Name = 'a\t b'")]
    [TestCase("Path = 'C:\\' AND Name = 'a   b'")]
    [TestCase("[First   Name] = 1")]
    [TestCase("\"First   Name\" = 1")]
    public void Parse_KeepsQuotedText(string where) =>
        Assert.That(QueryBreakdown.Parse($"SELECT Id  FROM  T  WHERE  {where}").WhereClause.Clause, Is.EqualTo(where));

    [Test]
    public void Parse_KeepsALineBreakInAString() =>
        Assert.That(QueryBreakdown.Parse("SELECT Id FROM T WHERE Name = 'a  \n  b'").WhereClause.Clause, Is.EqualTo("Name = 'a  \n  b'"));

    [Test]
    public void NormalizeSqlPreservingComments_TidiesOutsideQuotes()
    {
        var sql = "  SELECT   'a   b',\n\t  Id  -- it's   the   key  \n  FROM   T  /* one \n   two */  ";

        Assert.That(new StatementParser().NormalizeSqlPreservingComments(sql),
            Is.EqualTo("SELECT 'a   b',\nId -- it's the key\nFROM T /* one\ntwo */"));
    }

    [Test]
    public void NormalizeSql_TidiesOutsideQuotes() =>
        Assert.That(new StatementParser().NormalizeSql("SELECT   'a   b'\n  FROM   T  -- all"), Is.EqualTo("SELECT 'a   b' FROM T"));
}
