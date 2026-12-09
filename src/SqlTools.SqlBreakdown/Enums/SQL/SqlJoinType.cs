namespace SqlTools.SqlBreakdown.Enums.SQL;

/// <summary>
/// Specifies the type of SQL JOIN operation.
/// </summary>
public enum SqlJoinType
{
    /// <summary>
    /// LEFT JOIN - returns all rows from the left table and matching rows from the right table.
    /// </summary>
    Left,

    /// <summary>
    /// INNER JOIN - returns only matching rows from both tables.
    /// </summary>
    Inner,

    /// <summary>
    /// RIGHT JOIN - returns all rows from the right table and matching rows from the left table.
    /// </summary>
    Right,

    /// <summary>
    /// CROSS JOIN - returns the Cartesian product of both tables.
    /// </summary>
    Cross
}

