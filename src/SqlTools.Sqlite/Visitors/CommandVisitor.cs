using SqlServerCommandVisitor = SqlTools.Visitors.SqlServer.CommandVisitor;

namespace SqlTools.Visitors.Sqlite;

/// <summary>
/// Implements the visitor pattern to convert SQL expression objects into SQLite-compatible SQL command strings (#180).
/// Booleans stay 1 and 0, which every version reads; TRUE and FALSE came with 3.23.
/// </summary>
public class CommandVisitor : SqlServerCommandVisitor
{
    /// <summary>
    /// Formats an identifier in double quotes, doubling any quote in it.
    /// </summary>
    /// <param name="identifier">The identifier to format.</param>
    /// <returns>The quoted identifier.</returns>
    protected override string FormatIdentifier(string identifier)
    {
        ArgumentNullException.ThrowIfNull(identifier);
        return $"\"{identifier.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }

    /// <summary>
    /// Formats a parameter name.
    /// </summary>
    /// <param name="parameterName">The parameter name to format.</param>
    /// <returns>The name as given when it starts with ?, :, @ or $; otherwise with an @ in front.</returns>
    protected override string FormatParameterName(string parameterName) => ParameterName(parameterName);

    /// <summary>The name with its prefix: the one it has, or @.</summary>
    internal static string ParameterName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return name[0] is '?' or ':' or '@' or '$' ? name : $"@{name}";
    }
}
