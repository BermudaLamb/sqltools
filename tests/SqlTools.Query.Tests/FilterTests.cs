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
