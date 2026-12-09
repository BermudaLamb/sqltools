using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Exceptions;

namespace SqlTools.SqlBreakdown.Utilities;

/// <summary>
/// SQL aggregation function helper methods.
/// </summary>
public static partial class SqlUtils
{
    /// <summary>
    /// Gets the default aggregation type for a given SQL data type.
    /// </summary>
    /// <param name="dataType">The SQL data type.</param>
    /// <returns>The default aggregate function.</returns>
    public static AggregateFunction GetDefaultAggregationType(SqlDataType dataType)
    {
        if (dataType == SqlDataType.Bit)
        {
            return AggregateFunction.Count;
        }

        return AggregateFunction.Max;
    }

    /// <summary>
    /// Determines if an aggregation function is valid for a given SQL data type.
    /// </summary>
    /// <param name="aggregationType">The aggregate function.</param>
    /// <param name="dataType">The SQL data type.</param>
    /// <returns><c>true</c> if the aggregation is valid; otherwise, <c>false</c>.</returns>
    public static bool IsAggregationValid(AggregateFunction aggregationType, SqlDataType dataType)
    {
        switch (aggregationType)
        {
            case AggregateFunction.None:
            case AggregateFunction.Count:
                return true;

            case AggregateFunction.Avg:
            case AggregateFunction.Sum:
                // SUM and AVG only work with numeric datatypes
                return IsNumericType(dataType);

            case AggregateFunction.Max:
            case AggregateFunction.Min:
                // MAX and MIN work with Numeric, Character and DateTime columns
                return IsNumericType(dataType) || IsDateTimeType(dataType) || IsCharacterType(dataType);
        }

        return false;
    }

    /// <summary>
    /// Gets the SQL string for an aggregate function.
    /// </summary>
    /// <param name="aggregateFunction">The aggregate function.</param>
    /// <returns>The SQL aggregate function name.</returns>
    public static string GetAggregateFunctionSql(AggregateFunction aggregateFunction)
        => aggregateFunction switch
        {
            AggregateFunction.Avg => "AVG",
            AggregateFunction.Count => "COUNT",
            AggregateFunction.Max => "MAX",
            AggregateFunction.Min => "MIN",
            AggregateFunction.Sum => "SUM",
            AggregateFunction.None => string.Empty,
            _ => throw new NotImplementedEnumValueException<AggregateFunction>(aggregateFunction)
        };

    /// <summary>
    /// Retrieves a value that will not affect the aggregation (typically NULL).
    /// </summary>
    /// <param name="aggregateFunction">The aggregate function.</param>
    /// <returns>A SQL null value string.</returns>
    public static string GetAggregateNullValue(AggregateFunction aggregateFunction)
        => "NULL";
}

