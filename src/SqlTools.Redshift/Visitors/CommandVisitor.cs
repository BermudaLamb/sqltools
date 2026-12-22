using PostgreSqlCommandVisitor = SqlTools.Visitors.PostgreSql.CommandVisitor;

namespace SqlTools.Visitors.Redshift;

/// <summary>
/// Writes expressions as Redshift SQL (#182). Redshift writes them as PostgreSQL does: names in double quotes,
/// <c>$1</c> parameters, strings with <c>''</c> for a quote, <c>true</c> and <c>false</c>, and ILIKE.
/// </summary>
public class CommandVisitor : PostgreSqlCommandVisitor
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CommandVisitor"/> class that numbers parameters from 1 as they come.
    /// </summary>
    public CommandVisitor()
    {
    }

    // For a query, which keeps the number of each of its parameters.
    internal CommandVisitor(Func<string, int> numberOf) : base(numberOf)
    {
    }
}
