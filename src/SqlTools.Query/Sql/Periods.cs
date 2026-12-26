using System.Globalization;

namespace SqlTools.Query;

/// <summary>
/// #256: the dates a period filter covers, worked out as the SQL Server package's ExpressionFactory does, so a
/// filter means the same in a <see cref="QueryConfig"/>'s SQL as in the factory's. Quarter, Week and
/// FiscalQuarter timeframes, which the factory doesn't have, are worked out the same way.
/// </summary>
internal static class Periods
{
    /// <summary>The start of the fiscal year today is in.</summary>
    internal static DateTime FiscalYearStart(DateTime today, int month)
    {
        var year = today.Month >= month ? today.Year : today.Year - 1;
        return new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Utc);
    }

    /// <summary>A run of periods from the current one: offset is where it starts, count how many it covers.</summary>
    internal static (DateTime Start, DateTime End) Timeframe(DatePart part, int offset, int count, DateTime today, DateTime fiscalYearStart)
    {
        today = today.Date;
        DateTime start;
        DateTime end;
        switch (part)
        {
            case DatePart.Day:
                start = today.AddDays(offset);
                end = start.AddDays(count);
                break;
            case DatePart.Week:
                // Weeks start on Monday.
                var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
                start = monday.AddDays(7 * offset);
                end = start.AddDays(7 * count);
                break;
            case DatePart.Month:
                start = new DateTime(today.Year, today.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(offset);
                end = start.AddMonths(count);
                break;
            case DatePart.Quarter:
                start = new DateTime(today.Year, ((today.Month - 1) / 3 * 3) + 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(3 * offset);
                end = start.AddMonths(3 * count);
                break;
            case DatePart.Year:
                start = new DateTime(today.Year, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddYears(offset);
                end = start.AddYears(count);
                break;
            case DatePart.FiscalYear:
                start = fiscalYearStart.AddYears(offset);
                end = start.AddYears(count);
                break;
            case DatePart.FiscalQuarter:
                var months = ((today.Year - fiscalYearStart.Year) * 12) + today.Month - fiscalYearStart.Month;
                start = fiscalYearStart.AddMonths((months / 3 * 3) + (3 * offset));
                end = start.AddMonths(3 * count);
                break;
            default:
                throw new QuerySqlException($"A timeframe needs a kind of period, such as Month; {part} isn't one.");
        }

        return start > end ? (end, start) : (start, end);
    }

    /// <summary>The dates a period such as 2026, 05-2026, FY2026 or FY2026-Q1 covers.</summary>
    internal static (DateTime Start, DateTime End) Named(DatePart part, string value, DateTime fiscalYearStart)
    {
        try
        {
            switch (part)
            {
                case DatePart.FiscalYear:
                    {
                        var start = FiscalYearBefore(value, fiscalYearStart);
                        return (start, start.AddYears(1));
                    }

                case DatePart.FiscalQuarter:
                    {
                        var quarter = int.Parse(value.Substring(8, 1), CultureInfo.InvariantCulture);
                        var start = FiscalYearBefore(value, fiscalYearStart).AddMonths((quarter - 1) * 3);
                        return (start, start.AddMonths(3));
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
            }
        }
        catch (Exception ex) when (ex is FormatException or ArgumentOutOfRangeException)
        {
            throw new QuerySqlException($"{value} isn't a {part} period. Write a year as 2026, a month as 05-2026, a fiscal year as FY2026 and a fiscal quarter as FY2026-Q1.", ex);
        }

        throw new QuerySqlException($"A list of periods can be years, months, fiscal years or fiscal quarters, not {part}.");
    }

    // FY2026 starts in 2025 when the fiscal year doesn't start in January.
    private static DateTime FiscalYearBefore(string value, DateTime fiscalYearStart)
    {
        var year = int.Parse(value.Substring(2, 4), CultureInfo.InvariantCulture) - 1;
        return new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(fiscalYearStart.Month - 1).AddDays(fiscalYearStart.Day - 1);
    }
}
