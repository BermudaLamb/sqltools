using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Interfaces.Core;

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

    /// <summary>
    /// Gets a filter value string for short date/time range filtering.
    /// </summary>
    /// <param name="startDate">The start date.</param>
    /// <param name="endDate">The end date.</param>
    /// <returns>A comma-separated string of formatted dates.</returns>
    public static string GetFilterValueForBetweenShortDateTimes(DateTime startDate, DateTime endDate)
    {
        if (startDate == DateTime.MinValue && endDate == DateTime.MinValue)
        {
            return string.Empty;
        }

        string strStartDate = startDate.ToShortDateString();
        string strEndDate = endDate == DateTime.MinValue ? DateTime.MaxValue.ToString("g") : endDate.ToString("g");

        return $"{strStartDate},{strEndDate}";
    }

    /// <summary>
    /// Creates a SQL filter for multiple columns using LIKE operator.
    /// </summary>
    /// <param name="columnNameList">The list of column names to search.</param>
    /// <param name="value">The value to search for.</param>
    /// <returns>An ISQL filter object.</returns>
    public static ISql GetMultiFilterSql(List<string> columnNameList, string value)
    {
        var sqlString = new StringBuilder();
        var filter = new SqlFilter();

        for (int i = 0; i < columnNameList.Count; i++)
        {
            sqlString.Append($"{columnNameList[i]} like '%{value}%'");
            if (i < columnNameList.Count - 1)
            {
                sqlString.Append(" or ");
            }
        }

        filter.SqlExpression = sqlString.ToString();
        return filter;
    }

    /// <summary>
    /// Gets a friendly name for a filter operation.
    /// </summary>
    /// <param name="operation">The filter operation.</param>
    /// <returns>A user-friendly name for the operation.</returns>
    public static string GetFilterOperatorFriendlyName(FilterOperation operation)
        => operation switch
        {
            FilterOperation.GreaterThan => "Greater Than",
            FilterOperation.GreaterThanEqualTo => "Greater Than or Equals To",
            FilterOperation.LessThan => "Less Than",
            FilterOperation.LessThanEqualTo => "Less Than or Equals To",
            FilterOperation.Equal => "Equals",
            FilterOperation.NotEqual => "Not Equals",
            FilterOperation.EndsWith => "Ends with",
            FilterOperation.StartsWith => "Starts with",
            FilterOperation.NotContains => "Not contains",
            FilterOperation.NotIn => "Not in",
            FilterOperation.NotBetween => "Not Between",
            FilterOperation.Exclude => "Exclude",
            _ => operation.ToString()
        };
}

