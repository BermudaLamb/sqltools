using System.Globalization;

namespace SqlTools.Query;

/// <summary>
/// #256: how each dialect writes the parts of a SELECT that differ: names, literals, parameters, date periods and
/// paging. Names and literals are written as the dialect packages' CommandVisitors write them, so SQL from a
/// <see cref="QueryConfig"/> matches SQL the dialect packages write.
/// </summary>
internal sealed class SqlSyntax(SqlDialect dialect)
{
    public SqlDialect Dialect { get; } = dialect;

    private bool IsSqlServerFamily => Dialect is SqlDialect.SqlServer or SqlDialect.SapAse or SqlDialect.SqlAnywhere;

    private bool IsMySqlFamily => Dialect is SqlDialect.MySql or SqlDialect.MariaDb;

    private bool IsPostgresFamily => Dialect is SqlDialect.PostgreSql or SqlDialect.Redshift;

    /// <summary>A column's name, or its table's short name, as the dialect's CommandVisitor writes it.</summary>
    public string Identifier(string name) => Dialect switch
    {
        SqlDialect.SqlServer or SqlDialect.SapAse or SqlDialect.SqlAnywhere => $"[{name}]",
        SqlDialect.Snowflake => name,
        SqlDialect.MySql or SqlDialect.MariaDb or SqlDialect.BigQuery => $"`{name}`",
        _ => $"\"{name}\"",
    };

    /// <summary>
    /// A table's name or short name in FROM and JOIN. #204: the dialects that quote the short name in a column
    /// (Oracle, MySQL, MariaDB, SQLite and BigQuery), where "o" isn't o, quote it here as well, to match.
    /// </summary>
    public string TableName(string name) =>
        Dialect is SqlDialect.Oracle or SqlDialect.MySql or SqlDialect.MariaDb or SqlDialect.Sqlite or SqlDialect.BigQuery
            ? Identifier(name)
            : name;

