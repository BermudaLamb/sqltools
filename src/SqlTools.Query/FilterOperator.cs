namespace SqlTools.Query;

public enum FilterOperator
{
    Equals = 0,
    NotEquals = 1,
    LessThan = 2,
    LessThanOrEqualTo = 3,
    GreaterThan = 4,
    GreaterThanOrEqualTo = 5,
    Between = 6, // this is a function, not a comparison - x BETWEEN a AND b is the same as: x >= a AND x <= z
    Contains = 7,
    StartsWith = 8,
    EndsWith = 9
}
