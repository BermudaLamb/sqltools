using SqlTools.SqlBreakdown.Enums.SQL;

namespace SqlTools.SqlBreakdown.Classes;

/// <summary>
/// An ORDER BY clause (#237). Add its columns one at a time, each with its own direction, or set
/// the whole clause as text, as in <c>query.OrderByClause = "c.Name, Revenue DESC";</c>.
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

    /// <summary>Makes an ORDER BY clause from its text, as in <c>query.OrderByClause = "c.Name";</c>.</summary>
    /// <param name="text">The text. Null makes an empty clause.</param>
    /// <returns>The clause, with no comment.</returns>
    public static implicit operator OrderByClause(string? text) => FromString(text);

    /// <summary>Makes an ORDER BY clause from its text, for languages without implicit conversions.</summary>
    /// <param name="text">The text. Null makes an empty clause.</param>
    /// <returns>The clause, with no comment.</returns>
    public static new OrderByClause FromString(string? text) => new OrderByClause { Clause = text ?? string.Empty };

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
