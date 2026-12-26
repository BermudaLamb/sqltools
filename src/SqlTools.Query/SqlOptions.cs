namespace SqlTools.Query;

/// <summary>What <see cref="QueryConfig.ToSql(SqlDialect, SqlOptions?)"/> needs to know besides the query.</summary>
public sealed class SqlOptions
{
    /// <summary>
    /// The name of each column given by number (a data-column id), such as 1 = "OrderDate". The column is
    /// read from the FROM table. Columns given by name don't need to be here.
    /// </summary>
    public IDictionary<int, string> Columns { get; } = new Dictionary<int, string>();

    /// <summary>The month the fiscal year starts in, 1 to 12. FiscalYear and FiscalQuarter use it. January if not set.</summary>
    public int FiscalYearStartMonth { get; set; } = 1;

    /// <summary>Today's date, which Timeframe filters count from. Today in UTC if not set.</summary>
    public DateTime? Today { get; set; }
}
