namespace SqlTools.Query;

public class CalculationFilter : Filter
{
    public IEnumerable<string> AliasedDataColumnIds { get; }

    public CalculationFilter(int dataColumnId, IEnumerable<string> aliasedDataColumnIds, IEnumerable<object> values, IEnumerable<FilterCondition> conditions)
        : base(dataColumnId, FilterType.Conditions, values, conditions, DatePart.Continuous, false, 0, 0)
    {
        AliasedDataColumnIds = aliasedDataColumnIds;
    }
}
