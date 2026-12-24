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

    /// <summary>Shows the result of a calculation.</summary>
    /// <param name="columnAlias">The name to give it in the results.</param>
    /// <param name="calculation">The calculation, with each column as its identifier in braces, such as SUM({3}).</param>
    /// <param name="calculationDataColumnIds">The identifiers of the columns the calculation uses.</param>
    public Value(string columnAlias, string calculation, params int[] calculationDataColumnIds)
        : this(columnAlias, calculation, calculationDataColumnIds, [], [])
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
