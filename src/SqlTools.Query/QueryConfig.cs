using System.Text.Json.Serialization;

namespace SqlTools.Query;

/// <summary>
/// Describes a query by the rows, values and filters it has. Start with an empty one and add to its
/// lists, or give every part to the constructor.
/// </summary>
public class QueryConfig
{
    private List<Row> _rows;
    private List<Value> _values;
    private readonly List<FilterGroup> _filterGroups;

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

    /// <summary>The filters. Groups are joined with AND.</summary>
    public IList<FilterGroup> FilterGroups => _filterGroups;

    public bool WithTotals { get; set; }

    /// <summary>The most rows to return; 0 for all of them.</summary>
    public int RowLimit { get; set; }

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

    private static List<T> Copy<T>(IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return items.ToList();
    }
}
