namespace SqlTools.SqlBreakdown.Classes;

/// <summary>
/// Helper structure to hold parsed SQL clauses.
/// </summary>
public sealed class SqlClauses
{
    private SqlExpressionClause? _selectClause;
    private SqlExpressionClause? _groupByClause;

    /// <summary>
    /// Gets or sets the SELECT clause. Can be parsed into Expression objects.
    /// </summary>
    public SqlExpressionClause? SelectClause
    {
        get => _selectClause;
        set => _selectClause = value?.AsColumnList();
    }

    /// <summary>
    /// Gets or sets the FROM clause.
    /// </summary>
    public SqlClause? FromClause { get; set; }

    /// <summary>
    /// Gets or sets the WHERE clause. Can be parsed into Expression objects.
    /// </summary>
    public SqlExpressionClause? WhereClause { get; set; }

    /// <summary>
    /// Gets or sets the GROUP BY clause. Can be parsed into Expression objects.
    /// </summary>
    public SqlExpressionClause? GroupByClause
    {
        get => _groupByClause;
        set => _groupByClause = value?.AsColumnList();
    }

    /// <summary>
    /// Gets or sets the HAVING clause. Can be parsed into Expression objects.
    /// </summary>
    public SqlExpressionClause? HavingClause { get; set; }

    /// <summary>
    /// Gets or sets the ORDER BY clause. Can be parsed into Expression objects.
    /// </summary>
    public OrderByClause? OrderByClause { get; set; }

    /// <summary>
    /// Gets or sets the queries combined with the first one, each after its operator, such as
    /// <c>UNION ALL SELECT id FROM b</c> (#219). The ORDER BY and paging after them are the whole query's.
    /// </summary>
    public SqlClause? SetOperationClause { get; set; }

    /// <summary>
    /// Gets or sets the OFFSET clause: the number of rows to skip, such as <c>10</c> or <c>@skip</c> (#190).
    /// </summary>
    public RowCountClause? OffsetClause { get; set; }

    /// <summary>
    /// Gets or sets the FETCH clause: the number of rows to return, such as <c>20</c>; LIMIT's in PostgreSQL and
    /// Snowflake (#191).
    /// </summary>
    public RowCountClause? FetchClause { get; set; }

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
            OrderByClause = OrderByClause,
            SetOperationClause = SetOperationClause,
            OffsetClause = OffsetClause,
            FetchClause = FetchClause
        };
    }
}

