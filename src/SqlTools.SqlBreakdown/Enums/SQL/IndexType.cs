namespace SqlTools.SqlBreakdown.Enums.SQL;

/// <summary>
/// Specifies the type of SQL Server index.
/// </summary>
public enum IndexType
{
    /// <summary>
    /// Clustered index - determines the physical order of data in the table.
    /// </summary>
    Clustered,

    /// <summary>
    /// Non-clustered index - separate structure from the data rows.
    /// </summary>
    NonClustered
}

