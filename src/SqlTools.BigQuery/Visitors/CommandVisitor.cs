using SqlServerCommandVisitor = SqlTools.Visitors.SqlServer.CommandVisitor;

namespace SqlTools.Visitors.BigQuery;

/// <summary>
/// Writes expressions as GoogleSQL (#181): names in backticks, <c>@name</c> and <c>?</c> parameters, and strings with
/// backslash escapes, since GoogleSQL doesn't read a doubled quote as one.
/// </summary>
public class CommandVisitor : SqlServerCommandVisitor
{
    /// <summary>
    /// Formats a name in one pair of backticks, dots and dashes included, as in <c>`my-project.sales.orders`</c>.
    /// </summary>
    /// <param name="identifier">The name.</param>
    /// <returns>The name in backticks.</returns>
    protected override string FormatIdentifier(string identifier)
    {
        ArgumentNullException.ThrowIfNull(identifier);
        return $"`{Escaped(identifier, '`')}`";
    }

    /// <summary>
    /// Formats a parameter: <c>?</c> as it is, and a name with one @ in front.
    /// </summary>
    /// <param name="parameterName">The parameter's name, with or without its @.</param>
    /// <returns>The parameter.</returns>
    protected override string FormatParameterName(string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(parameterName);
        return parameterName == "?" ? parameterName : $"@{parameterName.TrimStart('@')}";
    }

    /// <summary>
    /// Formats a boolean.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>TRUE or FALSE.</returns>
    protected override string FormatBooleanLiteral(bool value) => value ? "TRUE" : "FALSE";

    /// <summary>
    /// Formats a string in single quotes, on one line.
    /// </summary>
    /// <param name="value">The text.</param>
    /// <returns>The string literal.</returns>
    protected override string FormatStringLiteral(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return $"'{Escaped(value, '\'')}'";
    }

    private static string Escaped(string text, char quote)
        => text.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace(quote.ToString(), $"\\{quote}", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal);
}
