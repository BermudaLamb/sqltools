using SqlServerCommandVisitor = SqlTools.Visitors.SqlServer.CommandVisitor;

namespace SqlTools.Visitors.SapAse;

/// <summary>
/// Writes expressions as SAP ASE SQL (#183). ASE writes them as SQL Server does: names in square brackets, which ASE
/// reads whatever <c>set quoted_identifier</c> is, <c>@name</c> parameters, strings with <c>''</c> for a quote, and
/// 1 and 0 for true and false.
/// </summary>
public class CommandVisitor : SqlServerCommandVisitor
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CommandVisitor"/> class.
    /// </summary>
    public CommandVisitor()
    {
    }
}
