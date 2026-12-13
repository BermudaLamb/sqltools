using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.SqlBreakdown.Tests.Utilities;

/// <summary><see cref="SqlUtils.GetParameterName"/> (#142).</summary>
[TestFixture]
public class ParameterNameTests
{
    [TestCase("Name", "Name")]
    [TestCase("[Name]", "Name")]
    [TestCase("\"name\"", "name")]
    [TestCase(" [Order Date] ", "Order_Date")]
    [TestCase("first-name", "first_name")]
    [TestCase("Id_2", "Id_2")]
    public void GetParameterName_GivesANameAParameterCanHave(string column, string expected)
    {
        Assert.That(SqlUtils.GetParameterName(column), Is.EqualTo(expected));
    }
}
