using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.Statements.MySql;

namespace SqlTools.Breakdowns.MariaDb;

/// <summary>
/// MariaDB-specific collection for the statements of a script (#179). A script is split as the mariadb client does:
/// at each <c>;</c> outside strings, comments and compound statements, FOR loops too, and at the delimiter a
/// <c>DELIMITER</c> line sets. Each statement is broken down by <see cref="StatementBreakdown"/>.
/// </summary>
public class QueryBreakdownCollection : MySql.QueryBreakdownCollection
{
    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdownCollection"/> class for MariaDB.
    /// </summary>
    public QueryBreakdownCollection() : base()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdownCollection"/> class with initial breakdowns.
    /// </summary>
    /// <param name="breakdowns">The initial breakdowns; none when null.</param>
    public QueryBreakdownCollection(IEnumerable<ISqlBreakdown> breakdowns) : base(breakdowns)
    {
    }

    /// <summary>
    /// Gets the collection's queries (SELECT statements), in order. One after SET STATEMENT is in its
    /// <see cref="SetStatementBreakdown"/>, not here.
    /// </summary>
    public new IReadOnlyList<QueryBreakdown> QueryBreakdowns => Breakdowns.OfType<QueryBreakdown>().ToList();

    /// <summary>
    /// Splits a MariaDB script into its statements, trimmed, without their delimiters and the <c>DELIMITER</c> lines.
    /// </summary>
    /// <param name="script">The script.</param>
    /// <returns>The statements, in order.</returns>
    public static new IReadOnlyList<string> SplitStatements(string script) => ScriptSplitter.Split(script, mariaDb: true);

    /// <summary>
    /// Gets the collection as a script for the mariadb client. A statement with semicolons of its own, such as a block,
    /// is written between <c>DELIMITER //</c> and <c>DELIMITER ;</c> lines.
    /// </summary>
    /// <returns>The script.</returns>
    public string GetMariaDbScript() => GetMySqlScript();

    internal override List<ISqlBreakdown> ReadScript(string script)
        => ScriptSplitter.Split(script, mariaDb: true).ConvertAll(statement => StatementBreakdown.Parse(statement));
}
