using SqlServerStatementParser = SqlTools.Statements.SqlServer.StatementParser;

namespace SqlTools.Statements.SapAse;

/// <summary>
/// Reads the clauses, comments and parameters of SAP ASE SQL (#183). ASE's Transact-SQL is the language SQL Server's
/// grew from, so this is SQL Server's parser: <c>@name</c> parameters, <c>@@name</c> globals that aren't parameters,
/// and names in brackets or double quotes. ASE combines queries with UNION alone: it has no INTERSECT or EXCEPT.
/// </summary>
public class StatementParser : SqlServerStatementParser
{
    /// <summary>
    /// Gets the operators that combine queries: ASE has only UNION and UNION ALL.
    /// </summary>
    /// <returns>The operators.</returns>
    protected override string[] GetSetOperators() => ["UNION"];
}
