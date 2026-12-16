using System.Globalization;

namespace SqlTools.SqlBreakdown.Classes;

/// <summary>
/// A clause that is a number of rows: OFFSET's or FETCH's (#236). Assign a whole number, as in
/// <c>query.OffsetClause = 20;</c>, or text for anything else, such as the parameter in
/// <c>query.OffsetClause = "@skip";</c>.
/// </summary>
public class RowCountClause : SqlClause
{
    /// <summary>Makes a clause from a number of rows.</summary>
    /// <param name="rows">The number of rows, zero or more.</param>
    /// <returns>The clause, with the number as its text.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="rows"/> is negative.</exception>
    public static implicit operator RowCountClause(long rows) => FromInt64(rows);

    /// <summary>Makes a clause from a number of rows, for languages without implicit conversions.</summary>
    /// <param name="rows">The number of rows, zero or more.</param>
    /// <returns>The clause, with the number as its text.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="rows"/> is negative.</exception>
    public static RowCountClause FromInt64(long rows)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(rows);
        return new RowCountClause { Clause = rows.ToString(CultureInfo.InvariantCulture) };
    }

    /// <summary>Makes a clause from its text, as in <c>query.OffsetClause = "@skip";</c>.</summary>
    /// <param name="text">The text. Null makes an empty clause.</param>
    /// <returns>The clause, with no comment.</returns>
    public static implicit operator RowCountClause(string? text) => FromString(text);

    /// <summary>Makes a clause from its text, for languages without implicit conversions.</summary>
    /// <param name="text">The text. Null makes an empty clause.</param>
    /// <returns>The clause, with no comment.</returns>
    public static new RowCountClause FromString(string? text) => new RowCountClause { Clause = text ?? string.Empty };
}
