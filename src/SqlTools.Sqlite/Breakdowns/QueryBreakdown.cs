using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.Sqlite;
using CommandVisitor = SqlTools.Visitors.Sqlite.CommandVisitor;
using SqlServerQueryBreakdown = SqlTools.Breakdowns.SqlServer.QueryBreakdown;

namespace SqlTools.Breakdowns.Sqlite;

/// <summary>
/// Represents a SQLite SELECT breakdown with all clauses (#180). Handles names in double quotes, brackets or
/// backticks, SQLite's parameters as written, and <c>LIMIT n OFFSET m</c> paging, which needs no ORDER BY.
/// </summary>
public class QueryBreakdown : SqlServerQueryBreakdown
{
    private static readonly StatementParser SqliteParser = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdown"/> class.
    /// </summary>
    public QueryBreakdown() : base()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdown"/> class with its clauses.
    /// </summary>
    /// <param name="selectClause">The SELECT clause.</param>
    /// <param name="fromClause">The FROM clause.</param>
    /// <param name="whereClause">The WHERE clause, or none.</param>
    /// <param name="orderByClause">The ORDER BY clause, or none.</param>
    public QueryBreakdown(string selectClause, string fromClause, string whereClause = "", string orderByClause = "")
        : base()
    {
        SqliteParser.PopulateClauseWithComments(selectClause, SelectClause);
        SqliteParser.PopulateClauseWithComments(fromClause, FromClause);
        SqliteParser.PopulateClauseWithComments(whereClause, WhereClause);
        SqliteParser.PopulateClauseWithComments(orderByClause, OrderByClause);
    }

    /// <summary>
    /// Adds a parameter, named as given: <c>?1</c>, <c>:name</c>, <c>@name</c> or <c>$name</c>.
    /// </summary>
    /// <param name="parameterName">The parameter name. One without a prefix gets an @.</param>
    /// <param name="value">The parameter value.</param>
    public new void AddParameter(string parameterName, object value)
    {
        var name = CommandVisitor.ParameterName(parameterName);
        base.AddParameter(name, value);
        if (name[0] == '@') return;

        // The base keys every name with an @ in front.
        Parameters.Remove($"@{name}");
        Parameters[name] = value;
    }

    /// <summary>
    /// Adds an expression to the SELECT clause, written with SQLite's quoting and parameters.
    /// </summary>
    /// <param name="expression">The expression to add.</param>
    /// <param name="comment">Optional comment to add with the expression.</param>
    public new void AddSelectExpression(Expression expression, string? comment = null)
        => AddItem(SelectClause, expression, comment);

    /// <summary>
    /// Adds an expression to the WHERE clause, written with SQLite's quoting and parameters.
    /// </summary>
    /// <param name="expression">The expression to add.</param>
    /// <param name="comment">Optional comment to add with the expression.</param>
    /// <param name="operation">The logical operation ("and" or "or"). Defaults to "and".</param>
    public new void AddWhereExpression(Expression expression, string? comment = null, string operation = "and")
        => AddCondition(WhereClause, expression, comment, operation);

    /// <summary>
    /// Adds an expression to the GROUP BY clause, written with SQLite's quoting and parameters.
    /// </summary>
    /// <param name="expression">The expression to add.</param>
    /// <param name="comment">Optional comment to add with the expression.</param>
    public override void AddGroupByExpression(Expression expression, string? comment = null)
        => AddItem(GroupByClause, expression, comment);

    /// <summary>
    /// Adds an expression to the ORDER BY clause, written with SQLite's quoting and parameters.
    /// </summary>
    /// <param name="expression">The expression to add.</param>
    /// <param name="comment">Optional comment to add with the expression.</param>
    public override void AddOrderByExpression(Expression expression, string? comment = null)
        => AddItem(OrderByClause, expression, comment);

    /// <summary>
    /// Adds an expression to the HAVING clause, written with SQLite's quoting and parameters.
    /// </summary>
    /// <param name="expression">The expression to add.</param>
    /// <param name="comment">Optional comment to add with the expression.</param>
    /// <param name="operation">The logical operation ("and" or "or"). Defaults to "and".</param>
    public override void AddHavingExpression(Expression expression, string? comment = null, string operation = "and")
        => AddCondition(HavingClause, expression, comment, operation);

    /// <summary>
    /// Parses a SQLite SELECT statement.
    /// </summary>
    /// <param name="sql">The SQL statement to parse.</param>
    /// <returns>The parsed query.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new QueryBreakdown Parse(string sql) => SqliteParsing.Parse<QueryBreakdown>(sql, TryParse);

