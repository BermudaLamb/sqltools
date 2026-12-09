namespace SqlTools.SqlBreakdown.Enums.SQL;

/// <summary>
/// Specifies the type of SQL constraint.
/// </summary>
[Flags]
public enum ConstraintTypes
{
    /// <summary>
    /// Default value constraint.
    /// </summary>
    DefaultValue = 1,

    /// <summary>
    /// Primary key constraint.
    /// </summary>
    PrimaryKey = 2,

    /// <summary>
    /// Unique constraint.
    /// </summary>
    Unique = 4,

    /// <summary>
    /// Foreign key constraint.
    /// </summary>
    ForeignKey = 8,

    /// <summary>
    /// Check constraint.
    /// </summary>
    Check = 16,

    /// <summary>
    /// All constraint types.
    /// </summary>
    All = 31
}
