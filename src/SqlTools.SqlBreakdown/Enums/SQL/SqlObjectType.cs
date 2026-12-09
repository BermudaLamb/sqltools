namespace SqlTools.SqlBreakdown.Enums.SQL;

/// <summary>
/// Specifies the type of SQL Server database object.
/// </summary>
public enum SqlObjectType
{
    /// <summary>
    /// Unknown object type.
    /// </summary>
    Unknown = 0,

    /// <summary>
    /// User-defined table.
    /// </summary>
    UserTable = 1,

    /// <summary>
    /// View.
    /// </summary>
    View = 2
}

