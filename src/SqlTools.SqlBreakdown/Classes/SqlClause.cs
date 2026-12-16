using System.Diagnostics.CodeAnalysis;

namespace SqlTools.SqlBreakdown.Classes;

/// <summary>
/// Represents a SQL clause with its text and any associated comments.
/// </summary>
/// <remarks>
/// The Comment property can be used to preserve SQL comments that were associated with this clause
/// during parsing. This allows for round-trip parsing where comments are not lost.
/// A clause can be set from text and read as text (#246): <c>query.FromClause = "dbo.Customers c";</c> and
/// <c>string from = query.FromClause;</c>. Setting it that way replaces the whole clause, so its comment goes too. Set
/// <see cref="Clause"/> to keep the comment.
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

    /// <summary>Makes a clause from its text, as in <c>query.FromClause = "dbo.Customers c";</c>.</summary>
    /// <param name="text">The text. Null makes an empty clause.</param>
    /// <returns>The clause, with no comment.</returns>
    public static implicit operator SqlClause(string? text) => FromString(text);

    /// <summary>Makes a clause from its text, for languages without implicit conversions.</summary>
    /// <param name="text">The text. Null makes an empty clause.</param>
    /// <returns>The clause, with no comment.</returns>
    public static SqlClause FromString(string? text) => new SqlClause { Clause = text ?? string.Empty };

    /// <summary>Reads a clause as its text, without its comment.</summary>
    /// <param name="clause">The clause.</param>
    /// <returns>The text, empty when the clause has none, or null when there's no clause.</returns>
    [return: NotNullIfNotNull(nameof(clause))]
    public static implicit operator string?(SqlClause? clause) => clause?.ToString();

    /// <summary>The clause's text, without its comment.</summary>
    /// <returns>The text, empty when the clause has none.</returns>
    public sealed override string ToString() => Clause ?? string.Empty;
}

