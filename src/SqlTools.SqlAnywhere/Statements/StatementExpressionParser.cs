using SqlServerStatementExpressionParser = SqlTools.Statements.SqlServer.StatementExpressionParser;

namespace SqlTools.Statements.SqlAnywhere;

/// <summary>
/// Parses SQL Anywhere expressions (#184). They're read with SQL Server's parser; it adds nothing yet.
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
