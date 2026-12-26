using System.Globalization;
using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Expressions.Conditional;
using SqlTools.SqlBreakdown.Expressions.Conditional.Comparisons;
using SqlTools.SqlBreakdown.Expressions.Functions.Conditional;
using SqlTools.SqlBreakdown.Expressions.Functions.DateTime;
using SqlTools.Query;

namespace SqlTools.SqlServer.ExpressionFactory;

/// <summary>
/// Factory class for creating boolean expressions and SQL filter conditions from Filter objects.
/// Supports various filter types including list filters, date filters, calendar ranges, and timeframes.
/// </summary>
public abstract class ExpressionFactory
{
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExpressionFactory"/> class with the default system time provider.
    /// </summary>
    protected ExpressionFactory() : this(TimeProvider.System)
    {

    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ExpressionFactory"/> class with the specified time provider.
    /// </summary>
    /// <param name="timeProvider">The time provider implementation for date/time operations.</param>
    protected ExpressionFactory(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    /// <summary>
    /// Gets the column expression for the specified data column ID.
    /// Derived classes must implement this method to provide column lookup logic.
    /// </summary>
    /// <param name="dataColumnId">The data column identifier.</param>
    /// <returns>A registered table column expression for the specified column ID.</returns>
    protected abstract RegisteredTableColumnExpression GetColumnExpression(int dataColumnId);

    /// <summary>
    /// Creates a boolean expression from the specified filter object.
    /// Supports list filters, date-based filters, calendar ranges, and relative timeframe filters.
    /// </summary>
    /// <param name="filter">The filter configuration containing filter type, values, and date part specifications.</param>
    /// <returns>A boolean expression representing the filter condition for SQL generation.</returns>
    /// <exception cref="NotSupportedException">Thrown when the filter type is not supported.</exception>
#pragma warning disable S2325 // Methods and properties that don't access instance data should be static
    protected BooleanExpression CreateBooleanExpression(Filter filter)
    {
        var columnExpr = GetColumnExpression(filter.DataColumnId);

        return filter.FilterType switch
        {
            FilterType.List when filter.DatePart == DatePart.Continuous => GetListFilter(columnExpr, filter.Values, filter.ListUseNotIn),
            FilterType.List when filter.DatePart != DatePart.Continuous => GetDateListFilter(columnExpr, filter.DatePart, filter.Values),
            FilterType.Timeframe => GetTimeFrameFilter(columnExpr, filter.DatePart, filter.DateTimeFrameOffset, filter.DateTimeFrameCount),
            FilterType.Calendar => GetFilterForDateRange(columnExpr, ToDateTime(filter.Values.ElementAt(0)), ToDateTime(filter.Values.ElementAt(1))),
            _ => throw new NotSupportedException($"FilterType {filter.FilterType} is not supported")
        };
    }
#pragma warning restore S2325

    /// <summary>
    /// Reads a calendar filter bound: a <see cref="DateTime"/> (or <see cref="DateTimeOffset"/>, <see cref="DateOnly"/>) as it is,
    /// anything else as invariant-culture text, so the bound doesn't depend on the current culture.
    /// </summary>
    private static DateTime ToDateTime(object value) => value switch
    {
        DateTime dt => dt,
        DateTimeOffset dto => dto.DateTime,
        DateOnly d => d.ToDateTime(TimeOnly.MinValue),
        _ => DateTime.Parse(Convert.ToString(value, CultureInfo.InvariantCulture)!, CultureInfo.InvariantCulture),
    };

    /// <summary>
    /// Creates a list filter expression using IN or equality operators.
    /// For multiple values, generates an IN clause; for a single value, generates an equality comparison.
    /// </summary>
    /// <param name="columnExpr">The column expression to filter on.</param>
    /// <param name="values">The collection of values to include in the filter.</param>
    /// <param name="negateOperation">If true, negates the filter condition (NOT IN or !=).</param>
    /// <returns>A boolean expression representing the list filter condition.</returns>
    protected static BooleanExpression GetListFilter(Expression columnExpr, IEnumerable<object> values, bool negateOperation)
    {
        var exprList = values.Select(Expression.FromObject).ToArray();
        BooleanExpression listFilterExpr = exprList.Length > 1
            ? new InExpression(columnExpr, exprList)
            : new EqualToExpression(columnExpr, exprList[0]);

        if (negateOperation)
        {
            listFilterExpr = !listFilterExpr;
        }

        return listFilterExpr;
    }

    /// <summary>
    /// Creates a date list filter by converting each value to a date range and combining them with OR logic.
    /// Supports fiscal year, fiscal quarter, year, and month date parts.
    /// </summary>
    /// <param name="columnExpr">The date column expression to filter on.</param>
    /// <param name="datePart">The date part granularity (FiscalYear, FiscalQuarter, Year, Month).</param>
    /// <param name="values">The collection of date values to include in the filter.</param>
    /// <returns>A boolean expression representing the date list filter with OR'd date ranges.</returns>
#pragma warning disable S2325 // Methods and properties that don't access instance data should be static
    protected BooleanExpression GetDateListFilter(Expression columnExpr, DatePart datePart, IEnumerable<object> values)
    {
        // or chains together all of the date ranges into a single condition
        var condition = values
            .Select(v => GetDateTimeRangeFromValue(datePart, v.ToString()!))
            .Select(range => GetFilterForDateRange(columnExpr, range.start, range.end))
            .Aggregate((current, next) => current | next);

        return condition;
    }
#pragma warning restore S2325

    /// <summary>
    /// Creates a timeframe filter for relative date ranges based on the current date.
    /// Calculates the start and end dates using the specified offset and count.
    /// </summary>
    /// <param name="columnExpr">The date column expression to filter on.</param>
    /// <param name="datePart">The date part granularity (Day, Month, Year, FiscalYear).</param>
    /// <param name="frameOffset">The offset from the current date (can be negative for past dates).</param>
    /// <param name="frameCount">The number of date parts to include in the range.</param>
    /// <returns>A boolean expression representing the timeframe filter condition.</returns>
    protected BooleanExpression GetTimeFrameFilter(Expression columnExpr, DatePart datePart, int frameOffset, int frameCount)
    {
        var (start, end) = GetOffsetDateRange(datePart, frameOffset, frameCount);

        return GetFilterForDateRange(columnExpr, start, end);
    }

    /// <summary>
    /// Calculates the offset date range from the current date using the specified frame offset and count.
    /// Handles day, month, year, and fiscal year date parts. Ensures the start date is always before the end date.
    /// </summary>
    /// <param name="datePart">The date part granularity for the calculation.</param>
    /// <param name="frameOffset">The offset from the current date (positive for future, negative for past).</param>
    /// <param name="frameCount">The number of date parts to include in the range.</param>
    /// <returns>A tuple containing the start and end dates of the range.</returns>
    /// <exception cref="NotImplementedException">Thrown for fiscal quarter date part (not yet implemented).</exception>
    /// <exception cref="NotSupportedException">Thrown for unsupported date parts.</exception>
    protected (DateTime start, DateTime end) GetOffsetDateRange(DatePart datePart, int frameOffset, int frameCount)
    {
        var today = _timeProvider.GetUtcNow().Date;
        DateTime start;
        DateTime end;
        switch (datePart)
        {
            case DatePart.Day:
                start = today.AddDays(frameOffset);
                end = start.AddDays(frameCount);
                break;
            case DatePart.Month:
                start = new DateTime(today.Year, today.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(frameOffset);
                end = start.AddMonths(frameCount);
                break;
            case DatePart.Year:
                start = new DateTime(today.Year, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddYears(frameOffset);
                end = start.AddYears(frameCount);
                break;
            case DatePart.FiscalYear:
                start = GetCurrentFiscalYearStart().AddYears(frameOffset);
                end = start.AddYears(frameCount);
                break;
            case DatePart.FiscalQuarter:
                // need to implement quarter still
                throw new NotImplementedException("need to do");
            case DatePart.Quarter:
            case DatePart.Week:
            case DatePart.Continuous:
            default:
                throw new NotSupportedException($"datePart {datePart} is not supported.");
        }

        return start > end
            ? (end, start)
            : (start, end);
    }

    /// <summary>
    /// Parses a date value string into a date range based on the specified date part.
    /// Supports fiscal year (FYxxxx), fiscal quarter (FYxxxx-Qx), year (yyyy), and month (MM-yyyy) formats.
    /// </summary>
    /// <param name="datePart">The date part granularity that determines the parsing format.</param>
    /// <param name="value">The date value string to parse.</param>
    /// <returns>A tuple containing the start and end dates of the parsed range.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the value cannot be parsed with the given date part.</exception>
    protected (DateTime start, DateTime end) GetDateTimeRangeFromValue(DatePart datePart, string value)
    {
        switch (datePart)
        {
            case DatePart.FiscalYear:
                {
                    var currentFiscalYearStart = GetCurrentFiscalYearStart();
                    var year = int.Parse(value.Substring(2, 4), CultureInfo.InvariantCulture) - 1;
                    var startDate = new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(currentFiscalYearStart.Month - 1).AddDays(currentFiscalYearStart.Day - 1);
                    return (startDate, startDate.AddYears(1));
                }
            case DatePart.FiscalQuarter:
                {
                    var currentFiscalYearStart = GetCurrentFiscalYearStart();
                    var year = int.Parse(value.Substring(2, 4), CultureInfo.InvariantCulture) - 1;
                    var fiscalYearStartDate = new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(currentFiscalYearStart.Month - 1).AddDays(currentFiscalYearStart.Day - 1);
                    var quarter = int.Parse(value.Substring(8, 1), CultureInfo.InvariantCulture);
                    var fiscalQuarterStart = fiscalYearStartDate.AddMonths((quarter - 1) * 3);
                    return (fiscalQuarterStart, fiscalQuarterStart.AddMonths(3));
                }
            case DatePart.Year:
                {
                    var start = DateTime.ParseExact(value, "yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None);
                    return (start, start.AddYears(1));
                }
            case DatePart.Month:
                {
                    var start = DateTime.ParseExact(value, "MM-yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None);
                    return (start, start.AddMonths(1));
                }
            default:
                // error parsing input date
                throw new InvalidOperationException($"could not parse value {value} with datePart {datePart} into DateTime");
        }
    }

    /// <summary>
    /// Creates a boolean expression for a date range filter.
    /// Generates a condition where the column is greater than or equal to start and less than end.
    /// </summary>
    /// <param name="columnExpr">The date column expression to filter on.</param>
    /// <param name="start">The inclusive start date of the range.</param>
    /// <param name="end">The exclusive end date of the range.</param>
    /// <returns>A boolean expression representing the date range condition (column &gt;= start AND column &lt; end).</returns>
    protected static BooleanExpression GetFilterForDateRange(Expression columnExpr, DateTime start, DateTime end)
    {
#pragma warning disable S2178 // Short-circuit logic should be used in boolean contexts
        return columnExpr >= start & columnExpr < end;
#pragma warning restore S2178
    }

    /// <summary>
    /// Creates an expression that calculates the fiscal year month for a given date column.
    /// Adjusts the date based on the fiscal year start month and day, then truncates to month precision.
    /// </summary>
    /// <param name="dateColumnExpr">The date column expression to convert to fiscal year month.</param>
    /// <param name="fiscalYearStartMonth">The month (1-12) when the fiscal year begins.</param>
    /// <param name="fiscalYearStartDay">The day of the month when the fiscal year begins.</param>
    /// <returns>An expression that represents the truncated fiscal year month.</returns>
    protected static Expression GetFiscalYearMonthExpression(Expression dateColumnExpr, int fiscalYearStartMonth, int fiscalYearStartDay)
    {
        Expression monthsToAdd = 13 - fiscalYearStartMonth;
        if (fiscalYearStartDay > 1)
        {
            var middleOfMonthTransitionExpr = new IfThenElseExpression(new DatePartFunction(dateColumnExpr, "day") < fiscalYearStartDay, 1, 0);
            monthsToAdd -= middleOfMonthTransitionExpr;
        }

        var fiscalDate = new DateAddFunction(dateColumnExpr, "month", monthsToAdd);
        return new TruncateDateFunction(fiscalDate, "month");
    }

    /// <summary>
    /// Gets the current fiscal year start date.
    /// Must be implemented by derived classes to provide organization-specific fiscal year configuration.
    /// </summary>
    /// <returns>The fiscal year start date in UTC.</returns>
    protected abstract DateTime GetCurrentFiscalYearStart();
}