    /// <summary>
    /// Attempts to parse a SQLite SELECT statement.
    /// </summary>
    /// <param name="sql">The SQL statement to parse.</param>
    /// <param name="result">The parsed query if successful, or null if parsing failed.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out QueryBreakdown result) => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a SQLite SELECT statement. A closing semicolon is left out.
    /// </summary>
    /// <param name="sql">The SQL statement to parse.</param>
    /// <param name="result">The parsed query if successful, or null if parsing failed.</param>
    /// <param name="errorMessage">Why parsing failed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out QueryBreakdown result, out string errorMessage)
        => SqliteParsing.TryParse<QueryBreakdown>(sql, "[WITH ...] SELECT ...", Read, out result, out errorMessage);

    /// <summary>
    /// Gets the SQL laid out one clause per line, by SQLite's rules for parameters, names and operators (#225).
    /// </summary>
    /// <param name="includeSetupFinish">Whether to include setup and finish clauses.</param>
    /// <returns>The formatted SQL.</returns>
    public override string GetFormattedSql(bool includeSetupFinish = true) => SqlFormatter.FormatSqlite(GetSql(includeSetupFinish));

    /// <summary>
    /// Creates the SQLite expression parser.
    /// </summary>
    /// <returns>A SQLite StatementExpressionParser.</returns>
    protected override IStatementExpressionParser CreateExpressionParser() => new StatementExpressionParser();

    /// <summary>
    /// Appends SQLite's paging on one line (#180): <c>LIMIT n OFFSET m</c>. SQLite has no OFFSET without LIMIT, so
    /// an offset on its own gets <c>LIMIT -1</c>, which means no limit.
    /// </summary>
    /// <param name="sb">The builder accumulating the SQL.</param>
    protected override void AppendPaging(StringBuilder sb)
    {
        if (!IsUsingFetchClause && !IsUsingOffsetClause) return;

        var limit = $"LIMIT {(IsUsingFetchClause ? FetchClause.Clause : "-1")}";
        AppendPagingLine(sb, IsUsingOffsetClause ? $"{limit} OFFSET {OffsetClause.Clause}" : limit);
    }

    /// <summary>
    /// Appends the WITH clause. A parsed one is kept as text, which the base doesn't write.
    /// </summary>
    /// <param name="sb">The builder accumulating the SQL.</param>
    /// <param name="withClauseIndent">Indent used for each CTE's name.</param>
    /// <param name="queryBodyIndent">Indent used for each CTE's query.</param>
    protected override void AppendWithClauseSection(StringBuilder sb, string withClauseIndent, string queryBodyIndent)
    {
        if (WithClauses.Count > 0)
        {
            base.AppendWithClauseSection(sb, withClauseIndent, queryBodyIndent);
            return;
        }

        SqliteParsing.AppendSection(sb, "WITH", new SqlClause { Clause = WithClause });
    }

    private static QueryBreakdown? Read(string statement)
    {
        var text = StatementParser.NumberSwappedLimit(SqliteParser.NormalizeSqlPreservingComments(statement));
        var tokens = SqliteText.Tokenize(text);

        // WITH can also start an INSERT, UPDATE or DELETE.
        var verb = tokens.Find(token => token.Depth == 0 && token.Text is "SELECT" or "INSERT" or "REPLACE" or "UPDATE" or "DELETE");
        if (!verb.Is("SELECT") || !(tokens[0].Is("SELECT") || tokens[0].Is("WITH"))) return null;

        var before = SqliteParsing.Clause(text[..tokens[0].Start]);
        text = text[tokens[0].Start..];
        var query = new QueryBreakdown();
        SqliteParser.ExtractParameters(query.Parameters, text);
        query.ListParsedParameters(query.Parameters.Keys);
        if (SqliteParser.TryParseWithClause(text, out var cte, out var main))
        {
            query.WithClause = cte;
            text = main;
        }

        if (!SqliteParser.TryParseSelectStatement(text, out var clauses, out _)) return null;

        query.ApplyClauses(clauses);
        AddComment(query.SelectClause, before.Comment);
        return query;
    }

    // Adds an item to a comma-separated clause, such as SELECT's columns.
    private static void AddItem(ISqlClause clause, Expression expression, string? comment)
    {
        var sql = ToSql(expression);
        clause.Clause = string.IsNullOrWhiteSpace(clause.Clause) ? sql : $"{clause.Clause}, {sql}";
        AddComment(clause, comment);
    }

    private static void AddCondition(ISqlClause clause, Expression expression, string? comment, string operation)
        => AppendToClause(clause, ToSql(expression), operation, comment);

    private static void AddComment(ISqlClause clause, string? comment)
    {
        if (string.IsNullOrWhiteSpace(comment)) return;
        clause.Comment = string.IsNullOrWhiteSpace(clause.Comment) ? comment : $"{clause.Comment} {comment}";
    }

    private static string ToSql(Expression expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        return expression.Accept(new CommandVisitor());
    }
}
