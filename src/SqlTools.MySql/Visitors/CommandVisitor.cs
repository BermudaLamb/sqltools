using SqlServerCommandVisitor = SqlTools.Visitors.SqlServer.CommandVisitor;

namespace SqlTools.Visitors.MySql;

/// <summary>
/// Writes expressions as MySQL SQL (#178): names in backticks, parameters as <c>@name</c> user variables, booleans
/// as TRUE and FALSE, and strings with their backslashes escaped too, since MySQL reads a backslash in a string as
/// an escape. Everything else is written as the SQL Server visitor writes it.
/// </summary>
public class CommandVisitor : SqlServerCommandVisitor
{
    /// <summary>
    /// Formats an identifier in backticks; a backtick in it is doubled.
    /// </summary>
    /// <param name="identifier">The identifier to format.</param>
    /// <returns>The quoted identifier.</returns>
    protected override string FormatIdentifier(string identifier)
    {
        ArgumentNullException.ThrowIfNull(identifier);
        return $"`{identifier.Replace("`", "``", StringComparison.Ordinal)}`";
    }

    /// <summary>
    /// Formats a parameter name as a MySQL user variable, <c>@name</c>.
    /// </summary>
    /// <param name="parameterName">The parameter name, with or without a leading @ or :.</param>
    /// <returns>The user variable.</returns>
    protected override string FormatParameterName(string parameterName)
    {
        ArgumentNullException.ThrowIfNull(parameterName);
        return $"@{parameterName.TrimStart('@', ':')}";
    }

    /// <summary>
    /// Formats a boolean as MySQL's TRUE or FALSE.
    /// </summary>
    /// <param name="value">The boolean value to format.</param>
    /// <returns>TRUE or FALSE.</returns>
    protected override string FormatBooleanLiteral(bool value) => value ? "TRUE" : "FALSE";

    /// <summary>
    /// Formats a string literal in single quotes, with each backslash and single quote escaped.
    /// </summary>
    /// <param name="value">The string value to format.</param>
    /// <returns>The string literal.</returns>
    protected override string FormatStringLiteral(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return $"'{value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("'", "''", StringComparison.Ordinal)}'";
    }
}
