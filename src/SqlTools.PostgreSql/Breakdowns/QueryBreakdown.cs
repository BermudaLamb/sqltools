using System.Collections;
using System.Globalization;
using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.SqlBreakdown.Interfaces.Core;
using SqlTools.SqlBreakdown.Utilities;
using CommandVisitor = SqlTools.Visitors.PostgreSql.CommandVisitor;
using OrderByClause = SqlTools.SqlBreakdown.Classes.OrderByClause;
using RowCountClause = SqlTools.SqlBreakdown.Classes.RowCountClause;
using SqlClause = SqlTools.SqlBreakdown.Classes.SqlClause;
using SqlExpressionClause = SqlTools.SqlBreakdown.Classes.SqlExpressionClause;
using SqlServerCommandVisitor = SqlTools.Visitors.SqlServer.CommandVisitor;
using SqlServerQueryBreakdown = SqlTools.Breakdowns.SqlServer.QueryBreakdown;
using StatementExpressionParser = SqlTools.Statements.PostgreSql.StatementExpressionParser;
using StatementParser = SqlTools.Statements.PostgreSql.StatementParser;

namespace SqlTools.Breakdowns.PostgreSql;

/// <summary>
/// Represents a PostgreSQL query breakdown with all clauses, following PostgreSQL SQL standards.
/// Handles positional parameters using $1, $2, ... syntax for parameterized queries.
/// </summary>
public class QueryBreakdown : SqlServerQueryBreakdown
{
    private static readonly StatementParser PostgreSqlParserInstance = new StatementParser();

