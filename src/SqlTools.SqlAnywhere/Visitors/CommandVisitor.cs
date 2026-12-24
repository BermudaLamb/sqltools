using SqlTools.Breakdowns.SqlAnywhere;
using SqlServerCommandVisitor = SqlTools.Visitors.SqlServer.CommandVisitor;

namespace SqlTools.Visitors.SqlAnywhere;

/// <summary>
/// Writes expressions as SQL Anywhere SQL (#184): names in square brackets, which SQL Anywhere reads in both dialects,
/// strings with <c>''</c> for a quote, 1 and 0 for true and false, and parameters as the dialect has them,
/// <c>:name</c> in Watcom SQL and <c>@name</c> in Transact-SQL.
/// </summary>
public class CommandVisitor : SqlServerCommandVisitor
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CommandVisitor"/> class for Watcom SQL.
    /// </summary>
    public CommandVisitor() : this(SqlAnywhereSyntax.Watcom)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CommandVisitor"/> class for a dialect.
    /// </summary>
    /// <param name="syntax">Watcom SQL or Transact-SQL.</param>
    public CommandVisitor(SqlAnywhereSyntax syntax)
    {
        Syntax = syntax;
    }

    /// <summary>
    /// Gets the dialect the visitor writes parameters in.
    /// </summary>
    public SqlAnywhereSyntax Syntax { get; }

    /// <summary>
    /// Formats a parameter name: <c>:name</c> in Watcom SQL, <c>@name</c> in Transact-SQL, and <c>?</c> as it is.
    /// </summary>
    /// <param name="parameterName">The parameter name, with or without a leading : or @.</param>
    /// <returns>The parameter as the dialect writes it.</returns>
    protected override string FormatParameterName(string parameterName) => ParameterName(parameterName, Syntax);

    /// <summary>The parameter's name with the dialect's prefix; <c>?</c> stays as it is.</summary>
    internal static string ParameterName(string name, SqlAnywhereSyntax syntax)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (name == "?") return name;

        var bare = name.TrimStart(':', '@');
        return syntax == SqlAnywhereSyntax.Watcom ? $":{bare}" : $"@{bare}";
    }
}
