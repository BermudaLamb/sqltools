using SqlTools.SqlBreakdown.Enums.SQL;

namespace SqlTools.SqlBreakdown.Classes;

/// <summary>
/// An ORDER BY clause (#237). Add its columns one at a time, each with its own direction, or set
/// <see cref="SqlClause.Clause"/> to the whole clause as text.
/// </summary>
/// <example>
/// <code>
/// query.OrderByClause.Add("c.Name");
/// query.OrderByClause.Add("Revenue", SortDirection.Descending);
/// // ORDER BY c.Name, Revenue DESC
/// </code>
/// </example>
public class OrderByClause : SqlExpressionClause
{
    /// <summary>Initializes a new instance of the <see cref="OrderByClause"/> class, with no columns.</summary>
    public OrderByClause() : base(splitOnComma: true)
    {
    }

    /// <summary>Adds a column after the ones already there.</summary>
    /// <param name="column">One column or expression, without its direction, such as <c>c.Name</c>.</param>
    /// <param name="direction">The direction. Ascending is SQL's default, so it isn't written.</param>
    /// <exception cref="ArgumentException"><paramref name="column"/> is null or blank.</exception>
    public void Add(string column, SortDirection direction = SortDirection.Ascending)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(column);
        var item = column.Trim() + Suffix(direction);
        Clause = string.IsNullOrWhiteSpace(Clause) ? item : $"{Clause}, {item}";
    }

    private static string Suffix(SortDirection direction) => direction switch
    {
        SortDirection.Ascending => string.Empty,
        SortDirection.Descending => " DESC",
        _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, "The direction is Ascending or Descending."),
    };
}
