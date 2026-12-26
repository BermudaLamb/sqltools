using System.Text.Json;
using System.Text.Json.Serialization;

namespace SqlTools.Query.Tests;

[TestFixture]
public class QueryConfigTests
{
    // How the playground's Builder sends QueryConfig (CA1869: one instance, reused).
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private static Filter Valid(int columnId) =>
        new(columnId, FilterType.List, [1], [], DatePart.Continuous, false, 0, 0);

    private static Filter Invalid(int columnId) =>
        new(columnId, FilterType.List, [], [], DatePart.Continuous, false, 0, 0);

    private static Row Row(int columnId) => new() { DataColumnId = columnId, ColumnAlias = $"c{columnId}" };

    [Test]
    public void Default_IsEmpty()
    {
        var config = new QueryConfig();

        Assert.Multiple(() =>
        {
            Assert.That(config.Rows, Is.Empty);
            Assert.That(config.Values, Is.Empty);
            Assert.That(config.FilterGroups, Is.Empty);
            Assert.That(config.WithTotals, Is.False);
            Assert.That(config.RowLimit, Is.Zero);
            Assert.That(config.GetAllColumnIds(), Is.Empty);
        });
    }

    /// <summary>#256: one step at a time, a config ends up the same as one given every part at once.</summary>
    [Test]
    public void Steps_MakeTheSameConfigAsTheConstructor()
    {
        var steps = new QueryConfig();
        steps.Rows.Add(new Row(2, "Region", SortDirection.Desc));
        steps.Values.Add(new Value("Total", "SUM({3})", 3));
        var filters = new FilterGroup(LogicalOperator.Or);
        steps.FilterGroups.Add(filters);
        filters.Add(Filter.In(2, "East"));
        steps.RowLimit = 10;

        var whole = new QueryConfig(
            [new FilterGroup([new Filter(2, FilterType.List, ["East"], [], DatePart.Continuous, false, 0, 0)], LogicalOperator.Or)],
            [new Row { DataColumnId = 2, ColumnAlias = "Region", sortDirection = SortDirection.Desc }],
            [new Value("Total", "SUM({3})", [3], [], [])],
            withTotals: false,
            rowLimit: 10);

        Assert.Multiple(() =>
        {
            Assert.That(JsonSerializer.Serialize(steps, WebJson), Is.EqualTo(JsonSerializer.Serialize(whole, WebJson)));
            Assert.That(steps.GetAllColumnIds(), Is.EquivalentTo(new[] { 2, 3 }));
        });
    }

    [Test]
    public void AListGivenAsAnArray_CanStillBeAddedTo()
    {
        var config = new QueryConfig { Rows = new[] { Row(1) }, Values = Array.Empty<Value>() };
        config.Rows.Add(Row(2));
        config.Values.Add(new Value("n", "COUNT(*)"));

        Assert.Multiple(() =>
        {
            Assert.That(config.Rows, Has.Count.EqualTo(2));
            Assert.That(config.Values, Has.Count.EqualTo(1));
            Assert.That(() => config.Rows = null!, Throws.ArgumentNullException);
        });
    }

    [Test]
    public void Constructor_KeepsArguments_AndDropsGroupsWithNoValidFilter()
    {
        var config = new QueryConfig(
            [new FilterGroup([Valid(1)], LogicalOperator.And), new FilterGroup([Invalid(2)], LogicalOperator.And)],
            [Row(3)],
            [new Value()],
            withTotals: true,
            rowLimit: 50);

        Assert.Multiple(() =>
        {
            Assert.That(config.FilterGroups.Count(), Is.EqualTo(1));
            Assert.That(config.Rows.Count(), Is.EqualTo(1));
            Assert.That(config.Values.Count(), Is.EqualTo(1));
            Assert.That(config.WithTotals, Is.True);
            Assert.That(config.RowLimit, Is.EqualTo(50));
        });
    }

    [Test]
    public void GetAllColumnIds_CollectsRowsValuesAndFilters_WithoutDuplicates()
    {
        var group = new CalculationFilterGroup([new CalculationFilter(12, [], [1], [])], LogicalOperator.And);
        var value = new Value("total", "SUM", [10, 11], [], [group]);
        var config = new QueryConfig(
            [new FilterGroup([Valid(13), Valid(3)], LogicalOperator.And)],
            [Row(3), Row(10)],
            [value],
            withTotals: false,
            rowLimit: 0);

        // Filters is settable, so a group can gain an invalid filter after Value kept it, and
        // GetAllColumnIds goes through GetValidFilters, so 99 isn't referenced.
        group.Filters = [.. group.Filters, new CalculationFilter(99, [], [], [])];

        Assert.That(config.GetAllColumnIds(), Is.EquivalentTo(new[] { 10, 11, 12, 3, 13 }));
    }

    // Value keeps a calculation group only when every filter in it is valid, so one
    // invalid filter drops the whole group, its valid filters included. FilterGroup,
    // by contrast, drops only the invalid filter. Pinned as it is today.
    [Test]
    public void Value_DropsAWholeCalculationGroup_WhenAnyFilterInItIsInvalid()
    {
        var mixed = new CalculationFilterGroup([new CalculationFilter(12, [], [1], []), new CalculationFilter(99, [], [], [])], LogicalOperator.And);

        var value = new Value("total", "SUM", [10], [], [mixed]);

        Assert.That(value.FilterGroups, Is.Empty);
    }

