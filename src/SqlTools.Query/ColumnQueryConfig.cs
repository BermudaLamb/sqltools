using System.Text.Json.Serialization;

namespace SqlTools.Query;

public class ColumnQueryConfig
{
    public int DataColumnId { get; set; }

    public DatePart DatePart { get; set; }

    public Filter? Filter { get; set; }

    public int RowLimit { get; set; }

    [JsonConstructor]
    public ColumnQueryConfig(int dataColumnId, DatePart datePart, Filter? filter, int rowLimit)
    {
        DataColumnId = dataColumnId;
        DatePart = datePart;
        Filter = filter != null && filter.IsValid() ? filter : null;
        RowLimit = rowLimit;
    }
}