    /// <summary>A name in the results (AS …), which can be any text.</summary>
    public string Alias(string alias) => Dialect switch
    {
        SqlDialect.SqlServer or SqlDialect.SapAse or SqlDialect.SqlAnywhere => $"[{alias.Replace("]", "]]", StringComparison.Ordinal)}]",
        SqlDialect.MySql or SqlDialect.MariaDb => $"`{alias.Replace("`", "``", StringComparison.Ordinal)}`",
        // #285: GoogleSQL escapes a backtick with a backslash, and doesn't read a doubled one as one.
        SqlDialect.BigQuery => $"`{alias.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("`", "\\`", StringComparison.Ordinal)}`",
        _ => $"\"{alias.Replace("\"", "\"\"", StringComparison.Ordinal)}\"",
    };

    public string Text(string value) => Dialect switch
    {
        SqlDialect.Snowflake or SqlDialect.MySql or SqlDialect.MariaDb =>
            $"'{value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("'", "''", StringComparison.Ordinal)}'",
        SqlDialect.BigQuery => $"'{value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("'", "\\'", StringComparison.Ordinal).Replace("\r", "\\r", StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal)}'",
        _ => $"'{value.Replace("'", "''", StringComparison.Ordinal)}'",
    };

    public string Boolean(bool value) => Dialect switch
    {
        SqlDialect.PostgreSql or SqlDialect.Redshift => value ? "true" : "false",
        SqlDialect.Snowflake or SqlDialect.MySql or SqlDialect.MariaDb or SqlDialect.BigQuery => value ? "TRUE" : "FALSE",
        // SQL Server, ASE and SQL Anywhere have bits, Oracle before 23ai has no BOOLEAN, and SQLite stores 1 and 0.
        _ => value ? "1" : "0",
    };

    public string Date(DateTime value)
    {
        var date = value.TimeOfDay == TimeSpan.Zero;
        var text = date
            ? value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : value.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
        if (Dialect == SqlDialect.Oracle)
        {
            return date ? $"DATE '{text}'" : $"TIMESTAMP '{text}'";
        }

        return $"'{text}'";
    }

    /// <summary>A parameter by name; PostgreSQL and Redshift number theirs, in the order they first come.</summary>
    public string Parameter(string name, int number) => Dialect switch
    {
        SqlDialect.PostgreSql or SqlDialect.Redshift => string.Create(CultureInfo.InvariantCulture, $"${number}"),
        SqlDialect.Oracle or SqlDialect.Snowflake or SqlDialect.SqlAnywhere => $":{name}",
        _ => $"@{name}",
    };

    /// <summary>The first moment of the period a date is in, such as the first day of its month.</summary>
    public string StartOf(DatePart part, string x, int fiscalYearStartMonth)
    {
        var shift = fiscalYearStartMonth - 1;
        switch (part)
        {
            case DatePart.FiscalYear or DatePart.FiscalQuarter when shift == 0:
                return StartOf(part == DatePart.FiscalYear ? DatePart.Year : DatePart.Quarter, x, 1);
            case DatePart.FiscalYear or DatePart.FiscalQuarter:
                // The fiscal period is the calendar one of the date moved back to January, moved forward again.
                var calendar = StartOf(part == DatePart.FiscalYear ? DatePart.Year : DatePart.Quarter, AddMonths(x, -shift), 1);
                return AddMonths(calendar, shift);
        }

        return Dialect switch
        {
            _ when IsSqlServerFamily => part switch
            {
                DatePart.Day => $"CAST({x} AS DATE)",
                // 1900-01-01 was a Monday, so whole weeks from it start on Mondays.
                DatePart.Week => $"DATEADD(day, DATEDIFF(day, '19000101', {x}) / 7 * 7, '19000101')",
                _ => $"DATEADD({Word(part)}, DATEDIFF({Word(part)}, '19000101', {x}), '19000101')",
            },
            _ when IsPostgresFamily || Dialect == SqlDialect.Snowflake => $"DATE_TRUNC('{Word(part)}', {x})",
            SqlDialect.Oracle => $"TRUNC({x}, '{OracleFormat(part)}')",
            _ when IsMySqlFamily => part switch
            {
                DatePart.Year => $"MAKEDATE(YEAR({x}), 1)",
                DatePart.Quarter => $"(MAKEDATE(YEAR({x}), 1) + INTERVAL (QUARTER({x}) - 1) QUARTER)",
                DatePart.Month => $"DATE_SUB(DATE({x}), INTERVAL (DAYOFMONTH({x}) - 1) DAY)",
                DatePart.Week => $"DATE_SUB(DATE({x}), INTERVAL WEEKDAY({x}) DAY)",
                _ => $"DATE({x})",
            },
            SqlDialect.Sqlite => part switch
            {
                DatePart.Year => $"date({x}, 'start of year')",
                DatePart.Quarter => $"date({x}, 'start of month', '-' || ((CAST(strftime('%m', {x}) AS INTEGER) - 1) % 3) || ' months')",
                DatePart.Month => $"date({x}, 'start of month')",
                DatePart.Week => $"date({x}, 'weekday 0', '-6 days')",
                _ => $"date({x})",
            },
            _ => $"DATE_TRUNC({x}, {(part == DatePart.Week ? "ISOWEEK" : Word(part).ToUpperInvariant())})",
        };
    }

    private string AddMonths(string x, int months) => Dialect switch
    {
        _ when IsSqlServerFamily || Dialect == SqlDialect.Snowflake => string.Create(CultureInfo.InvariantCulture, $"DATEADD(month, {months}, {x})"),
        _ when IsPostgresFamily => string.Create(CultureInfo.InvariantCulture, $"({x} + INTERVAL '{months} months')"),
        SqlDialect.Oracle => string.Create(CultureInfo.InvariantCulture, $"ADD_MONTHS({x}, {months})"),
        SqlDialect.Sqlite => string.Create(CultureInfo.InvariantCulture, $"date({x}, '{months:+0;-0} months')"),
        _ => string.Create(CultureInfo.InvariantCulture, $"DATE_ADD({x}, INTERVAL {months} MONTH)"),
    };

    private static string Word(DatePart part) => part switch
    {
        DatePart.Year => "year",
        DatePart.Quarter => "quarter",
        DatePart.Month => "month",
        DatePart.Week => "week",
        _ => "day",
    };

    private static string OracleFormat(DatePart part) => part switch
    {
        DatePart.Year => "YYYY",
        DatePart.Quarter => "Q",
        DatePart.Month => "MM",
        DatePart.Week => "IW",
        _ => "DD",
    };

    /// <summary>What goes straight after SELECT for a row count: TOP in the dialects that have it.</summary>
    public string? Top(int limit, int offset) => Dialect switch
    {
        SqlDialect.SqlServer when limit > 0 && offset == 0 => string.Create(CultureInfo.InvariantCulture, $"TOP ({limit})"),
        SqlDialect.SapAse when limit > 0 && offset == 0 => string.Create(CultureInfo.InvariantCulture, $"TOP {limit}"),
        // SQL Anywhere's START AT counts from 1.
        SqlDialect.SqlAnywhere when offset > 0 => string.Create(CultureInfo.InvariantCulture, $"TOP {(limit > 0 ? limit.ToString(CultureInfo.InvariantCulture) : "ALL")} START AT {offset + 1}"),
        SqlDialect.SqlAnywhere when limit > 0 => string.Create(CultureInfo.InvariantCulture, $"TOP {limit}"),
        _ => null,
    };

    /// <summary>What goes after ORDER BY for a row count and an offset; null for none.</summary>
    public string? Paging(int limit, int offset)
    {
        var take = limit.ToString(CultureInfo.InvariantCulture);
        var skip = offset.ToString(CultureInfo.InvariantCulture);
        switch (Dialect)
        {
            case SqlDialect.SqlAnywhere:
            case SqlDialect.SqlServer or SqlDialect.SapAse when offset == 0:
                return null;
            case SqlDialect.SqlServer:
                return limit > 0 ? $"OFFSET {skip} ROWS FETCH NEXT {take} ROWS ONLY" : $"OFFSET {skip} ROWS";
            case SqlDialect.SapAse:
                // ROWS LIMIT needs a count: the most an int holds stands for all of them.
                return $"ROWS LIMIT {(limit > 0 ? take : int.MaxValue.ToString(CultureInfo.InvariantCulture))} OFFSET {skip}";
            case SqlDialect.Oracle when offset == 0:
                return limit > 0 ? $"FETCH FIRST {take} ROWS ONLY" : null;
            case SqlDialect.Oracle:
                return limit > 0 ? $"OFFSET {skip} ROWS FETCH NEXT {take} ROWS ONLY" : $"OFFSET {skip} ROWS";
        }

        if (limit > 0)
        {
            return offset > 0 ? $"LIMIT {take} OFFSET {skip}" : $"LIMIT {take}";
        }

        if (offset == 0)
        {
            return null;
        }

        // An offset with no limit: each dialect has its own way of saying "all the rest", or needs none.
        return Dialect switch
        {
            SqlDialect.Snowflake => $"LIMIT NULL OFFSET {skip}",
            SqlDialect.MySql or SqlDialect.MariaDb => $"LIMIT 18446744073709551615 OFFSET {skip}",
            SqlDialect.Sqlite => $"LIMIT -1 OFFSET {skip}",
            SqlDialect.BigQuery => $"LIMIT 9223372036854775807 OFFSET {skip}",
            _ => $"OFFSET {skip}",
        };
    }

    /// <summary>The keywords of a join.</summary>
    public static string JoinWords(JoinType type) => type switch
    {
        JoinType.Left => "LEFT JOIN",
        JoinType.Right => "RIGHT JOIN",
        JoinType.Full => "FULL JOIN",
        JoinType.Cross => "CROSS JOIN",
        _ => "INNER JOIN",
    };
}