    [Test]
    public void Value_Default_IsEmpty()
    {
        var value = new Value();

        Assert.Multiple(() =>
        {
            Assert.That(value.ColumnAlias, Is.Empty);
            Assert.That(value.Calculation, Is.Empty);
            Assert.That(value.CalculationDataColumnIds, Is.Empty);
            Assert.That(value.AliasedIds, Is.Empty);
            Assert.That(value.FilterGroups, Is.Empty);
        });
    }

    [Test]
    public void Value_Constructor_KeepsArguments_AndDropsInvalidGroups()
    {
        var invalid = new CalculationFilterGroup([new CalculationFilter(2, [], [], [])], LogicalOperator.And);
        var valid = new CalculationFilterGroup([new CalculationFilter(1, [], [1], [])], LogicalOperator.Or);

        var value = new Value("alias", "AVG", [4], ["a"], [valid, invalid]);

        Assert.Multiple(() =>
        {
            Assert.That(value.ColumnAlias, Is.EqualTo("alias"));
            Assert.That(value.Calculation, Is.EqualTo("AVG"));
            Assert.That(value.CalculationDataColumnIds, Is.EqualTo(new[] { 4 }));
            Assert.That(value.AliasedIds, Is.EqualTo(new[] { "a" }));
            Assert.That(value.FilterGroups.Single(), Is.SameAs(valid));
        });
    }

    [Test]
    public void Value_Constructor_TreatsNullListsAsEmpty()
    {
        var value = new Value("a", "SUM", null!, null!, null!);

        Assert.Multiple(() =>
        {
            Assert.That(value.CalculationDataColumnIds, Is.Empty);
            Assert.That(value.AliasedIds, Is.Empty);
            Assert.That(value.FilterGroups, Is.Empty);
        });
    }

    [Test]
    public void ColumnQueryConfig_KeepsAValidFilter_AndDropsAnInvalidOne()
    {
        var kept = new ColumnQueryConfig(1, DatePart.Month, Valid(1), 10);
        var dropped = new ColumnQueryConfig(1, DatePart.Day, Invalid(1), 0);
        var none = new ColumnQueryConfig(1, DatePart.Day, null, 0);

        Assert.Multiple(() =>
        {
            Assert.That(kept.Filter, Is.Not.Null);
            Assert.That(kept.DataColumnId, Is.EqualTo(1));
            Assert.That(kept.DatePart, Is.EqualTo(DatePart.Month));
            Assert.That(kept.RowLimit, Is.EqualTo(10));
            Assert.That(dropped.Filter, Is.Null);
            Assert.That(none.Filter, Is.Null);
        });
    }

    [Test]
    public void Row_SortsAscendingByDefault()
    {
        var row = new Row();

        Assert.Multiple(() =>
        {
            Assert.That(row.sortDirection, Is.EqualTo(SortDirection.Asc));
            Assert.That(row.ColumnAlias, Is.Empty);
        });
    }

    [Test]
    public void SqlResponse_KeepsSqlAndParameters()
    {
        var response = new SqlResponse("SELECT 1", [new KeyValuePair<string, object>("@p", 1)]);

        Assert.Multiple(() =>
        {
            Assert.That(response.SqlQuery, Is.EqualTo("SELECT 1"));
            Assert.That(response.Parameters.Single().Key, Is.EqualTo("@p"));
        });
    }

    // The playground's Builder sends QueryConfig as JSON, so its shape is part of the contract.
    [Test]
    public void Json_RoundTrips_ThroughTheConstructors()
    {
        const string json = """
            {
              "rows": [ { "dataColumnId": 1, "columnAlias": "Region", "datePart": "Continuous", "sortDirection": "Desc" } ],
              "values": [ { "columnAlias": "Total", "calculation": "SUM", "calculationDataColumnIds": [2], "aliasedIds": [], "filterGroups": [] } ],
              "filterGroups": [
                { "logicalOperator": "Or", "filters": [
                  { "dataColumnId": 3, "filterType": "List", "values": ["East"], "conditions": [], "datePart": "Continuous", "listUseNotIn": false, "dateTimeFrameOffset": 0, "dateTimeFrameCount": 0 },
                  { "dataColumnId": 4, "filterType": "List", "values": [], "conditions": [], "datePart": "Continuous", "listUseNotIn": false, "dateTimeFrameOffset": 0, "dateTimeFrameCount": 0 }
                ] }
              ],
              "withTotals": true,
              "rowLimit": 25
            }
            """;

        var config = JsonSerializer.Deserialize<QueryConfig>(json, WebJson)!;

        Assert.Multiple(() =>
        {
            Assert.That(config.Rows.Single().sortDirection, Is.EqualTo(SortDirection.Desc));
            Assert.That(config.Values.Single().CalculationDataColumnIds, Is.EqualTo(new[] { 2 }));
            Assert.That(config.FilterGroups.Single().LogicalOperator, Is.EqualTo(LogicalOperator.Or));
            Assert.That(config.FilterGroups.Single().Filters.Single().DataColumnId, Is.EqualTo(3));
            Assert.That(config.WithTotals, Is.True);
            Assert.That(config.RowLimit, Is.EqualTo(25));
            Assert.That(config.GetAllColumnIds(), Is.EquivalentTo(new[] { 1, 2, 3 }));
        });
    }
}
