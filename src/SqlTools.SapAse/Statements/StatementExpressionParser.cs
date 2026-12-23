using SqlServerStatementExpressionParser = SqlTools.Statements.SqlServer.StatementExpressionParser;

namespace SqlTools.Statements.SapAse;

/// <summary>
/// Parses SAP ASE expressions (#183). ASE's are SQL Server's, so this is SQL Server's parser; it adds nothing yet.
/// </summary>
public class StatementExpressionParser : SqlServerStatementExpressionParser
{
    /// <summary>
    /// Initializes a new instance of the <see cref="StatementExpressionParser"/> class.
    /// </summary>
    public StatementExpressionParser()
    {
    }
}
