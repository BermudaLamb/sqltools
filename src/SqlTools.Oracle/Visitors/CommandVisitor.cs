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

    // Booleans stay 1 and 0: Oracle SQL before 23ai has no BOOLEAN type. Strings double their quotes, and a
    // case-insensitive LIKE compares UPPER() of both sides, as SQL Server's do.
}
