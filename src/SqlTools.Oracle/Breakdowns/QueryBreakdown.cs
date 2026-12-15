using System.Collections;
using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.SqlBreakdown.Utilities;
using CommandVisitor = SqlTools.Visitors.Oracle.CommandVisitor;
using SqlServerQueryBreakdown = SqlTools.Breakdowns.SqlServer.QueryBreakdown;
using StatementExpressionParser = SqlTools.Statements.Oracle.StatementExpressionParser;
using StatementParser = SqlTools.Statements.Oracle.StatementParser;

namespace SqlTools.Breakdowns.Oracle;

/// <summary>
/// Represents an Oracle (12c and later) SELECT breakdown with all clauses (#170).
/// Handles <c>:name</c> and <c>:1</c> bind parameters, double-quoted identifiers, and 12c's
/// <c>OFFSET n ROWS FETCH NEXT m ROWS ONLY</c> paging, which Oracle allows without ORDER BY.
/// </summary>
public class QueryBreakdown : SqlServerQueryBreakdown
{
    private static readonly StatementParser OracleParserInstance = new StatementParser();

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdown"/> class.
    /// </summary>
    public QueryBreakdown() : base()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdown"/> class with SELECT and FROM clauses.
    /// </summary>
    /// <param name="selectClause">The SELECT clause.</param>
    /// <param name="fromClause">The FROM clause, such as <c>DUAL</c>.</param>
    public QueryBreakdown(string selectClause, string fromClause) : base()
    {
        OracleParserInstance.PopulateClauseWithComments(selectClause, SelectClause);
        OracleParserInstance.PopulateClauseWithComments(fromClause, FromClause);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdown"/> class with SELECT, FROM, and WHERE clauses.
    /// </summary>
    /// <param name="selectClause">The SELECT clause.</param>
    /// <param name="fromClause">The FROM clause.</param>
    /// <param name="whereClause">The WHERE clause.</param>
    public QueryBreakdown(string selectClause, string fromClause, string whereClause)
        : this(selectClause, fromClause)
    {
        if (!string.IsNullOrEmpty(whereClause))
        {
            OracleParserInstance.PopulateClauseWithComments(whereClause, WhereClause);
        }
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdown"/> class with SELECT, FROM, WHERE, and ORDER BY clauses.
    /// </summary>
    /// <param name="selectClause">The SELECT clause.</param>
    /// <param name="fromClause">The FROM clause.</param>
    /// <param name="whereClause">The WHERE clause.</param>
    /// <param name="orderByClause">The ORDER BY clause.</param>
    public QueryBreakdown(string selectClause, string fromClause, string whereClause, string orderByClause)
        : this(selectClause, fromClause, whereClause)
    {
        if (!string.IsNullOrEmpty(orderByClause))
        {
            OracleParserInstance.PopulateClauseWithComments(orderByClause, OrderByClause);
        }
    }

    /// <summary>
    /// Adds a parameter as an Oracle bind parameter, <c>:name</c>.
    /// </summary>
    /// <param name="parameterName">The parameter name, with or without a leading : or @.</param>
    /// <param name="value">The parameter value.</param>
    public new void AddParameter(string parameterName, object value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(parameterName);
        var name = $":{parameterName.TrimStart('@', ':')}";

        // The base adds the name to the list, replacing the parser's value-less placeholder, and keys the
        // dictionary with an @ in front; Oracle's key is the bind parameter itself.
        base.AddParameter(name, value);
        Parameters.Remove($"@{name}");
        Parameters[name] = value;
    }

    /// <summary>
    /// Adds an expression to the SELECT clause, written with Oracle's quoting and bind parameters.
    /// </summary>
    /// <param name="expression">The expression to add.</param>
    /// <param name="comment">Optional comment to add with the expression.</param>
    public new void AddSelectExpression(Expression expression, string? comment = null)
        => AppendListItem(SelectClause, ToOracleSql(expression), comment);

    /// <summary>
    /// Adds an expression to the WHERE clause, written with Oracle's quoting and bind parameters.
    /// </summary>
    /// <param name="expression">The expression to add.</param>
    /// <param name="comment">Optional comment to add with the expression.</param>
    /// <param name="operation">The logical operation ("and" or "or"). Defaults to "and".</param>
    public new void AddWhereExpression(Expression expression, string? comment = null, string operation = "and")
        => AppendToClause(WhereClause, ToOracleSql(expression), operation, comment);

    /// <summary>
    /// Adds an expression to the GROUP BY clause, written with Oracle's quoting and bind parameters.
    /// </summary>
    /// <param name="expression">The expression to add.</param>
    /// <param name="comment">Optional comment to add with the expression.</param>
    public override void AddGroupByExpression(Expression expression, string? comment = null)
        => AppendListItem(GroupByClause, ToOracleSql(expression), comment);

    /// <summary>
    /// Adds an expression to the ORDER BY clause, written with Oracle's quoting and bind parameters.
    /// </summary>
    /// <param name="expression">The expression to add.</param>
    /// <param name="comment">Optional comment to add with the expression.</param>
    public override void AddOrderByExpression(Expression expression, string? comment = null)
        => AppendListItem(OrderByClause, ToOracleSql(expression), comment);

    /// <summary>
    /// Adds an expression to the HAVING clause, written with Oracle's quoting and bind parameters.
    /// </summary>
    /// <param name="expression">The expression to add.</param>
    /// <param name="comment">Optional comment to add with the expression.</param>
    /// <param name="operation">The logical operation ("and" or "or"). Defaults to "and".</param>
    public override void AddHavingExpression(Expression expression, string? comment = null, string operation = "and")
        => AppendToClause(HavingClause, ToOracleSql(expression), operation, comment);

    /// <summary>
    /// Parses an Oracle SELECT statement and populates the query breakdown.
    /// </summary>
    /// <param name="sql">The SQL statement to parse.</param>
    /// <returns>A new QueryBreakdown instance with parsed components.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new QueryBreakdown Parse(string sql)
    {
        if (string.IsNullOrWhiteSpace(sql))
        {
            throw new ArgumentNullException(nameof(sql), "SQL statement cannot be null or empty.");
        }

        if (!TryParse(sql, out var result, out var error))
        {
            throw new FormatException($"Failed to parse SQL statement: {error}");
        }

        return result;
    }

    /// <summary>
    /// Attempts to parse an Oracle SELECT statement.
    /// </summary>
    /// <param name="sql">The SQL statement to parse.</param>
    /// <param name="result">The resulting QueryBreakdown if successful.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out QueryBreakdown result)
        => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse an Oracle SELECT statement. A closing semicolon is left out.
    /// </summary>
    /// <param name="sql">The SQL statement to parse.</param>
    /// <param name="result">The resulting QueryBreakdown if successful.</param>
    /// <param name="errorMessage">The error message if parsing fails.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out QueryBreakdown result, out string errorMessage)
    {
        result = new QueryBreakdown();
        if (string.IsNullOrWhiteSpace(sql))
        {
            errorMessage = "SQL statement cannot be null or empty.";
            return false;
        }

        try
        {
            return TryParseCore(sql, out result, out errorMessage);
        }
        catch (Exception ex)
        {
            errorMessage = $"Unexpected error during parsing: {ex.Message}";
            return false;
        }
    }

    private static bool TryParseCore(string sql, out QueryBreakdown result, out string errorMessage)
    {
        result = new QueryBreakdown();
        var parser = OracleParserInstance;
        sql = TopLevelSql.TrimTrailingSemicolons(parser.NormalizeSqlPreservingComments(sql));

        var setupClauses = new List<string>();
        sql = parser.ExtractSetupClauses(sql, setupClauses);

        var finishClauses = new ArrayList();
        sql = parser.ExtractFinishClauses(sql, finishClauses);

        // Parameters are found in the whole statement, so the CTEs' count too.
        var statementSql = sql;
        if (parser.TryParseWithClause(sql, out var withClause, out var mainQuery))
        {
            sql = mainQuery;
        }

        if (!parser.TryParseSelectStatement(sql, out var clauses, out errorMessage))
        {
            return false;
        }

        result = new QueryBreakdown
        {
            WithClause = withClause?.Trim(),
            SelectClause = clauses?.SelectClause ?? new SqlExpressionClause(splitOnComma: true),
            FromClause = clauses?.FromClause ?? new SqlClause(),
            WhereClause = clauses?.WhereClause ?? new SqlExpressionClause(splitOnComma: false),
            GroupByClause = clauses?.GroupByClause ?? new SqlExpressionClause(splitOnComma: true),
            HavingClause = clauses?.HavingClause ?? new SqlExpressionClause(splitOnComma: false),
            OrderByClause = clauses?.OrderByClause ?? new SqlExpressionClause(splitOnComma: true),
            OffsetClause = clauses?.OffsetClause ?? new SqlClause(),
            FetchClause = clauses?.FetchClause ?? new SqlClause(),
            SetupClauses = setupClauses,
            FinishClauses = finishClauses,
            RawSql = statementSql
        };

        parser.ExtractParameters(result.Parameters, parser.RemoveSqlComments(statementSql));
        result.ListParsedParameters(result.Parameters.Keys);
        return true;
    }

    /// <summary>
    /// Creates the Oracle expression parser, which reads double-quoted names and bind parameters.
    /// </summary>
    /// <returns>An Oracle StatementExpressionParser.</returns>
    protected override IStatementExpressionParser CreateExpressionParser() => new StatementExpressionParser();

    /// <summary>
    /// Appends Oracle 12c's paging on one line (#170): <c>OFFSET n ROWS FETCH NEXT m ROWS ONLY</c>. Oracle needs
    /// no ORDER BY for it, and FETCH may stand alone, so neither <c>ORDER BY</c> nor <c>OFFSET 0 ROWS</c> is added.
    /// </summary>
    /// <param name="sb">The builder accumulating the SQL.</param>
    protected override void AppendPaging(StringBuilder sb)
    {
        ArgumentNullException.ThrowIfNull(sb);
        var parts = new List<string>();
        if (IsUsingOffsetClause) parts.Add($"OFFSET {OffsetClause.Clause} ROWS");
        if (IsUsingFetchClause) parts.Add($"FETCH NEXT {FetchClause.Clause} ROWS ONLY");
        if (parts.Count > 0) AppendPagingLine(sb, string.Join(' ', parts));
    }

    private static string ToOracleSql(Expression expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        return expression.Accept(new CommandVisitor());
    }

    // Adds an item to a comma-separated clause, such as SELECT's columns, and its comment to the clause's.
    private static void AppendListItem(ISqlClause clause, string sql, string? comment)
    {
        clause.Clause = string.IsNullOrWhiteSpace(clause.Clause) ? sql : $"{clause.Clause}, {sql}";
        if (string.IsNullOrWhiteSpace(comment)) return;
        clause.Comment = string.IsNullOrWhiteSpace(clause.Comment) ? comment : $"{clause.Comment} {comment}";
    }
}
