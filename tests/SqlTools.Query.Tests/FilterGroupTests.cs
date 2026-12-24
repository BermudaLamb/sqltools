namespace SqlTools.Query.Tests;

[TestFixture]
public class FilterGroupTests
{
    private static Filter Valid(int columnId) =>
        new(columnId, FilterType.List, [1], [], DatePart.Continuous, false, 0, 0);

    private static Filter Invalid(int columnId) =>
        new(columnId, FilterType.List, [], [], DatePart.Continuous, false, 0, 0);

    private static CalculationFilter ValidCalc(int columnId) =>
        new(columnId, [], [1], []);

    private static CalculationFilter InvalidCalc(int columnId) =>
        new(columnId, [], [], []);

    [Test]
    public void FilterGroup_Default_IsAndWithNoFilters()
    {
        var group = new FilterGroup();

        Assert.Multiple(() =>
        {
            Assert.That(group.LogicalOperator, Is.EqualTo(LogicalOperator.And));
            Assert.That(group.Filters, Is.Empty);
            Assert.That(group.IsValid(), Is.False);
        });
    }

    [Test]
    public void FilterGroup_DropsInvalidFilters_AndIsValidWhenOneRemains()
    {
        var group = new FilterGroup([Valid(1), Invalid(2)], LogicalOperator.Or);

        Assert.Multiple(() =>
        {
            Assert.That(group.LogicalOperator, Is.EqualTo(LogicalOperator.Or));
            Assert.That(group.Filters.Select(f => f.DataColumnId), Is.EqualTo(new[] { 1 }));
            Assert.That(group.IsValid(), Is.True);
        });
    }

    [Test]
    public void FilterGroup_Add_KeepsValidFiltersOnly_AsTheConstructorDoes()
    {
        var group = new FilterGroup(LogicalOperator.Or);
        group.Add(Valid(1));
        group.Add(Invalid(2));

        Assert.Multiple(() =>
        {
            Assert.That(group.LogicalOperator, Is.EqualTo(LogicalOperator.Or));
            Assert.That(group.Filters.Select(f => f.DataColumnId), Is.EqualTo(new[] { 1 }));
            Assert.That(group.IsValid(), Is.True);
            Assert.That(() => group.Add(null!), Throws.ArgumentNullException);
        });
    }

    [Test]
    public void FilterGroup_OnlyInvalidFilters_IsNotValid() =>
        Assert.That(new FilterGroup([Invalid(1)], LogicalOperator.And).IsValid(), Is.False);

    [Test]
    public void CalculationFilterGroup_Default_IsAndWithNoFilters()
    {
        var group = new CalculationFilterGroup();

        Assert.Multiple(() =>
        {
            Assert.That(group.LogicalOperator, Is.EqualTo(LogicalOperator.And));
            Assert.That(group.Filters, Is.Empty);
            Assert.That(group.GetValidFilters(), Is.Empty);
        });
    }

    [Test]
    public void CalculationFilterGroup_KeepsEveryFilter_ButGetValidFiltersSkipsInvalidOnes()
    {
        var group = new CalculationFilterGroup([ValidCalc(1), InvalidCalc(2)], LogicalOperator.Or);

        Assert.Multiple(() =>
        {
            Assert.That(group.LogicalOperator, Is.EqualTo(LogicalOperator.Or));
            Assert.That(group.Filters.Count(), Is.EqualTo(2));
            Assert.That(group.GetValidFilters().Select(f => f.DataColumnId), Is.EqualTo(new[] { 1 }));
        });
    }

    [Test]
    public void CalculationFilterGroup_GetValidFilters_HandlesNullFilters()
    {
        var group = new CalculationFilterGroup { Filters = null! };

        Assert.That(group.GetValidFilters(), Is.Empty);
    }

    [Test]
    public void CalculationFilterGroup_IsValid_OnlyWhenEveryFilterIsValid()
    {
        Assert.Multiple(() =>
        {
            Assert.That(new CalculationFilterGroup([ValidCalc(1)], LogicalOperator.And).IsValid(), Is.True);
            Assert.That(new CalculationFilterGroup([ValidCalc(1), InvalidCalc(2)], LogicalOperator.And).IsValid(), Is.False);
        });
    }

    // Unlike FilterGroup.IsValid, which needs at least one filter, a calculation group
    // with no filters counts as valid (All over nothing is true). Pinned as it is today.
    [Test]
    public void CalculationFilterGroup_IsValid_WithNoFilters_IsTrue() =>
        Assert.That(new CalculationFilterGroup().IsValid(), Is.True);

    [TestCase(LogicalOperator.And, true, " and ")]
    [TestCase(LogicalOperator.And, false, "and")]
    [TestCase(LogicalOperator.Or, true, " or ")]
    [TestCase(LogicalOperator.Or, false, "or")]
    public void LogicalOperator_ToSql(LogicalOperator op, bool withSpaces, string expected) =>
        Assert.That(op.ToSql(withSpaces), Is.EqualTo(expected));

    [Test]
    public void LogicalOperator_ToSql_SpacesByDefault() =>
        Assert.That(LogicalOperator.And.ToSql(), Is.EqualTo(" and "));

    [Test]
    public void LogicalOperator_ToSql_UnknownValue_IsBlank() =>
        Assert.That(((LogicalOperator)99).ToSql(false), Is.Empty);

    [TestCase(SortDirection.Asc, "ASC")]
    [TestCase(SortDirection.Desc, "DESC")]
    public void SortDirection_ToSql(SortDirection direction, string expected) =>
        Assert.That(direction.ToSql(), Is.EqualTo(expected));
}
