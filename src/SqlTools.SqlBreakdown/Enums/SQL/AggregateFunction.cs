namespace SqlTools.SqlBreakdown.Enums.SQL;

/// <summary>
/// Specifies SQL aggregate functions.
/// </summary>
public enum AggregateFunction
{
    /// <summary>
    /// SUM aggregate function.
    /// </summary>
    Sum = 0,

    /// <summary>
    /// COUNT aggregate function.
    /// </summary>
    Count = 1,

    /// <summary>
    /// AVG (average) aggregate function.
    /// </summary>
    Avg = 2,

    /// <summary>
    /// MIN (minimum) aggregate function.
    /// </summary>
    Min = 3,

    /// <summary>
    /// MAX (maximum) aggregate function.
    /// </summary>
    Max = 4,

    /// <summary>
    /// No aggregation.
    /// </summary>
    None = 5
}

