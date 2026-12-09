namespace SqlTools.SqlBreakdown.Classes;

/// <summary>
/// Defines the contract for SQL clauses with text and optional comments.
/// </summary>
public interface ISqlClause
{
    /// <summary>
    /// Gets or sets the SQL clause text (without comments).
    /// </summary>
    string? Clause { get; set; }

    /// <summary>
    /// Gets or sets any comments associated with this clause.
    /// </summary>
    string? Comment { get; set; }
}