    // The number each named parameter has in this query, as in $1 (#240).
    private Dictionary<string, int> _parameterNumbers = new(StringComparer.OrdinalIgnoreCase);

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
    /// <param name="fromClause">The FROM clause.</param>
    /// <param name="isMicrosoftSql">If true, uses Microsoft T-SQL parsing rules. If false, uses PostgreSQL parsing rules. Defaults to false.</param>
    public QueryBreakdown(string selectClause, string fromClause, bool isMicrosoftSql = false) : base()
    {
        var parser = isMicrosoftSql ? Parser : PostgreSqlParserInstance;
        parser.PopulateClauseWithComments(selectClause, SelectClause);
        parser.PopulateClauseWithComments(fromClause, FromClause);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdown"/> class with SELECT, FROM, and WHERE clauses.
    /// </summary>
    /// <param name="selectClause">The SELECT clause.</param>
    /// <param name="fromClause">The FROM clause.</param>
    /// <param name="whereClause">The WHERE clause.</param>
    /// <param name="isMicrosoftSql">If true, uses Microsoft T-SQL parsing rules. If false, uses PostgreSQL parsing rules. Defaults to false.</param>
    public QueryBreakdown(string selectClause, string fromClause, string whereClause, bool isMicrosoftSql = false)
        : this(selectClause, fromClause, isMicrosoftSql)
    {
        if (!string.IsNullOrEmpty(whereClause))
        {
            var parser = isMicrosoftSql ? Parser : PostgreSqlParserInstance;

            var cleanWhere = parser.ExtractSqlComments(whereClause, out var whereComments);
            WhereClause.Clause = cleanWhere.Trim();
            WhereClause.Comment = SqlUtils.JoinComments(whereComments);
        }
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdown"/> class with SELECT, FROM, WHERE, and ORDER BY clauses.
    /// </summary>
    /// <param name="selectClause">The SELECT clause.</param>
    /// <param name="fromClause">The FROM clause.</param>
    /// <param name="whereClause">The WHERE clause.</param>
    /// <param name="orderByClause">The ORDER BY clause.</param>
    /// <param name="isMicrosoftSql">If true, uses Microsoft T-SQL parsing rules. If false, uses PostgreSQL parsing rules. Defaults to false.</param>
    public QueryBreakdown(string selectClause, string fromClause, string whereClause, string orderByClause, bool isMicrosoftSql = false)
        : this(selectClause, fromClause, whereClause, isMicrosoftSql)
    {
        if (!string.IsNullOrEmpty(orderByClause))
        {
            var parser = isMicrosoftSql ? Parser : PostgreSqlParserInstance;

            var cleanOrderBy = parser.ExtractSqlComments(orderByClause, out var orderByComments);
            OrderByClause.Clause = cleanOrderBy.Trim();
            OrderByClause.Comment = SqlUtils.JoinComments(orderByComments);
        }
    }

    /// <summary>
    /// Adds a parameter to the query using PostgreSQL's positional parameter format ($1, $2, ...).
    /// </summary>
    /// <param name="parameterName">The parameter name (can be any name; PostgreSQL uses positions).</param>
    /// <param name="value">The parameter value.</param>
    public override void AddParameter(string parameterName, object value)
    {
        // For PostgreSQL, we track the parameter position and store by name
        var cleanName = parameterName.TrimStart('@', ':');

        // Use base class internal list
        base.AddParameter(cleanName, value);

        SetNames(cleanName, value);
    }

    /// <inheritdoc/>
    protected override string ParameterKey(string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(parameterName);
        return PositionOf(parameterName) is null ? base.ParameterKey(parameterName.TrimStart('@', ':')) : parameterName;
    }

    /// <inheritdoc/>
    protected override IVisitor<string> CreateCommandVisitor() => new CommandVisitor(NumberOf);

    /// <inheritdoc/>
    protected override SqlTools.Statements.SqlServer.StatementParser DialectParser => PostgreSqlParserInstance;

    /// <inheritdoc/>
    protected override SqlServerQueryBreakdown ParseQuery(string sql, bool isMicrosoftSql)
        => isMicrosoftSql ? SqlServerQueryBreakdown.Parse(sql) : Parse(sql);

    /// <summary>
    /// Creates PostgreSQL's expression parser, so <c>GetSelectExpressions</c>, <c>GetWhereExpression</c> and
    /// <c>GetHavingExpression</c> read the clauses as PostgreSQL, with its <c>$1</c> parameters, not as T-SQL (#239).
    /// </summary>
    /// <returns>A PostgreSQL expression parser.</returns>
    protected override IStatementExpressionParser CreateExpressionParser() => new StatementExpressionParser();

    // The parameter's value under its position, for reference, and under its name.
    private void SetNames(string cleanName, object value)
    {
        Parameters[$"${NumberOf(cleanName)}"] = value;
        Parameters[cleanName] = value;
        Parameters[ParameterKey(cleanName)] = value;

        // As the SQL that was parsed has it.
        if (Parameters.ContainsKey($":{cleanName}")) Parameters[$":{cleanName}"] = value;
    }

    /// <summary>
    /// Creates a deep clone of this query breakdown. New parameters in either don't take numbers in the other.
    /// </summary>
    /// <returns>A cloned instance.</returns>
    public override object Clone()
    {
        var clone = (QueryBreakdown)base.Clone();
        clone._parameterNumbers = new Dictionary<string, int>(_parameterNumbers, _parameterNumbers.Comparer);
        return clone;
    }

    // The parameter's number: the one it has, the one its name gives ($2), or the next after all that the query uses.
    internal int NumberOf(string parameterName)
    {
        var name = parameterName.TrimStart('@', ':');
        if (PositionOf(name) is { } position) return position;
        if (_parameterNumbers.TryGetValue(name, out var number)) return number;

        var used = new Dictionary<string, object>();
        PostgreSqlParserInstance.ExtractParameters(used, GetSql(includeSetupFinish: false));
        number = used.Keys.Concat(Parameters.Keys).Select(PositionOf).Concat(_parameterNumbers.Values.Cast<int?>()).Max().GetValueOrDefault() + 1;
        _parameterNumbers[name] = number;
        return number;
    }

    private static int? PositionOf(string name)
        => name.StartsWith('$') && int.TryParse(name.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var position) ? position : null;

    /// <summary>
    /// Sets the value of a parameter using PostgreSQL's positional format.
    /// </summary>
    /// <param name="parameterName">The parameter name (can be any name; PostgreSQL uses positions).</param>
    /// <param name="value">The parameter value.</param>
    public override void SetParameterValue(string parameterName, object value)
    {
        var cleanName = parameterName.TrimStart('@', ':');
        base.SetParameterValue(cleanName, value);
        SetNames(cleanName, value);
    }

    /// <summary>
    /// Adds an expression to the SELECT clause.
    /// </summary>
    /// <param name="expression">The expression to add.</param>
    /// <param name="comment">Optional comment to add with the expression.</param>
    /// <param name="isMicrosoftSql">If true, uses Microsoft T-SQL formatting. If false, uses PostgreSQL formatting. Defaults to false.</param>
    public void AddSelectExpression(Expression expression, string? comment = null, bool isMicrosoftSql = false)
        => AddToList(SelectClause, ToSql(expression, isMicrosoftSql ? new SqlServerCommandVisitor() : CreateCommandVisitor()), comment);

    /// <summary>
    /// Adds an expression to the WHERE clause.
    /// </summary>
    /// <param name="expression">The expression to add.</param>
    /// <param name="comment">Optional comment to add with the expression.</param>
    /// <param name="isMicrosoftSql">If true, uses Microsoft T-SQL formatting. If false, uses PostgreSQL formatting. Defaults to false.</param>
    public void AddWhereExpression(Expression expression, string? comment = null, bool isMicrosoftSql = false)
        => AppendToClause(WhereClause, ToSql(expression, isMicrosoftSql ? new SqlServerCommandVisitor() : CreateCommandVisitor()), "and", comment);

    /// <summary>
    /// Parses a PostgreSQL SELECT statement and populates the query breakdown.
    /// </summary>
    /// <param name="sql">The SQL statement to parse.</param>
    /// <returns>A new QueryBreakdown instance with parsed components.</returns>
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
    /// Attempts to parse a PostgreSQL SELECT statement.
    /// </summary>
    /// <param name="sql">The SQL statement to parse.</param>
    /// <param name="result">The resulting QueryBreakdown if successful.</param>
    /// <param name="errorMessage">The error message if parsing fails.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out QueryBreakdown result, out string errorMessage)
    {
        if (string.IsNullOrWhiteSpace(sql))
        {
            result = new QueryBreakdown();
            errorMessage = "SQL statement cannot be null or empty.";
            return false;
        }

        var query = new QueryBreakdown();
        if (query.TryReadStatement(sql, out errorMessage))
        {
            result = query;
            return true;
        }

        result = new QueryBreakdown();
        return false;
    }

    /// <summary>
    /// Reads a SELECT statement into this query with <see cref="DialectParser"/>, so a dialect built on PostgreSQL's,
    /// such as Redshift's (#182), reads it by its own rules. A query that isn't read may be part-filled.
    /// </summary>
    /// <param name="sql">The SQL statement, which isn't empty.</param>
    /// <param name="errorMessage">Why it isn't read, or empty.</param>
    /// <returns>True if it was read; false otherwise.</returns>
    internal bool TryReadStatement(string sql, out string errorMessage)
    {
        try
        {
            var parser = DialectParser;
            var setupClauses = new List<string>();
            sql = parser.ExtractSetupClauses(sql, setupClauses);

            var finishClauses = new ArrayList();
            sql = parser.ExtractFinishClauses(sql, finishClauses);

            // #257: the comment above the query, which would hide its WITH.
            var rawSql = sql;
            sql = parser.TakeLeadingComments(sql, out var comment);

            // #206: the CTEs are kept as text, so they can be written back.
            // With no WITH, mainQuery is the whole SQL, so what it returns isn't needed.
            _ = parser.TryParseWithClause(sql, out var withClause, out var mainQuery);

            if (!parser.TryParseSelectStatement(mainQuery, out var clauses, out errorMessage))
            {
                return false;
            }

            Comment = comment;
            WithClause = withClause?.Trim();
            SelectClause = clauses?.SelectClause ?? new SqlExpressionClause(splitOnComma: true);
            FromClause = clauses?.FromClause ?? new SqlClause();
            WhereClause = clauses?.WhereClause ?? new SqlExpressionClause(splitOnComma: false);
            GroupByClause = clauses?.GroupByClause ?? new SqlExpressionClause(splitOnComma: true);
            HavingClause = clauses?.HavingClause ?? new SqlExpressionClause(splitOnComma: false);
            OrderByClause = clauses?.OrderByClause ?? new OrderByClause();
            OffsetClause = clauses?.OffsetClause ?? new RowCountClause();
            FetchClause = clauses?.FetchClause ?? new RowCountClause();
            SetOperationClause = clauses?.SetOperationClause ?? new SqlClause();
            SetupClauses = setupClauses;
            FinishClauses = finishClauses;
            RawSql = rawSql;

            // Extract parameters using the dialect's parser
            parser.ExtractParameters(Parameters, sql);
            ListParsedParameters(Parameters.Keys);

            errorMessage = string.Empty;
            return true;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            return false;
        }
    }

    /// <summary>
    /// Gets a LINQ to SQL query of the specified type based on this breakdown.
    /// </summary>
    /// <typeparam name="T">The entity type for the query.</typeparam>
    /// <returns>An empty queryable by default, as QueryBreakdown operates on SQL. Override in derived classes to provide LINQ query reconstruction.</returns>
    /// <remarks>
    /// This PostgreSQL-specific implementation returns an empty queryable since PostgreSQL QueryBreakdown
    /// represents parsed SQL statements and has no built-in way to create LINQ queries.
    /// Derived classes can override this method to reconstruct LINQ queries from the analyzed components.
    /// </remarks>
    public override IQueryable<T> GetQuery<T>() where T : class => Enumerable.Empty<T>().AsQueryable();

    /// <summary>
    /// Appends PostgreSQL's paging on one line: <c>LIMIT m OFFSET n</c> (#190, #191). Neither needs ORDER BY.
    /// </summary>
    /// <param name="sb">The builder accumulating the SQL.</param>
    protected override void AppendPaging(System.Text.StringBuilder sb)
    {
        var parts = new List<string>();
        if (IsUsingFetchClause) parts.Add($"LIMIT {FetchClause.Clause}");
        if (IsUsingOffsetClause) parts.Add($"OFFSET {OffsetClause.Clause}");
        if (parts.Count > 0) AppendPagingLine(sb, string.Join(' ', parts));
    }
}


