namespace SqlTools.Query;

/// <summary>How a <see cref="TableJoin"/> joins its table to the ones before it.</summary>
public enum JoinType
{
    /// <summary>INNER JOIN: only the rows that match on both sides.</summary>
    Inner,

    /// <summary>LEFT JOIN: every row from the tables before, matched or not.</summary>
    Left,

    /// <summary>RIGHT JOIN: every row from the joined table, matched or not.</summary>
    Right,

    /// <summary>FULL JOIN: every row from both sides.</summary>
    Full,

    /// <summary>CROSS JOIN: every row paired with every row; it has no ON.</summary>
    Cross,
}
