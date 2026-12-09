namespace SqlTools.Rules.Rule.Expression;

/// <summary>
/// Defines the types of rule expressions for comparisons and operations.
/// </summary>
public enum Type
{
    /// <summary>Equality comparison.</summary>
    Equal,
    /// <summary>Inequality comparison.</summary>
    NotEqual,
    /// <summary>Greater than comparison.</summary>
    GreaterThan,
    /// <summary>Greater than or equal comparison.</summary>
    GreaterThanOrEqual,
    /// <summary>Less than comparison.</summary>
    LessThan,
    /// <summary>Less than or equal comparison.</summary>
    LessThanOrEqual,

    /// <summary>In operation (value in set).</summary>
    In,
    /// <summary>None equal operation.</summary>
    NoneEqual,
    /// <summary>Exclude operation.</summary>
    Exclude,
}
