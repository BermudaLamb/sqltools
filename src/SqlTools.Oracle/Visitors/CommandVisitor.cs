using System.Globalization;
using SqlTools.SqlBreakdown.Expressions.Literals;
using SqlServerCommandVisitor = SqlTools.Visitors.SqlServer.CommandVisitor;

namespace SqlTools.Visitors.Oracle;

/// <summary>
/// Implements the visitor pattern to convert SQL expression objects into Oracle-compatible SQL command strings (#170).
/// Inherits from SqlServer.CommandVisitor and overrides only the dialect-specific formatting methods.
/// </summary>
public class CommandVisitor : SqlServerCommandVisitor
{
    /// <summary>
    /// Formats an identifier for Oracle using double-quote quoting, which keeps its case.
    /// </summary>
    /// <param name="identifier">The identifier to format.</param>
    /// <returns>The quoted identifier.</returns>
    protected override string FormatIdentifier(string identifier) => $"\"{identifier}\"";

    /// <summary>
    /// Formats a parameter name as an Oracle bind parameter, <c>:name</c>.
    /// </summary>
    /// <param name="parameterName">The parameter name to format, with or without a leading @ or :.</param>
    /// <returns>The bind parameter.</returns>
    protected override string FormatParameterName(string parameterName)
    {
        ArgumentNullException.ThrowIfNull(parameterName);
        return $":{parameterName.TrimStart('@', ':')}";
    }

    /// <summary>
    /// Writes a date as <c>DATE '2024-07-01'</c>, and one with a time as <c>TIMESTAMP '2024-07-01 10:30:00.000'</c>
    /// (#228). Oracle reads a plain string with the session's date format, which is usually another one.
    /// </summary>
    /// <param name="dateTimeLiteral">The date.</param>
    /// <returns>The literal.</returns>
    public override string VisitDateTimeLiteralExpression(DateTimeLiteralExpression dateTimeLiteral)
    {
        ArgumentNullException.ThrowIfNull(dateTimeLiteral);
        var value = dateTimeLiteral.Value;
        return value.TimeOfDay == TimeSpan.Zero
            ? string.Create(CultureInfo.InvariantCulture, $"DATE '{value:yyyy-MM-dd}'")
            : string.Create(CultureInfo.InvariantCulture, $"TIMESTAMP '{value:yyyy-MM-dd HH:mm:ss.fff}'");
    }

    // Booleans stay 1 and 0: Oracle SQL before 23ai has no BOOLEAN type. Strings double their quotes, and a
    // case-insensitive LIKE compares UPPER() of both sides, as SQL Server's do.
}
