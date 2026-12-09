namespace SqlTools.SqlBreakdown.Enums.SQL;

/// <summary>
/// Specifies the type of SQL script operation.
/// </summary>
public enum SqlScriptType
{
    /// <summary>
    /// CREATE statement.
    /// </summary>
    Create,

    /// <summary>
    /// DROP statement.
    /// </summary>
    Drop,

    /// <summary>
    /// ALTER statement.
    /// </summary>
    Alter,

    /// <summary>
    /// SELECT statement.
    /// </summary>
    Select,

    /// <summary>
    /// INSERT statement.
    /// </summary>
    Insert,

    /// <summary>
    /// UPDATE statement.
    /// </summary>
    Update,

    /// <summary>
    /// DELETE statement.
    /// </summary>
    Delete
}

