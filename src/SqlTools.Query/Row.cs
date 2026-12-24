namespace SqlTools.Query;

/// <summary>A column to show, and the direction to sort it in.</summary>
public class Row : Field
{
    public SortDirection sortDirection { get; set; }

    public Row()
    {
        sortDirection = SortDirection.Asc;
    }

    /// <summary>Shows one column.</summary>
    /// <param name="dataColumnId">The identifier of the data column to show.</param>
    /// <param name="columnAlias">The name to give it in the results; leave it out to keep the column's own name.</param>
    /// <param name="sortDirection">The direction to sort it in.</param>
    public Row(int dataColumnId, string columnAlias = "", SortDirection sortDirection = SortDirection.Asc)
    {
        ArgumentNullException.ThrowIfNull(columnAlias);
        DataColumnId = dataColumnId;
        ColumnAlias = columnAlias;
        this.sortDirection = sortDirection;
    }
}
