namespace SqlTools.Query.Tests;

[TestFixture]
public class FilterTests
{
    private static Filter Make(
        IEnumerable<object>? values = null,
        IEnumerable<FilterCondition>? conditions = null,
        int offset = 0,
        int count = 0) =>
        new(7, FilterType.List, values ?? [], conditions ?? [], DatePart.Year, false, offset, count);

    private static FilterCondition Condition(params object[] values) =>
        new() { Operator = FilterOperator.GreaterThan, Values = values, LogicalOperator = LogicalOperator.And };

    [Test]
    public void Constructor_KeepsEveryArgument()
    {
        var filter = new Filter(3, FilterType.Timeframe, ["a"], [Condition(1)], DatePart.Month, true, -2, 5);

        Assert.Multiple(() =>
        {
            Assert.That(filter.DataColumnId, Is.EqualTo(3));
            Assert.That(filter.FilterType, Is.EqualTo(FilterType.Timeframe));
            Assert.That(filter.Values, Is.EqualTo(new object[] { "a" }));
            Assert.That(filter.Conditions.Count(), Is.EqualTo(1));
            Assert.That(filter.DatePart, Is.EqualTo(DatePart.Month));
            Assert.That(filter.ListUseNotIn, Is.True);
            Assert.That(filter.DateTimeFrameOffset, Is.EqualTo(-2));
            Assert.That(filter.DateTimeFrameCount, Is.EqualTo(5));
        });
    }

    [Test]
    public void Constructor_DropsConditionsWithNoValues()
    {
        var filter = Make(conditions: [Condition(1), Condition(), new FilterCondition { Values = null }]);

        Assert.That(filter.Conditions.Count(), Is.EqualTo(1));
    }

    [Test]
    public void IsValid_NoValuesConditionsOrTimeframe_IsFalse() =>
        Assert.That(Make().IsValid(), Is.False);

    [Test]
    public void IsValid_OnlyEmptyConditions_IsFalse() =>
        Assert.That(Make(conditions: [Condition()]).IsValid(), Is.False);

    [Test]
    public void IsValid_WithValues_IsTrue() =>
        Assert.That(Make(values: [1]).IsValid(), Is.True);

    [Test]
    public void IsValid_WithAValidCondition_IsTrue() =>
        Assert.That(Make(conditions: [Condition("x")]).IsValid(), Is.True);

    [TestCase(1, 0)]
    [TestCase(0, -1)]
    [TestCase(-3, 2)]
    public void IsValid_WithATimeframe_IsTrue(int offset, int count) =>
        Assert.That(Make(offset: offset, count: count).IsValid(), Is.True);

    [Test]
    public void FilterCondition_IsValid_NeedsAtLeastOneValue()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Condition(1).IsValid(), Is.True);
            Assert.That(Condition().IsValid(), Is.False);
            Assert.That(new FilterCondition().IsValid(), Is.False);
        });
    }

    private static object[] Parts(Filter f) =>
        [f.DataColumnId, f.FilterType, string.Join("|", f.Values), f.DatePart, f.ListUseNotIn, f.DateTimeFrameOffset, f.DateTimeFrameCount, f.IsValid()];

    [Test]
    public void ShortForms_SetOnlyWhatTheyNeed()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Parts(Filter.In(1, "a", 2)), Is.EqualTo(new object[] { 1, FilterType.List, "a|2", DatePart.Continuous, false, 0, 0, true }));
            // 0 is a value here, not DatePart.Continuous.
            Assert.That(Parts(Filter.In(1, 0)), Is.EqualTo(new object[] { 1, FilterType.List, "0", DatePart.Continuous, false, 0, 0, true }));
            Assert.That(Parts(Filter.NotIn(1, "a")), Is.EqualTo(new object[] { 1, FilterType.List, "a", DatePart.Continuous, true, 0, 0, true }));
            Assert.That(Parts(Filter.InPeriods(1, DatePart.Year, "2025", 2026)), Is.EqualTo(new object[] { 1, FilterType.List, "2025|2026", DatePart.Year, false, 0, 0, true }));
            Assert.That(Parts(Filter.DateRange(1, "2026-01-01", "2026-04-01")),
                Is.EqualTo(new object[] { 1, FilterType.Calendar, "2026-01-01|2026-04-01", DatePart.Continuous, false, 0, 0, true }));
            Assert.That(Parts(Filter.Timeframe(1, DatePart.Month, -3, 3)), Is.EqualTo(new object[] { 1, FilterType.Timeframe, "", DatePart.Month, false, -3, 3, true }));
        });
    }

    // A filter with no values is dropped from its group, which would return more rows than were asked for.
    [Test]
    public void ShortForms_RefuseAFilterThatWouldDoNothing()
    {
        Assert.Multiple(() =>
        {
            Assert.That(() => Filter.In(1), Throws.ArgumentException);
            Assert.That(() => Filter.In(1, null!), Throws.ArgumentNullException);
            Assert.That(() => Filter.NotIn(1, "a", null!), Throws.ArgumentException);
            Assert.That(() => Filter.In(1, new[] { 1, 2 }), Throws.ArgumentException.With.Message.Contains("one by one"), "An int[] is one value");
            Assert.That(() => Filter.InPeriods(1, DatePart.Year), Throws.ArgumentException);
            Assert.That(() => Filter.InPeriods(1, DatePart.Continuous, 2026), Throws.ArgumentException);
            Assert.That(() => Filter.DateRange(1, "", "2026-04-01"), Throws.ArgumentException);
            Assert.That(() => Filter.DateRange(1, "2026-01-01", null!), Throws.ArgumentNullException);
            Assert.That(() => Filter.Timeframe(1, DatePart.Month, -3, 0), Throws.TypeOf<ArgumentOutOfRangeException>());
        });
    }

    [Test]
    public void CalculationFilter_IsAConditionsFilterWithItsAliases()
    {
        var filter = new CalculationFilter(9, ["v1"], [], [Condition(5)]);

        Assert.Multiple(() =>
        {
            Assert.That(filter.DataColumnId, Is.EqualTo(9));
            Assert.That(filter.AliasedDataColumnIds, Is.EqualTo(new[] { "v1" }));
            Assert.That(filter.FilterType, Is.EqualTo(FilterType.Conditions));
            Assert.That(filter.DatePart, Is.EqualTo(DatePart.Continuous));
            Assert.That(filter.ListUseNotIn, Is.False);
            Assert.That(filter.IsValid(), Is.True);
        });
    }
}
