using System.Text.Json.Serialization;

namespace SqlTools.Query;

public class Value
{
    public string ColumnAlias { get; }
    public string Calculation { get; }
    public IEnumerable<int> CalculationDataColumnIds { get; }
    public IEnumerable<string> AliasedIds { get; }

    public IEnumerable<CalculationFilterGroup> FilterGroups { get; }

    public Value() : this(string.Empty, string.Empty, Array.Empty<int>(), Array.Empty<string>(), Array.Empty<CalculationFilterGroup>())
    {
    }

    [JsonConstructor]
    public Value(string columnAlias, string calculation, IEnumerable<int> calculationDataColumnIds, IEnumerable<string> aliasedIds, IEnumerable<CalculationFilterGroup> filterGroups)
    {
        ColumnAlias = columnAlias;
        Calculation = calculation;
        CalculationDataColumnIds = calculationDataColumnIds ?? Array.Empty<int>();
        AliasedIds = aliasedIds ?? Array.Empty<string>();
        FilterGroups = filterGroups?.Where(x => x.IsValid()).ToList() ?? [];
    }
}
