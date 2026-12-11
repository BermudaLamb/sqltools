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
