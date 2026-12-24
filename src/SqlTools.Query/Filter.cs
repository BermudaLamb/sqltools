using System.Text.Json.Serialization;

namespace SqlTools.Query;

/// <summary>
/// Represents a filter criteria for querying data with support for various filter types including lists, date ranges, and timeframes.
/// Filters can be applied to specific data columns and support different date granularities.
/// </summary>
public class Filter
{
    /// <summary>
    /// Gets the identifier of the data column to which this filter applies.
    /// </summary>
    public int DataColumnId { get; }

    /// <summary>
    /// Gets the type of filter being applied (e.g., List, Calendar, Timeframe).
    /// </summary>
    public FilterType FilterType { get; }

    /// <summary>
    /// Gets the collection of values to filter by. The interpretation depends on the <see cref="FilterType"/>.
    /// </summary>
    public IEnumerable<object> Values { get; }

    /// <summary>
    /// Gets the collection of filter conditions that define complex filtering logic.
    /// Only valid conditions are retained.
    /// </summary>
    public IEnumerable<FilterCondition> Conditions { get; }

    /// <summary>
    /// Gets the date granularity part for date-based filtering (e.g., Year, Month, Day, FiscalYear).
    /// </summary>
    public DatePart DatePart { get; }

    /// <summary>
    /// Gets a value indicating whether to use NOT IN instead of IN for list-type filters.
    /// Only applies when <see cref="FilterType"/> is List.
    /// </summary>
    public bool ListUseNotIn { get; }

    /// <summary>
    /// Gets the offset from the current time for timeframe-based filters.
    /// Used in conjunction with <see cref="DateTimeFrameCount"/> to define relative time periods.
    /// </summary>
    public int DateTimeFrameOffset { get; }

    /// <summary>
    /// Gets the zero-based number of time increments from the offset.
    /// A value of 0 means current period, -1 means one period backward, and 1 means one period forward.
    /// The unit (year, month, day, etc.) is determined by the <see cref="DatePart"/> property.
    /// </summary>
    public int DateTimeFrameCount { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="Filter"/> class with the specified filter criteria.
    /// </summary>
    /// <param name="dataColumnId">The identifier of the data column to filter.</param>
    /// <param name="filterType">The type of filter to apply.</param>
    /// <param name="values">The collection of values for the filter.</param>
    /// <param name="conditions">The collection of filter conditions (invalid conditions are automatically removed).</param>
    /// <param name="datePart">The date granularity for date-based filtering.</param>
    /// <param name="listUseNotIn">Whether to use NOT IN for list filters; false to use IN.</param>
    /// <param name="dateTimeFrameOffset">The offset from current time for timeframe filters.</param>
    /// <param name="dateTimeFrameCount">The number of time increments from the offset (0 = current, negative = past, positive = future).</param>
    [JsonConstructor]
    public Filter(int dataColumnId, FilterType filterType, IEnumerable<object> values, IEnumerable<FilterCondition> conditions, DatePart datePart, bool listUseNotIn, int dateTimeFrameOffset, int dateTimeFrameCount)
    {
        // #118: a missing list is an ArgumentNullException here, not a NullReferenceException later.
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(conditions);
        DataColumnId = dataColumnId;
        FilterType = filterType;
        Values = values;
        Conditions = conditions.Where(x => x.IsValid()).ToList();
        DatePart = datePart;
        ListUseNotIn = listUseNotIn;
        DateTimeFrameOffset = dateTimeFrameOffset;
        DateTimeFrameCount = dateTimeFrameCount;
    }

    /// <summary>Keeps the rows whose column is one of the values.</summary>
    /// <param name="dataColumnId">The identifier of the data column to filter.</param>
    /// <param name="values">The values, at least one.</param>
    public static Filter In(int dataColumnId, params object[] values) =>
        new(dataColumnId, FilterType.List, Checked(values), [], DatePart.Continuous, false, 0, 0);

    /// <summary>Keeps the rows whose column is none of the values.</summary>
    /// <param name="dataColumnId">The identifier of the data column to filter.</param>
    /// <param name="values">The values, at least one.</param>
    public static Filter NotIn(int dataColumnId, params object[] values) =>
        new(dataColumnId, FilterType.List, Checked(values), [], DatePart.Continuous, true, 0, 0);

    /// <summary>Keeps the rows whose date is in one of the periods.</summary>
    /// <param name="dataColumnId">The identifier of the date column to filter.</param>
    /// <param name="datePart">The kind of period: Year, Month, FiscalYear or FiscalQuarter.</param>
    /// <param name="periods">The periods, at least one: 2026 for a year, 05-2026 for a month, FY2026 for a fiscal year and FY2026-Q1 for a fiscal quarter.</param>
    public static Filter InPeriods(int dataColumnId, DatePart datePart, params object[] periods) =>
        new(dataColumnId, FilterType.List, Checked(periods), [], Period(datePart), false, 0, 0);

    /// <summary>Keeps the rows whose date is from the start up to the end, which isn't included.</summary>
    /// <param name="dataColumnId">The identifier of the date column to filter.</param>
    /// <param name="start">The first date, such as 2026-01-01.</param>
    /// <param name="end">The date to stop before, such as 2026-04-01.</param>
    public static Filter DateRange(int dataColumnId, string start, string end)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(start);
        ArgumentException.ThrowIfNullOrWhiteSpace(end);
        return new(dataColumnId, FilterType.Calendar, [start, end], [], DatePart.Continuous, false, 0, 0);
    }

    /// <summary>Keeps the rows whose date is in a run of periods, counted from the current one.</summary>
    /// <param name="dataColumnId">The identifier of the date column to filter.</param>
    /// <param name="datePart">The kind of period: Day, Month, Year or FiscalYear.</param>
    /// <param name="offset">Where the run starts: 0 is the current period, and -3 is three periods ago.</param>
    /// <param name="count">How many periods it covers; a negative count goes back from the start.</param>
    public static Filter Timeframe(int dataColumnId, DatePart datePart, int offset, int count)
    {
        ArgumentOutOfRangeException.ThrowIfZero(count);
        return new(dataColumnId, FilterType.Timeframe, [], [], Period(datePart), false, offset, count);
    }

    // A filter with no values is dropped from its group, so the query would quietly return more rows; and a
    // list given as one value, such as an int[], would be read as a single value.
    private static object[] Checked(object[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Length == 0)
        {
            throw new ArgumentException("Give the filter at least one value.", nameof(values));
        }

        if (Array.Exists(values, v => v is null))
        {
            throw new ArgumentException("A filter value can't be null: no row is equal to NULL.", nameof(values));
        }

        if (Array.Exists(values, v => v is System.Collections.IEnumerable and not string))
        {
            throw new ArgumentException("Give the values one by one, or as an object[].", nameof(values));
        }

        return values;
    }

    private static DatePart Period(DatePart datePart) => datePart != DatePart.Continuous
        ? datePart
        : throw new ArgumentException("Continuous isn't a kind of period. Use one such as DatePart.Month.", nameof(datePart));

    /// <summary>
    /// Determines whether this filter has valid criteria that can be applied.
    /// A filter is valid if it has values, conditions, or non-default timeframe settings.
    /// </summary>
    /// <returns>
    /// <c>true</c> if the filter has values, conditions, or timeframe settings; otherwise, <c>false</c>.
    /// </returns>
    public bool IsValid()
    {
        return (Values != null && Values.Any()) || (Conditions != null && Conditions.Any()) || (DateTimeFrameCount != default || DateTimeFrameOffset != default);
    }
}
