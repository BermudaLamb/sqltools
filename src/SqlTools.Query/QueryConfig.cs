using System.Text.Json.Serialization;

namespace SqlTools.Query;

public class QueryConfig
{
    public IEnumerable<Row> Rows { get; set; }

    public IEnumerable<Value> Values { get; set; }

    public IEnumerable<FilterGroup> FilterGroups { get; }

    public bool WithTotals { get; set; }

    public int RowLimit { get; set; }

    public QueryConfig()
    {
        Rows = [];
        Values = [];
        FilterGroups = [];
    }

    [JsonConstructor]
    public QueryConfig(IEnumerable<FilterGroup> filterGroups, IEnumerable<Row> rows, IEnumerable<Value> values, bool withTotals, int rowLimit)
    {
        FilterGroups = filterGroups.Where(x => x.IsValid()).ToList();
        Rows = rows;
        Values = values;
        WithTotals = withTotals;
        RowLimit = rowLimit;
    }
}
