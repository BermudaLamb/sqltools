using System.Text.Json.Serialization;

namespace SqlTools.Query;

/// <summary>
/// Describes a query by the rows, values and filters it has. Start with an empty one and add to its
/// lists, or give every part to the constructor. #256: <see cref="ToSql(SqlDialect, SqlOptions?)"/> writes it
/// as a SELECT for a database.
/// </summary>
public class QueryConfig
{
    private List<Row> _rows;
    private List<Value> _values;
    private readonly List<FilterGroup> _filterGroups;
    private List<TableJoin> _joins = [];
    private List<FilterGroup> _having = [];
    private List<Sort> _sorts = [];
    private int _offset;

    /// <summary>The columns to show, in order. Setting it copies the list.</summary>
    public IList<Row> Rows
    {
        get => _rows;
        set => _rows = Copy(value);
    }

    /// <summary>The calculations to show, in order. Setting it copies the list.</summary>
    public IList<Value> Values
    {
        get => _values;
        set => _values = Copy(value);
    }

    /// <summary>The filters (WHERE). Groups are joined with AND.</summary>
    public IList<FilterGroup> FilterGroups => _filterGroups;

    public bool WithTotals { get; set; }

    /// <summary>The most rows to return; 0 for all of them.</summary>
    public int RowLimit { get; set; }

    /// <summary>#256: the table to start from (FROM). Set it with <see cref="From"/>.</summary>
    [JsonPropertyName("from")]
    public QueryTable? Table { get; set; }

    /// <summary>#256: the tables joined to it, in order. Add them with <see cref="Join"/> and <see cref="LeftJoin"/>. Setting it copies the list.</summary>
    public IList<TableJoin> Joins
    {
        get => _joins;
        set => _joins = Copy(value);
    }

    /// <summary>
    /// #256: the filters on groups (HAVING), which are applied after the values are worked out. A filter's
    /// column can be a <see cref="Value"/>'s name. Groups are joined with AND. Setting it copies the list.
    /// </summary>
    [JsonPropertyName("having")]
    public IList<FilterGroup> HavingGroups
    {
        get => _having;
        set => _having = Copy(value);
    }

    /// <summary>
    /// #256: what to sort by (ORDER BY), in order. When it's empty, the results are sorted by the rows, each in
    /// its own direction. Setting it copies the list.
    /// </summary>
    [JsonPropertyName("orderBy")]
    public IList<Sort> Sorts
    {
        get => _sorts;
        set => _sorts = Copy(value);
    }

