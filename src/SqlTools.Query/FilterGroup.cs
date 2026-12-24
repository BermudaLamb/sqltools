using System.Text.Json.Serialization;

namespace SqlTools.Query;

/// <summary>Filters joined with AND, or with OR.</summary>
public class FilterGroup
{
    private readonly List<Filter> _filters;

    // Hereditary logical operation applied to all Filters
    public LogicalOperator LogicalOperator { get; set; }

    public IEnumerable<Filter> Filters => _filters;

    public FilterGroup() : this(LogicalOperator.And)
    {
    }

    /// <summary>Starts a group with no filters; add them with <see cref="Add"/>.</summary>
    /// <param name="logicalOperator">How the filters are joined.</param>
    public FilterGroup(LogicalOperator logicalOperator)
    {
        LogicalOperator = logicalOperator;
        _filters = [];
    }

    [JsonConstructor]
    public FilterGroup(IEnumerable<Filter> filters, LogicalOperator logicalOperator)
    {
        ArgumentNullException.ThrowIfNull(filters);
        _filters = filters.Where(x => x.IsValid()).ToList();
        LogicalOperator = logicalOperator;
    }

    /// <summary>
    /// Adds a filter to the group. A filter that isn't valid (see <see cref="Filter.IsValid"/>) is left out,
    /// as it is by the constructor.
    /// </summary>
    public void Add(Filter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.IsValid())
        {
            _filters.Add(filter);
        }
    }

    public bool IsValid()
    {
        return _filters.Count > 0;
    }
}
