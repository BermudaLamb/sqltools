using SqlTools.Breakdowns.SqlAnywhere;
using SqlServerStatementParser = SqlTools.Statements.SqlServer.StatementParser;
using TokenType = SqlTools.SqlBreakdown.Enums.SQL.TokenType;

namespace SqlTools.Statements.SqlAnywhere;

/// <summary>
/// Reads the clauses, comments and parameters of SQL Anywhere SQL (#184). SQL Anywhere's SELECT has T-SQL's clauses,
/// with CTEs, window functions, UNION, INTERSECT and EXCEPT, and names in double quotes or square brackets, so this is
/// SQL Server's parser, with the parameters of the dialect it's made for:
/// <list type="bullet">
/// <item>Watcom SQL: <c>?</c> and <c>:name</c> host variables.</item>
/// <item>Transact-SQL: <c>@name</c> variables, <c>@@name</c> globals that aren't parameters, and <c>?</c>.</item>
/// </list>
/// </summary>
public class StatementParser : SqlServerStatementParser
{
    /// <summary>
    /// Initializes a new instance of the <see cref="StatementParser"/> class for Watcom SQL.
    /// </summary>
    public StatementParser() : this(SqlAnywhereSyntax.Watcom)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="StatementParser"/> class for a dialect.
    /// </summary>
    /// <param name="syntax">Watcom SQL or Transact-SQL.</param>
    public StatementParser(SqlAnywhereSyntax syntax)
    {
        Syntax = syntax;
    }

    /// <summary>
    /// Gets the dialect the parser reads parameters in.
    /// </summary>
    public SqlAnywhereSyntax Syntax { get; }

    /// <summary>
    /// Extracts the parameters, as written: <c>?</c> and <c>:name</c> in Watcom SQL, <c>@name</c> and <c>?</c> in
    /// Transact-SQL. Text in strings, quoted names and comments is left out.
    /// </summary>
    /// <param name="parameters">The parameter dictionary to populate.</param>
    /// <param name="sql">The SQL statement to extract parameters from.</param>
    public override void ExtractParameters(Dictionary<string, object> parameters, string sql)
    {
        if (parameters is null || string.IsNullOrEmpty(sql)) return;

        ExtractParameters(parameters, sql, Syntax == SqlAnywhereSyntax.Watcom
            ? @"\?|(?<![:\w]):[\p{L}_][\w$#@]*"
            : @"\?|(?<![@\w])@[\p{L}_][\w$#]*");
    }

    /// <summary>
    /// Tokenizes the SQL as SQL Server's parser does, without the words of variables, host variables and qualified
    /// names, so a keyword in <c>:from</c>, <c>@order</c> or <c>t.end</c> starts no clause.
    /// </summary>
    /// <param name="sql">The SQL statement to tokenize.</param>
    /// <returns>List of tokens with type, value, and position.</returns>
    protected override List<(TokenType type, string value, int position)> TokenizeSql(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);
        return base.TokenizeSql(sql).FindAll(token => token.position == 0 || sql[token.position - 1] is not (':' or '@' or '.'));
    }
}
