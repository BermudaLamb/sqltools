namespace SqlTools.SqlBreakdown.Classes;

/// <summary>
/// Represents a SQL clause with its text and any associated comments.
/// </summary>
/// <remarks>
/// The Comment property can be used to preserve SQL comments that were associated with this clause
/// during parsing. This allows for round-trip parsing where comments are not lost.
/// </remarks>
public class SqlClause : ISqlClause
{
    /// <summary>
    /// Gets or sets the SQL clause text (without comments).
    /// </summary>
    public string? Clause { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets any comments associated with this clause.
    /// </summary>
    public string? Comment { get; set; }
}

