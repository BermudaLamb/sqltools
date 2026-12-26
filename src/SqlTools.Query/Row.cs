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

    /// <summary>#256: shows one column, given by name.</summary>
    /// <param name="column">The column, with its table's short name in front, such as c.Name.</param>
    /// <param name="columnAlias">The name to give it in the results; leave it out to keep the column's own name.</param>
    /// <param name="sortDirection">The direction to sort it in.</param>
    public Row(string column, string columnAlias = "", SortDirection sortDirection = SortDirection.Asc)
    {
        ArgumentNullException.ThrowIfNull(columnAlias);
        Column = SqlNames.CheckColumn(column, nameof(column));
        ColumnAlias = columnAlias;
        this.sortDirection = sortDirection;
    }
}
