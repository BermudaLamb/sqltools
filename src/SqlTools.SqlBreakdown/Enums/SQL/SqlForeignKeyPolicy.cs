namespace SqlTools.SqlBreakdown.Enums.SQL;

/// <summary>
/// Specifies the foreign key constraint policy for referential actions.
/// </summary>
public enum SqlForeignKeyPolicy
{
    /// <summary>
    /// No action is taken when the referenced row is updated or deleted.
    /// </summary>
    NoAction,

    /// <summary>
    /// Cascades the update or delete operation to the dependent rows.
    /// </summary>
    Cascade,

    /// <summary>
    /// Sets the foreign key column to its default value.
    /// </summary>
    SetDefault,

    /// <summary>
    /// Sets the foreign key column to NULL.
    /// </summary>
    SetNull
}

