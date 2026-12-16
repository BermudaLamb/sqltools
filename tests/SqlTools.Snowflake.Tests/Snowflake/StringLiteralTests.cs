using SqlTools.Breakdowns.Snowflake;
using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Expressions.Literals;

namespace SqlTools.Snowflake.Tests.Snowflake;

/// <summary>A text value can't end its own string (#240).</summary>
[TestFixture]
[Category("Unit")]
public class StringLiteralTests
{
    [TestCase("O'Brien", "'O''Brien'")]
    [TestCase(@"C:\", @"'C:\\'")]
    [TestCase(@"\' OR 1=1 --", @"'\\'' OR 1=1 --'")]
    public void AddWhereExpression_TextWithAQuoteOrBackslash_IsEscaped(string value, string expected)
    {
        var query = new QueryBreakdown("ID", "T");
        query.AddWhereExpression(new GenericColumnExpression("NAME", "T") == new StringLiteralExpression(value));

        Assert.That(query.WhereClause.Clause, Does.EndWith($"= {expected}"));
    }
}
