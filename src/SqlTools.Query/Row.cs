namespace SqlTools.Query;

public class Row : Field
{
    public SortDirection sortDirection { get; set; }

    public Row()
    {
        sortDirection = SortDirection.Asc;
    }
}
