using SqlTools.Query;

namespace SqlTools.SqlBreakdown.Tests.ExpressionTests;

[TestFixture]
public class ExpressionFactoryFilterTests : ExpressionTestsBase
{
    private static readonly string[] values = new[] { "FY2019", "FY2020", "FY2021", "FY2022" };
    private static readonly string[] monthListValues = new[] { "01-2020" };
    private static readonly string[] calendarRange = new[] { "01/01/2019", "01/01/2023" };

    private static IEnumerable<TestCaseData> FilterTestCases()
    {
        var dischargeDate = DateTime.Now.Date.AddMonths(1);
        var startOfCurrentMonth = new DateTime(dischargeDate.Year, dischargeDate.Month, 1);
        var startOfEndMonth = startOfCurrentMonth.AddMonths(3);
        yield return new TestCaseData(
            new Filter(2, FilterType.List, new object[] { "foo", "bar", "baz", 1234 }, Array.Empty<FilterCondition>(), DatePart.Continuous, false, 0, 0),
            "DEPT.NAME IN ('foo', 'bar', 'baz', 1234)"
        ).SetName("ListFilterContinuous_{m}");

        yield return new TestCaseData(
            new Filter(4, FilterType.List, values, Array.Empty<FilterCondition>(), DatePart.FiscalYear, false, 0, 0),
            "(DEPT.DISCHARGE_DATE >= '2018-07-01' AND DEPT.DISCHARGE_DATE < '2019-07-01') OR \n(DEPT.DISCHARGE_DATE >= '2019-07-01' AND DEPT.DISCHARGE_DATE < '2020-07-01') OR \n(DEPT.DISCHARGE_DATE >= '2020-07-01' AND DEPT.DISCHARGE_DATE < '2021-07-01') OR \n(DEPT.DISCHARGE_DATE >= '2021-07-01' AND DEPT.DISCHARGE_DATE < '2022-07-01')"
        ).SetName("DateListFilterFiscalYear_{m}");

        yield return new TestCaseData(
            new Filter(4, FilterType.List, monthListValues, Array.Empty<FilterCondition>(), DatePart.Month, false, 0, 0),
            "DEPT.DISCHARGE_DATE >= '2020-01-01' AND DEPT.DISCHARGE_DATE < '2020-02-01'"
        ).SetName("MonthListFilter_{m}");

        yield return new TestCaseData(
            new Filter(4, FilterType.Calendar, calendarRange, Array.Empty<FilterCondition>(), DatePart.Month, false, 0, 0),
            "DEPT.DISCHARGE_DATE >= '2019-01-01' AND DEPT.DISCHARGE_DATE < '2023-01-01'"
        ).SetName("CalendarFilter_{m}");

        yield return new TestCaseData(
            new Filter(4, FilterType.Timeframe, Array.Empty<object>(), Array.Empty<FilterCondition>(), DatePart.Month, false, 1, 3),
            $"DEPT.DISCHARGE_DATE >= '{startOfCurrentMonth:yyyy-MM-dd}' AND DEPT.DISCHARGE_DATE < '{startOfEndMonth:yyyy-MM-dd}'"
        ).SetName("TimeframeFilter_{m}");
    }

    [TestCaseSource(nameof(FilterTestCases))]
    public void ExpressionFactory_Filter_GeneratesCorrectSql(Filter filter, string expectedSql)
    {
        // Arrange
        var factory = new TestExpressionFactory();

        // Act
        var condition = factory.CreateBooleanExpression(filter);
        var result = condition.Accept(_sqlVisitor);

        // Assert
        Assert.That(result, Is.Not.Null);
        Assert.That(result, Is.Not.Empty);
        Assert.That(result, Is.EqualTo(expectedSql));
    }
}
