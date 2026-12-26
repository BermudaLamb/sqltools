using System.Globalization;
using SqlTools.Query;

namespace SqlTools.SqlBreakdown.Tests.ExpressionTests;

/// <summary>
/// A calendar filter reads its bounds the same way in every culture, whether they come as
/// <see cref="DateTime"/> values or as text, and writes the same SQL.
/// </summary>
[TestFixture]
public class CalendarFilterCultureTests : ExpressionTestsBase
{
    private const string Expected = "DEPT.DISCHARGE_DATE >= '2019-01-15' AND DEPT.DISCHARGE_DATE < '2023-02-01'";

    private string BuildIn(string culture, object[] bounds)
    {
        var saved = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            var filter = new Filter(4, FilterType.Calendar, bounds, Array.Empty<FilterCondition>(), DatePart.Month, false, 0, 0);
            return new TestExpressionFactory().CreateBooleanExpression(filter).Accept(_sqlVisitor);
        }
        finally
        {
            CultureInfo.CurrentCulture = saved;
        }
    }

    [TestCase("en-US")]
    [TestCase("de-DE")]
    [TestCase("fi-FI")]
    [TestCase("th-TH")]
    [TestCase("tr-TR")]
    public void CalendarFilter_WithDateTimeBounds_IsTheSameInEveryCulture(string culture) =>
        Assert.That(BuildIn(culture, [new DateTime(2019, 1, 15), new DateTime(2023, 2, 1)]), Is.EqualTo(Expected));

    [TestCase("en-US")]
    [TestCase("de-DE")]
    [TestCase("fi-FI")]
    [TestCase("th-TH")]
    [TestCase("tr-TR")]
    public void CalendarFilter_WithTextBounds_IsTheSameInEveryCulture(string culture) =>
        Assert.That(BuildIn(culture, ["2019-01-15", "2023-02-01"]), Is.EqualTo(Expected));
}
