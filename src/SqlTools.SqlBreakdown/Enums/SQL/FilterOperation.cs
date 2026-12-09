namespace SqlTools.SqlBreakdown.Enums.SQL;

/// <summary>
/// Specifies SQL filter operations for WHERE clauses.
/// </summary>
public enum FilterOperation
{
    /// <summary>
    /// Equality comparison (=).
    /// </summary>
    Equal = 0,

    /// <summary>
    /// Inequality comparison (!=).
    /// </summary>
    NotEqual = 1,

    /// <summary>
    /// Greater than comparison (>).
    /// </summary>
    GreaterThan = 2,

    /// <summary>
    /// Greater than or equal to comparison (>=).
    /// </summary>
    GreaterThanEqualTo = 3,

    /// <summary>
    /// Less than comparison (&lt;).
    /// </summary>
    LessThan = 4,

    /// <summary>
    /// Less than or equal to comparison (&lt;=).
    /// </summary>
    LessThanEqualTo = 5,

    /// <summary>
    /// Contains text using LIKE operator.
    /// </summary>
    Contains = 6,

    /// <summary>
    /// Starts with text using LIKE operator.
    /// </summary>
    StartsWith = 7,

    /// <summary>
    /// Ends with text using LIKE operator.
    /// </summary>
    EndsWith = 8,

    /// <summary>
    /// IN operator for multiple values.
    /// </summary>
    In = 9,

    /// <summary>
    /// NOT IN operator for multiple values.
    /// </summary>
    NotIn = 10,

    /// <summary>
    /// Does not contain text using NOT LIKE operator.
    /// </summary>
    NotContains = 11,

    /// <summary>
    /// BETWEEN operator for range comparison.
    /// </summary>
    Between = 12,

    /// <summary>
    /// Numeric equality comparison.
    /// </summary>
    EqualNumeric = 13,

    /// <summary>
    /// Numeric inequality comparison.
    /// </summary>
    NotEqualNumeric = 14,

    /// <summary>
    /// NOT BETWEEN operator for range exclusion.
    /// </summary>
    NotBetween = 15,

    /// <summary>
    /// BETWEEN operator for string range.
    /// </summary>
    BetweenStrings = 16,

    /// <summary>
    /// Exclude filter operation.
    /// </summary>
    Exclude = 17,

    /// <summary>
    /// BETWEEN operator for date range.
    /// </summary>
    BetweenDates = 18,

    /// <summary>
    /// Does not start with text using NOT LIKE operator.
    /// </summary>
    DoesNotStartWith = 19,

    /// <summary>
    /// BETWEEN operator for date filter range.
    /// </summary>
    BetweenDateFilter = 20
}

