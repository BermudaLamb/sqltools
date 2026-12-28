namespace SqlTools.SqlBreakdown.Utilities;

/// <summary>
/// SQL filtering helper methods.
/// </summary>
public static partial class SqlUtils
{
    /// <summary>
    /// Gets a filter value string for date range filtering.
    /// </summary>
    /// <param name="startDate">The start date.</param>
    /// <param name="endDate">The end date.</param>
    /// <returns>A comma-separated string of dates.</returns>
    public static string GetFilterValueForBetweenDates(DateTime startDate, DateTime endDate)
    {
        if (startDate == DateTime.MinValue && endDate == DateTime.MinValue)
        {
            return string.Empty;
        }

        DateTime effectiveEnd = endDate == DateTime.MinValue ? DateTime.MaxValue : endDate;
        return $"{startDate},{effectiveEnd}";
    }
}

