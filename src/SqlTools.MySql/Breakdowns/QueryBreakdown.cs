using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.SqlBreakdown.Utilities;
using CommandVisitor = SqlTools.Visitors.MySql.CommandVisitor;
using SqlServerQueryBreakdown = SqlTools.Breakdowns.SqlServer.QueryBreakdown;
using StatementExpressionParser = SqlTools.Statements.MySql.StatementExpressionParser;
using StatementParser = SqlTools.Statements.MySql.StatementParser;

namespace SqlTools.Breakdowns.MySql;

/// <summary>
/// Represents a MySQL (8.0 and later) SELECT breakdown with all clauses (#178). Reads backtick names, strings
/// with backslash escapes, <c>#</c> comments, <c>?</c> and <c>@name</c> parameters, and <c>LIMIT</c> paging in
/// all its forms (<c>LIMIT n</c>, <c>LIMIT n OFFSET m</c> and <c>LIMIT m, n</c>), which MySQL allows without ORDER BY.
/// </summary>
public class QueryBreakdown : SqlServerQueryBreakdown
{
    /// <inheritdoc/>
    protected override SqlTextRules TextRules => SqlTextRules.BackslashEscapes | SqlTextRules.HashComments;

    private static readonly StatementParser MySqlParser = new();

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
    /// <param name="fromClause">The FROM clause; empty for a SELECT without one.</param>
    public QueryBreakdown(string selectClause, string fromClause)
        : this(selectClause, fromClause, string.Empty, string.Empty)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdown"/> class with SELECT, FROM and WHERE clauses.
    /// </summary>
    /// <param name="selectClause">The SELECT clause.</param>
    /// <param name="fromClause">The FROM clause.</param>
    /// <param name="whereClause">The WHERE clause.</param>
    public QueryBreakdown(string selectClause, string fromClause, string whereClause)
        : this(selectClause, fromClause, whereClause, string.Empty)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdown"/> class with SELECT, FROM, WHERE and ORDER BY
    /// clauses. Comments in them go to each clause's comment; an empty clause is left out.
    /// </summary>
    /// <param name="selectClause">The SELECT clause.</param>
    /// <param name="fromClause">The FROM clause.</param>
    /// <param name="whereClause">The WHERE clause.</param>
    /// <param name="orderByClause">The ORDER BY clause.</param>
    public QueryBreakdown(string selectClause, string fromClause, string whereClause, string orderByClause) : base()
    {
        MySqlParsing.Fill(SelectClause, selectClause);
        MySqlParsing.Fill(FromClause, fromClause);
        MySqlParsing.Fill(WhereClause, whereClause);
        MySqlParsing.Fill(OrderByClause, orderByClause);
    }

    /// <summary>
    /// Adds a parameter with its value, as a MySQL user variable, <c>@name</c>.
    /// </summary>
    /// <param name="parameterName">The parameter name, with or without a leading @ or :.</param>
    /// <param name="value">The parameter value.</param>
    public new void AddParameter(string parameterName, object value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(parameterName);
        base.AddParameter($"@{parameterName.TrimStart('@', ':')}", value);
    }

    /// <summary>
    /// Adds an expression to the ORDER BY clause, written with MySQL's backtick names and parameters.
    /// </summary>
    /// <param name="expression">The expression to add.</param>
    /// <param name="comment">Optional comment to add with the expression.</param>
    public override void AddOrderByExpression(Expression expression, string? comment = null)
        => AddToList(OrderByClause, ToMySql(expression), comment);

    /// <summary>
    /// Adds an expression to the GROUP BY clause, written with MySQL's backtick names and parameters.
    /// </summary>
    /// <param name="expression">The expression to add.</param>
    /// <param name="comment">Optional comment to add with the expression.</param>
    public override void AddGroupByExpression(Expression expression, string? comment = null)
        => AddToList(GroupByClause, ToMySql(expression), comment);

