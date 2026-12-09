namespace SqlTools.Query;

public class Field
{
    public string ColumnAlias { get; set; } = string.Empty;
    public int DataColumnId { get; set; }
    public DatePart DatePart { get; set; }
}
