namespace SqlTools.Query;

public class Field
{
    public string ColumnAlias { get; set; } = string.Empty;
    public int DataColumnId { get; set; }

    /// <summary>
    /// #256: the column by name, such as o.Total, with its table's short name in front. When it's set,
    /// <see cref="DataColumnId"/> isn't used.
    /// </summary>
    public string? Column { get; set; }

    /// <summary>For a date column, the period to show it by, such as Month for the first day of each month.</summary>
    public DatePart DatePart { get; set; }
}