    /// <summary>
    /// Adds an expression to the SELECT clause, written with MySQL's backtick names and parameters.
    /// </summary>
    /// <param name="expression">The expression to add.</param>
    /// <param name="comment">Optional comment to add with the expression.</param>
    public new void AddSelectExpression(Expression expression, string? comment = null)
        => AddToList(SelectClause, ToMySql(expression), comment);

    /// <summary>
    /// Adds a condition to the HAVING clause, written with MySQL's backtick names and parameters.
    /// </summary>
    /// <param name="expression">The condition to add.</param>
    /// <param name="comment">Optional comment to add with the condition.</param>
    /// <param name="operation">The logical operation ("and" or "or"). Defaults to "and".</param>
    public override void AddHavingExpression(Expression expression, string? comment = null, string operation = "and")
        => AppendToClause(HavingClause, ToMySql(expression), operation, comment);

    /// <summary>
    /// Adds a condition to the WHERE clause, written with MySQL's backtick names and parameters.
    /// </summary>
    /// <param name="expression">The condition to add.</param>
    /// <param name="comment">Optional comment to add with the condition.</param>
    /// <param name="operation">The logical operation ("and" or "or"). Defaults to "and".</param>
    public new void AddWhereExpression(Expression expression, string? comment = null, string operation = "and")
        => AppendToClause(WhereClause, ToMySql(expression), operation, comment);

    /// <summary>
    /// Parses a MySQL SELECT statement.
    /// </summary>
    /// <param name="sql">The SQL statement to parse.</param>
    /// <returns>The query's breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new QueryBreakdown Parse(string sql)
        => MySqlParsing.Parse<QueryBreakdown>(sql, "SQL statement", TryParse);

    /// <summary>
    /// Attempts to parse a MySQL SELECT statement.
    /// </summary>
    /// <param name="sql">The SQL statement to parse.</param>
    /// <param name="result">The query's breakdown, when it's parsed.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out QueryBreakdown result)
        => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a MySQL SELECT statement. A closing semicolon is left out. Its parameters are listed in
    /// <see cref="SqlTools.Breakdowns.SqlServer.QueryBreakdown.ParameterList"/> in the order they come, each <c>?</c> as often as it's there.
    /// </summary>
    /// <param name="sql">The SQL statement to parse.</param>
    /// <param name="result">The query's breakdown, when it's parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out QueryBreakdown result, out string errorMessage)
    {
        result = new QueryBreakdown();
        return result.TryReadStatement(sql, out errorMessage);
    }

    /// <summary>
    /// Gets the SQL laid out one clause per line, by MySQL's rules for comments, strings and operators (#214).
    /// </summary>
    /// <param name="includeSetupFinish">Whether to include setup and finish clauses.</param>
    /// <returns>The formatted SQL.</returns>
    public override string GetFormattedSql(bool includeSetupFinish = true) => SqlFormatter.FormatMySql(GetSql(includeSetupFinish));

    /// <summary>
    /// Creates the MySQL expression parser, which reads backtick names and MySQL's parameters.
    /// </summary>
    /// <returns>A MySQL StatementExpressionParser.</returns>
    protected override IStatementExpressionParser CreateExpressionParser() => new StatementExpressionParser();

    /// <summary>
    /// Appends the WITH clause. One that was parsed is kept as text, and is written as it was.
    /// </summary>
    /// <param name="sb">The builder accumulating the SQL.</param>
    /// <param name="withClauseIndent">The indent of each CTE.</param>
    /// <param name="queryBodyIndent">The indent of each CTE's query.</param>
    protected override void AppendWithClauseSection(StringBuilder sb, string withClauseIndent, string queryBodyIndent)
    {
        ArgumentNullException.ThrowIfNull(sb);
        var parsed = GetWithClauseValue();
        if (WithClauses.Count > 0 || string.IsNullOrWhiteSpace(parsed))
        {
            base.AppendWithClauseSection(sb, withClauseIndent, queryBodyIndent);
            return;
        }

        sb.AppendLine("WITH ");
        sb.AppendLine(SqlUtils.IndentBlock(parsed, withClauseIndent, TextRules));
    }