    /// <summary>#256: how many rows to skip before the first one returned, for paging; 0 to skip none.</summary>
    public int Offset
    {
        get => _offset;
        set => _offset = value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "Offset can't be less than 0.");
    }

    public QueryConfig()
    {
        _rows = [];
        _values = [];
        _filterGroups = [];
    }

    public QueryConfig(IEnumerable<FilterGroup> filterGroups, IEnumerable<Row> rows, IEnumerable<Value> values, bool withTotals, int rowLimit)
    {
        // #118: a missing list is an ArgumentNullException here, not a NullReferenceException later.
        ArgumentNullException.ThrowIfNull(filterGroups);
        _filterGroups = filterGroups.Where(x => x.IsValid()).ToList();
        _rows = Copy(rows);
        _values = Copy(values);
        WithTotals = withTotals;
        RowLimit = rowLimit;
    }

    // #256: System.Text.Json needs a constructor whose parameters have exactly the properties' types.
    [JsonConstructor]
    internal QueryConfig(IList<FilterGroup> filterGroups, IList<Row> rows, IList<Value> values, bool withTotals, int rowLimit)
        : this((IEnumerable<FilterGroup>)filterGroups, rows, values, withTotals, rowLimit)
    {
    }

    /// <summary>#256: sets the table to start from (FROM).</summary>
    /// <param name="table">The table, with its schema in front if it needs one, such as dbo.Customers.</param>
    /// <param name="alias">A short name for it, such as c, to put in front of its columns.</param>
    /// <returns>This config, so the steps can be chained.</returns>
    public QueryConfig From(string table, string? alias = null)
    {
        Table = new QueryTable(table, alias);
        return this;
    }

    /// <summary>#256: joins a table, keeping only the rows that match (INNER JOIN).</summary>
    /// <param name="table">The table, such as dbo.Orders.</param>
    /// <param name="alias">A short name for it, such as o.</param>
    /// <param name="on">How its rows match: columns compared, joined with AND, such as o.CustomerId = c.CustomerId.</param>
    /// <returns>This config, so the steps can be chained.</returns>
    public QueryConfig Join(string table, string? alias, string on) => Joined(JoinType.Inner, table, alias, on);

    /// <summary>#256: joins a table, keeping every row before it, matched or not (LEFT JOIN).</summary>
    /// <inheritdoc cref="Join(string, string?, string)"/>
    public QueryConfig LeftJoin(string table, string? alias, string on) => Joined(JoinType.Left, table, alias, on);

    /// <summary>#256: joins a table, keeping every one of its rows, matched or not (RIGHT JOIN).</summary>
    /// <inheritdoc cref="Join(string, string?, string)"/>
    public QueryConfig RightJoin(string table, string? alias, string on) => Joined(JoinType.Right, table, alias, on);

    /// <summary>#256: joins a table, keeping every row from both sides (FULL JOIN).</summary>
    /// <inheritdoc cref="Join(string, string?, string)"/>
    public QueryConfig FullJoin(string table, string? alias, string on) => Joined(JoinType.Full, table, alias, on);

    /// <summary>#256: pairs every row with every row of a table (CROSS JOIN).</summary>
    /// <param name="table">The table, such as dbo.Regions.</param>
    /// <param name="alias">A short name for it, such as r.</param>
    /// <returns>This config, so the steps can be chained.</returns>
    public QueryConfig CrossJoin(string table, string? alias = null) => Joined(JoinType.Cross, table, alias, null);

    private QueryConfig Joined(JoinType type, string table, string? alias, string? on)
    {
        _joins.Add(new TableJoin(type, table, alias, on));
        return this;
    }

    /// <summary>
    /// #256: keeps only the groups whose value or column compares with the value (HAVING), such as
    /// Revenue &gt; 1000. Each call adds one more that has to match.
    /// </summary>
    /// <param name="column">A <see cref="Value"/>'s name, such as Revenue, or a column, such as c.Region.</param>
    /// <param name="comparison">How to compare: Equals, GreaterThan and so on.</param>
    /// <param name="values">The value to compare with, or a <see cref="Parameter"/>; two for Between.</param>
    /// <returns>This config, so the steps can be chained.</returns>
    public QueryConfig Having(string column, FilterOperator comparison, params object[] values)
    {
        var filter = Filter.Where(column, comparison, values);
        if (_having.Count > 0 && _having[^1].LogicalOperator == LogicalOperator.And)
        {
            _having[^1].Add(filter);
        }
        else
        {
            _having.Add(new FilterGroup([filter], LogicalOperator.And));
        }

        return this;
    }

    /// <summary>#256: sorts by a column, or by a row's or value's name (ORDER BY). Call it again to add another.</summary>
    /// <param name="column">A column, such as o.OrderDate, or a row's or value's name, such as Revenue.</param>
    /// <param name="direction">Asc for A to Z and oldest first; Desc for the other way.</param>
    /// <returns>This config, so the steps can be chained.</returns>
    public QueryConfig OrderBy(string column, SortDirection direction = SortDirection.Asc)
    {
        _sorts.Add(new Sort(column, direction));
        return this;
    }

    /// <summary>#256: the query as a SELECT for a database.</summary>
    /// <param name="dialect">The database to write it for.</param>
    /// <param name="options">The names of columns given by number, the fiscal year and today's date, when the query needs them.</param>
    /// <returns>The SQL.</returns>
    /// <exception cref="QuerySqlException">The query can't be written, such as when it has no table or a column isn't known.</exception>
    public string ToSql(SqlDialect dialect, SqlOptions? options = null) => QuerySql.Write(this, dialect, options).Sql;

    private static List<T> Copy<T>(IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return items.ToList();
    }
}
