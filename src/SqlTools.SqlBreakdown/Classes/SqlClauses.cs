namespace SqlTools.SqlBreakdown.Classes;

/// <summary>
/// Helper structure to hold parsed SQL clauses.
/// </summary>
public sealed class SqlClauses
{
    /// <summary>
    /// Gets or sets the SELECT clause. Can be parsed into Expression objects.
    /// </summary>
    public ISqlExpressionClause? SelectClause { get; set; }

    /// <summary>
    /// Gets or sets the FROM clause.
    /// </summary>
    public ISqlClause? FromClause { get; set; }

    /// <summary>
    /// Gets or sets the WHERE clause. Can be parsed into Expression objects.
    /// </summary>
    public ISqlExpressionClause? WhereClause { get; set; }

    /// <summary>
    /// Gets or sets the GROUP BY clause. Can be parsed into Expression objects.
    /// </summary>
    public ISqlExpressionClause? GroupByClause { get; set; }

    /// <summary>
    /// Gets or sets the HAVING clause. Can be parsed into Expression objects.
    /// </summary>
    public ISqlExpressionClause? HavingClause { get; set; }

    /// <summary>
    /// Gets or sets the ORDER BY clause. Can be parsed into Expression objects.
    /// </summary>
    public ISqlExpressionClause? OrderByClause { get; set; }

    /// <summary>
    /// Creates a copy of this SqlClauses object.
    /// </summary>
    /// <returns>A new SqlClauses object with the same clause references.</returns>
    public SqlClauses Copy()
    {
        return new SqlClauses
        {
            SelectClause = SelectClause,
            FromClause = FromClause,
            WhereClause = WhereClause,
            GroupByClause = GroupByClause,
            HavingClause = HavingClause,
            OrderByClause = OrderByClause
        };
    }
}