    /// <summary>
    /// Appends MySQL's paging on one line (#178): <c>LIMIT count</c>, or <c>LIMIT count OFFSET offset</c>. With an
    /// offset and no count, the count is <see cref="SqlTools.Statements.MySql.StatementParser.AllRows"/>, as MySQL documents. No ORDER BY is added.
    /// </summary>
    /// <param name="sb">The builder accumulating the SQL.</param>
    protected override void AppendPaging(StringBuilder sb)
    {
        ArgumentNullException.ThrowIfNull(sb);
        if (!IsUsingFetchClause && !IsUsingOffsetClause) return;

        var limit = $"LIMIT {(IsUsingFetchClause ? FetchClause.Clause : StatementParser.AllRows)}";
        if (IsUsingOffsetClause)
        {
            limit = IsOffsetFirst && IsUsingFetchClause
                ? $"LIMIT {OffsetClause.Clause}, {FetchClause.Clause}"
                : $"{limit} OFFSET {OffsetClause.Clause}";
        }

        AppendPagingLine(sb, limit);
    }

    /// <summary>
    /// Gets or sets a value indicating whether the paging is written as <c>LIMIT offset, count</c>. It's true when it
    /// was read as <c>LIMIT ?, ?</c>, whose values are given in that order (#220).
    /// </summary>
    public bool IsOffsetFirst { get; set; }

    // What MariaDB reads differently (#179): its parser, and the clauses it takes out of the main query, the one after
    // any WITH, before that is read as MySQL's.
    internal virtual StatementParser Dialect => MySqlParser;

    internal virtual string TakeOwnClauses(string main) => main;

    /// <summary>Reads the statement into this breakdown. A throw is a failed parse.</summary>
    internal bool TryReadStatement(string sql, out string errorMessage)
    {
        errorMessage = "SQL statement cannot be null or empty.";
        if (string.IsNullOrWhiteSpace(sql))
        {
            return false;
        }

        try
        {
            return TryRead(sql, out errorMessage);
        }
        catch (Exception ex)
        {
            errorMessage = $"Unexpected error during parsing: {ex.Message}";
            return false;
        }
    }

    private bool TryRead(string sql, out string errorMessage)
    {
        var text = TopLevelSql.TrimTrailingSemicolons(Dialect.NormalizeSqlPreservingComments(sql));
        text = Dialect.ExtractSetupClauses(text, SetupClauses);
        text = Dialect.ExtractFinishClauses(text, FinishClauses);
        RawSql = text;

        var main = text;
        if (Dialect.TryParseWithClause(text, out var withText, out var query))
        {
            SetWithClauseValue(withText?.Trim());
            main = query;
        }

        if (!Dialect.TryParseSelectStatement(TakeOwnClauses(main), out var clauses, out errorMessage))
        {
            return false;
        }

        ApplyClauses(clauses);
        IsOffsetFirst = Dialect.HasOffsetParameterFirst(main);
        ListParameters(StatementParser.FindParameters(Dialect.RemoveSqlComments(text)));
        return true;
    }

    // Lists the parameters in order: each ? as often as it's there, and each @name once.
    private void ListParameters(List<string> names)
    {
        foreach (var name in names)
        {
            Parameters.TryAdd(name, null!);
            if (string.Equals(name, StatementParser.Placeholder, StringComparison.Ordinal))
            {
                // The base keys this one @?; MySQL's key is ? itself.
                base.AddParameter([new QueryParam(name, null!)]);
                Parameters.Remove($"@{name}");
            }
            else
            {
                ListParsedParameters([name]);
            }
        }
    }

    private static string ToMySql(Expression expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        return expression.Accept(new CommandVisitor());
    }

    // Adds an item to a comma-separated clause and its comment to the clause's.
    private static void AddToList(ISqlClause clause, string item, string? comment)
    {
        clause.Clause = string.IsNullOrWhiteSpace(clause.Clause) ? item : $"{clause.Clause}, {item}";
        if (!string.IsNullOrWhiteSpace(comment))
        {
            clause.Comment = SqlUtils.JoinComments([clause.Comment, comment]);
        }
    }
}
