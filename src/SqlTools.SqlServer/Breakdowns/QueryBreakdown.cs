using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.SqlBreakdown.Interfaces.Core;
using SqlTools.SqlBreakdown.Interfaces.QueryEngine;
using SqlTools.SqlServer.Exceptions;
using SqlTools.Statements.SqlServer;
using SqlTools.Visitors.SqlServer;
using System.Collections;
using System.Text;
using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.Breakdowns.SqlServer;

/// <summary>
/// Represents a SELECT query breakdown with all clauses (SELECT, FROM, WHERE, GROUP BY, HAVING, ORDER BY).
/// </summary>
#pragma warning disable S2325 // Methods and properties that don't access instance data should be static - False positive: These members access instance fields
public class QueryBreakdown : SqlBreakdownBase, IQueryBreakdown
{
    private const string ExpressionNullErrorMessage = "Expression cannot be null.";

    // A parameter with no name, only its place: ? in MySQL, MariaDB, SQLite and BigQuery.
    private const string PositionalParameter = "?";
    private List<IQueryParam> _parameterList;
    private List<IWithClause> _withClauses;

    // The CTEs read from the WITH text, and the text they were read from (#226).
    private List<IWithClause> _parsedCtes = [];
    private string? _parsedCtesText;
    private Dictionary<string, object> _parameters = [];
    protected readonly StatementParser Parser;

    // Caching fields for GetClauses() performance optimization
    private SqlClauses? _cachedClauses;
    private bool _clausesCacheDirty;

    // Backing fields for clause properties to support cache invalidation
#pragma warning disable S3604 // "Fields should not be write-only" - False positive: These fields are used as backing fields for properties that manage cache invalidation
    private SqlExpressionClause _selectClause = new SqlExpressionClause();
    private SqlClause _fromClause = new SqlClause();
    private SqlExpressionClause _whereClause = new SqlExpressionClause();
    private SqlExpressionClause _groupByClause = new SqlExpressionClause();
    private SqlExpressionClause _havingClause = new SqlExpressionClause();
    private OrderByClause _orderByClause = new OrderByClause();
    private RowCountClause _offsetClause = new RowCountClause();
    private RowCountClause _fetchClause = new RowCountClause();
    private SqlClause _setOperationClause = new SqlClause();
#pragma warning restore S3604

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdown"/> class.
    /// </summary>
    public QueryBreakdown() : base()
    {
        Parser = new StatementParser();
        _parameterList = [];
        _withClauses = [];

        // Initialize backing fields directly to avoid triggering cache invalidation
        _selectClause = new SqlExpressionClause(splitOnComma: true);
        _fromClause = new SqlClause();
        _whereClause = new SqlExpressionClause(splitOnComma: false);
        _orderByClause = new OrderByClause();
        _groupByClause = new SqlExpressionClause(splitOnComma: true);
        _havingClause = new SqlExpressionClause(splitOnComma: false);

        // Cache is dirty initially (will be built on first GetClauses() call)
        _clausesCacheDirty = true;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdown"/> class with SELECT and FROM clauses.
    /// </summary>
    /// <param name="selectClause">The SELECT clause.</param>
    /// <param name="fromClause">The FROM clause.</param>
    public QueryBreakdown(string selectClause, string fromClause) : this()
    {
        var cleanSelect = Parser.ExtractSqlComments(selectClause, out var selectComments);
        SelectClause.Clause = cleanSelect.Trim();
        SelectClause.Comment = SqlUtils.JoinComments(selectComments);

        var cleanFrom = Parser.ExtractSqlComments(fromClause, out var fromComments);
        FromClause.Clause = cleanFrom.Trim();
        FromClause.Comment = SqlUtils.JoinComments(fromComments);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdown"/> class with SELECT, FROM, and WHERE clauses.
    /// </summary>
    /// <param name="selectClause">The SELECT clause.</param>
    /// <param name="fromClause">The FROM clause.</param>
    /// <param name="whereClause">The WHERE clause.</param>
    public QueryBreakdown(string selectClause, string fromClause, string whereClause) : this(selectClause, fromClause)
    {
        if (!string.IsNullOrEmpty(whereClause))
        {
            var cleanWhere = Parser.ExtractSqlComments(whereClause, out var whereComments);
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
    public QueryBreakdown(string selectClause, string fromClause, string whereClause, string orderByClause)
        : this(selectClause, fromClause, whereClause)
    {
        if (!string.IsNullOrEmpty(orderByClause))
        {
            var cleanOrderBy = Parser.ExtractSqlComments(orderByClause, out var orderByComments);
            OrderByClause.Clause = cleanOrderBy.Trim();
            OrderByClause.Comment = SqlUtils.JoinComments(orderByComments);
        }
    }

    #region Properties

    /// <summary>
    /// Gets the list of query parameters.
    /// </summary>
    public IEnumerable<IQueryParam> ParameterList => _parameterList;

    /// <summary>
    /// Gets the parameter dictionary containing parameter names and their values.
    /// Parameter values can be set/updated after parsing.
    /// </summary>
    public Dictionary<string, object> Parameters => _parameters;

    /// <summary>
    /// Gets the WITH clauses (Common Table Expressions) as an ordered list: the parsed ones (#226), then those added
    /// in code. A parsed CTE is written back as the text it was, so changing one here doesn't change the SQL.
    /// </summary>
    public IReadOnlyList<IWithClause> WithClauses => [.. ParsedCtes(), .. _withClauses];

    /// <summary>
    /// Gets the CTEs added in code, without the parsed ones, which <see cref="GetWithClauseValue"/> has as text.
    /// </summary>
    public IReadOnlyList<IWithClause> AddedWithClauses => _withClauses.AsReadOnly();

    /// <summary>
    /// Gets or sets the comment above the query, with its comment marks, as in <c>-- Orders by month</c> (#257). It's
    /// written before the WITH or SELECT; each clause has a comment of its own.
    /// </summary>
    public string? Comment { get; set; }

    /// <inheritdoc/>
    protected override string? LeadingComment => Comment;

    /// <summary>
    /// Gets or sets the WITH clause string for backward compatibility with parsing.
    /// </summary>
    protected internal string? WithClause { get; set; }

    /// <summary>
    /// Gets the WITH clause value (for derived classes to access).
    /// </summary>
    public string? GetWithClauseValue() => WithClause;

    /// <summary>
    /// Sets the WITH clause value (for derived classes to set).
    /// </summary>
    public void SetWithClauseValue(string? value) => WithClause = value;

    /// <summary>
    /// Gets a value indicating whether WITH clauses are being used.
    /// </summary>
    public bool IsUsingWithClause => _withClauses.Count > 0 || !string.IsNullOrEmpty(WithClause);

    /// <summary>
    /// Gets or sets the SELECT clause with optional comment.
    /// </summary>
    public SqlExpressionClause SelectClause
    {
        get => _selectClause;
        set
        {
            _selectClause = value?.AsColumnList()!;
            InvalidateClausesCache();
        }
    }

    /// <summary>
    /// Gets a value indicating whether a FROM clause is being used.
    /// </summary>
    public bool IsUsingFromClause => !string.IsNullOrEmpty(FromClause.Clause);

    /// <summary>
    /// Gets or sets the FROM clause with optional comment.
    /// </summary>
    public SqlClause FromClause
    {
        get => _fromClause;
        set
        {
            _fromClause = value;
            InvalidateClausesCache();
        }
    }

    /// <summary>
    /// Gets a value indicating whether a GROUP BY clause is being used.
    /// </summary>
    public bool IsUsingGroupByClause => !string.IsNullOrEmpty(GroupByClause.Clause);

    /// <summary>
    /// Gets or sets the GROUP BY clause with optional comment.
    /// </summary>
    public SqlExpressionClause GroupByClause
    {
        get => _groupByClause;
        set
        {
            _groupByClause = value?.AsColumnList()!;
            InvalidateClausesCache();
        }
    }

    /// <summary>
    /// Gets a value indicating whether a WHERE clause is being used.
    /// </summary>
    public bool IsUsingWhereClause => !string.IsNullOrEmpty(WhereClause.Clause);

    /// <summary>
    /// Gets or sets the WHERE clause with optional comment.
    /// </summary>
    public SqlExpressionClause WhereClause
    {
        get => _whereClause;
        set
        {
            _whereClause = value;
            InvalidateClausesCache();
        }
    }

    /// <summary>
    /// Gets or sets the ORDER BY clause with optional comment.
    /// </summary>
    public OrderByClause OrderByClause
    {
        get => _orderByClause;
        set
        {
            _orderByClause = value;
            InvalidateClausesCache();
        }
    }

    /// <summary>
    /// Gets a value indicating whether an ORDER BY clause is being used.
    /// </summary>
    public bool IsUsingOrderByClause => !string.IsNullOrEmpty(OrderByClause.Clause);

    /// <summary>
    /// Gets or sets the OFFSET clause: the number of rows to skip, such as <c>10</c> or <c>@skip</c>, without the
    /// OFFSET and ROWS keywords (#190).
    /// </summary>
    public RowCountClause OffsetClause
    {
        get => _offsetClause;
        set
        {
            _offsetClause = value;
            InvalidateClausesCache();
        }
    }

    /// <summary>
    /// Gets a value indicating whether an OFFSET clause is being used.
    /// </summary>
    public bool IsUsingOffsetClause => !string.IsNullOrEmpty(OffsetClause.Clause);

    /// <summary>
    /// Gets or sets the FETCH clause: the number of rows to return, such as <c>20</c>, without the
    /// FETCH NEXT … ROWS ONLY keywords (#191). PostgreSQL and Snowflake write it as LIMIT.
    /// </summary>
    public RowCountClause FetchClause
    {
        get => _fetchClause;
        set
        {
            _fetchClause = value;
            InvalidateClausesCache();
        }
    }

    /// <summary>
    /// Gets a value indicating whether a FETCH clause is being used.
    /// </summary>
    public bool IsUsingFetchClause => !string.IsNullOrEmpty(FetchClause.Clause);

    /// <summary>
    /// Gets or sets the HAVING clause with optional comment.
    /// </summary>
    public SqlExpressionClause HavingClause
    {
        get => _havingClause;
        set
        {
            _havingClause = value;
            InvalidateClausesCache();
        }
    }

    /// <summary>
    /// Gets a value indicating whether a HAVING clause is being used.
    /// </summary>
    public bool IsUsingHavingClause => !string.IsNullOrEmpty(HavingClause.Clause);

    /// <summary>
    /// Gets or sets the queries combined with this one, as written, each after its operator, such as
    /// <c>UNION ALL SELECT id FROM b</c>; empty for none (#219). The other clauses are the first query's, but for
    /// ORDER BY and the paging, which are the whole query's.
    /// </summary>
    public SqlClause SetOperationClause
    {
        get => _setOperationClause;
        set
        {
            _setOperationClause = value;
            InvalidateClausesCache();
        }
    }

    /// <summary>
    /// Gets a value indicating whether the query is combined with others by UNION, INTERSECT or EXCEPT (#219).
    /// </summary>
    public bool IsUsingSetOperationClause => !string.IsNullOrWhiteSpace(SetOperationClause.Clause);

    #endregion

    #region Methods

    /// <summary>
    /// Adds a parameter to the query.
    /// </summary>
    /// <param name="parameterName">The parameter name.</param>
    /// <param name="value">The parameter value.</param>
    public virtual void AddParameter(string parameterName, object value)
    {
        var parameter = new QueryParam(parameterName, value);
        Parameters[ParameterKey(parameterName)] = value;

        // Each ? is a parameter of its own: a value goes to the first one without.
        if (parameterName == PositionalParameter)
        {
            var open = value is null ? -1 : _parameterList.FindIndex(p => p.Value is null && p.Name == PositionalParameter);
            if (open < 0) _parameterList.Add(parameter);
            else _parameterList[open] = parameter;
            return;
        }

        // A value for a parameter the parser found replaces its value-less placeholder.
        _parameterList.RemoveAll(p => p.Value == null && IsSameParameter(p.Name, parameterName));
        _parameterList.Add(parameter);
    }

    /// <summary>
    /// Adds multiple parameters to the query.
    /// </summary>
    /// <param name="queryParams">The query parameters to add.</param>
    public void AddParameter(IEnumerable<IQueryParam> queryParams)
    {
        ArgumentNullException.ThrowIfNull(queryParams);
        foreach (var param in queryParams)
        {
            AddParameter(param.Name, param.Value);
        }
    }

    /// <summary>
    /// Lists parameters the parser found in the SQL, each once and with no value.
    /// Names keep their dialect prefix (<c>@name</c>, <c>:name</c>, <c>$1</c>), as written in the SQL.
    /// </summary>
    /// <param name="parameterNames">The parameter names found by the parser.</param>
    protected void ListParsedParameters(IEnumerable<string> parameterNames)
    {
        foreach (var name in parameterNames)
        {
            if (!_parameterList.Exists(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                _parameterList.Add(new QueryParam(name, null!));
            }
        }
    }

    /// <summary>
    /// Sets the value of a parameter in the Parameters dictionary.
    /// If the parameter doesn't exist, it will be added.
    /// </summary>
    /// <param name="parameterName">The parameter name (with or without @).</param>
    /// <param name="value">The parameter value.</param>
    public virtual void SetParameterValue(string parameterName, object value)
    {
        var key = ParameterKey(parameterName);
        Parameters[key] = value;

        // Update or add to parameter list
        var index = _parameterList.FindIndex(p => IsSameParameter(p.Name, parameterName));
        if (index < 0)
        {
            _parameterList.Add(new QueryParam(key, value));
        }
        else
        {
            _parameterList[index] = new QueryParam(_parameterList[index].Name, value);
        }
    }

    /// <summary>
    /// Gets the value of a parameter from the Parameters dictionary.
    /// </summary>
    /// <param name="parameterName">The parameter name (with or without @).</param>
    /// <returns>The parameter value, or null if not found.</returns>
    public object? GetParameterValue(string parameterName)
    {
        return Parameters.TryGetValue(ParameterKey(parameterName), out var value) ? value : null;
    }

    /// <summary>
    /// The name a parameter has in the Parameters dictionary (#244). Override it in a dialect that
    /// doesn't write parameters as <c>@name</c>.
    /// </summary>
    /// <param name="parameterName">The parameter name, with or without its prefix.</param>
    /// <returns>The key, such as <c>@name</c>.</returns>
    protected virtual string ParameterKey(string parameterName)
    {
        ArgumentNullException.ThrowIfNull(parameterName);
        return parameterName.StartsWith('@') || parameterName == PositionalParameter ? parameterName : $"@{parameterName}";
    }

    // x and @x are one parameter, however each was written.
    private bool IsSameParameter(string first, string second)
        => string.Equals(ParameterKey(first), ParameterKey(second), StringComparison.Ordinal);

    /// <summary>
    /// Adds or updates a parameter with value validation.
    /// If the parameter exists with a non-null value and the new value is of a different type, throws an exception.
    /// If the parameter exists with a null value, sets the value.
    /// If the parameter exists with a non-null value of the same type, keeps the existing value.
    /// If the parameter doesn't exist, adds it.
    /// </summary>
    /// <param name="parameterName">The parameter name (with or without @ or :).</param>
    /// <param name="value">The parameter value.</param>
    /// <exception cref="InvalidOperationException">Thrown when trying to set a parameter to a different type than its existing value.</exception>
    protected void AddOrUpdateParameter(string parameterName, object? value)
    {
        // Keep a : or @ prefix if present
        var name = parameterName.StartsWith(':') || parameterName.StartsWith('@') ? parameterName : ParameterKey(parameterName);

        if (Parameters.TryGetValue(name, out var existingValue))
        {
            // Parameter already exists
            if (existingValue != null && value != null)
            {
                // Both existing and new values are non-null, check types
                var existingType = existingValue.GetType();
                var newType = value.GetType();

                if (existingType != newType)
                {
                    throw new InvalidOperationException(
                        $"Parameter '{name}' already exists with type '{existingType.Name}' but attempted to set it with type '{newType.Name}'.");
                }
                // Same type - keep existing value (don't update)
                // This is important for AddWhereClause behavior where extracted params are null
            }
            else if (existingValue == null && value != null)
            {
                // Existing value is null, new value is not null - set it
                Parameters[name] = value;
            }
            // If new value is null, keep existing value (don't overwrite)
        }
        else
        {
            // Parameter doesn't exist, add it
            Parameters[name] = value!;
        }
    }

    /// <summary>
    /// Extracts parameters from a SQL clause and adds them to the Parameters dictionary.
    /// </summary>
    /// <param name="sql">The SQL clause to extract parameters from.</param>
    protected void ExtractAndAddParameters(string sql)
    {
        if (string.IsNullOrWhiteSpace(sql))
        {
            return;
        }

        // Create a temporary dictionary to extract parameters
        var tempParams = new Dictionary<string, object>();
        DialectParser.ExtractParameters(tempParams, sql);

        // Add each parameter using the managed add method
        foreach (var kvp in tempParams)
        {
            AddOrUpdateParameter(kvp.Key, kvp.Value);
        }
    }

    /// <summary>
    /// Invalidates the GetClauses() cache, forcing a fresh SqlClauses object on the next call.
    /// Called automatically whenever any clause property is modified.
    /// </summary>
    private void InvalidateClausesCache()
    {
        _clausesCacheDirty = true;
        _cachedClauses = null;
    }

    /// <summary>
    /// Gets the SQL clauses from this query breakdown.
    /// </summary>
    /// <returns>A SqlClauses object containing the current clause properties.</returns>
    /// <remarks>
    /// This method uses caching to improve performance. The cached result is invalidated
    /// whenever any clause property is modified.
    /// </remarks>
    public virtual SqlClauses GetClauses()
    {
        if (_clausesCacheDirty || _cachedClauses == null)
        {
            _cachedClauses = new SqlClauses
            {
                SelectClause = SelectClause,
                FromClause = FromClause,
                WhereClause = WhereClause,
                GroupByClause = GroupByClause,
                HavingClause = HavingClause,
                OrderByClause = OrderByClause,
                SetOperationClause = SetOperationClause,
                OffsetClause = OffsetClause,
                FetchClause = FetchClause
            };
            _clausesCacheDirty = false;
        }

        return _cachedClauses;
    }

    /// <summary>
    /// Applies SQL clauses from a SqlClauses object to this query breakdown.
    /// Only non-null clauses are applied.
    /// </summary>
    /// <param name="clauses">The SQL clauses to apply.</param>
    public virtual void ApplyClauses(SqlClauses? clauses)
    {
        if (clauses == null)
        {
            return;
        }

        if (clauses.SelectClause != null)
        {
            SelectClause = clauses.SelectClause;
        }

        if (clauses.FromClause != null)
        {
            FromClause = clauses.FromClause;
        }

        if (clauses.WhereClause != null)
        {
            WhereClause = clauses.WhereClause;
        }

        if (clauses.GroupByClause != null)
        {
            GroupByClause = clauses.GroupByClause;
        }

        if (clauses.HavingClause != null)
        {
            HavingClause = clauses.HavingClause;
        }

        if (clauses.OrderByClause != null)
        {
            OrderByClause = clauses.OrderByClause;
        }

        if (clauses.SetOperationClause != null)
        {
            SetOperationClause = clauses.SetOperationClause;
        }

        if (clauses.OffsetClause != null)
        {
            OffsetClause = clauses.OffsetClause;
        }

        if (clauses.FetchClause != null)
        {
            FetchClause = clauses.FetchClause;
        }
    }

    /// <summary>
    /// Collects all parameters from the CTE hierarchy recursively.
    /// This method traverses all WITH clauses and their nested queries to collect parameters.
    /// </summary>
    /// <param name="allCollectedParams">Dictionary to collect parameters (passed recursively).</param>
    /// <remarks>
    /// Parameters from nested CTEs are collected using TryAdd, so existing parameters in the main query
    /// take precedence over CTE parameters with the same name.
    /// </remarks>
    protected virtual void CollectCteParameters(Dictionary<string, object> allCollectedParams)
    {
        // First add CTE parameters (so main query parameters can override them)
        foreach (var withClause in _withClauses)
        {
            if (withClause.Query == null)
            {
                continue;
            }

            CollectFromCteQuery(withClause.Query, allCollectedParams);

            // For recursive CTEs, also collect parameters from the recursive query
            if (withClause.IsRecursive)
            {
                CollectFromCteQuery(withClause.RecursiveQuery, allCollectedParams);
            }
        }
    }

    /// <summary>
    /// Recursively collects parameters from a single CTE query and its nested CTEs.
    /// Parameters are added under this query's <see cref="ParameterKey"/> via TryAdd, so existing entries take
    /// precedence (#239): Oracle's <c>:x</c> stays <c>:x</c>, not <c>@:x</c>.
    /// </summary>
    private void CollectFromCteQuery(IQueryBreakdown? query, Dictionary<string, object> allCollectedParams)
    {
        if (query == null)
        {
            return;
        }

        // Recursively collect parameters from nested CTEs in this query
        if (query is QueryBreakdown nestedQueryBreakdown)
        {
            nestedQueryBreakdown.CollectCteParameters(allCollectedParams);
        }

        // Add the query's own parameters (TryAdd means existing params take precedence)
        foreach (var param in query.ParameterList)
        {
            allCollectedParams.TryAdd(ParameterKey(param.Name), param.Value);
        }
    }

    /// <summary>
    /// Gets all parameters including those from the CTE hierarchy.
    /// The main query's parameters take precedence over CTE parameters with the same name.
    /// </summary>
    /// <returns>A dictionary containing all parameters merged from the CTE hierarchy and main query.</returns>
    public virtual Dictionary<string, object> GetMergedParameters()
    {
        var mergedParams = new Dictionary<string, object>();

        // First collect CTE parameters
        CollectCteParameters(mergedParams);

        // Then add/override with main query parameters
        foreach (var param in Parameters)
        {
            mergedParams[param.Key] = param.Value;
        }

        return mergedParams;
    }

    /// <summary>
    /// Renders the <c>WITH [RECURSIVE]</c> CTE section into <paramref name="sb"/> if there is any: the parsed
    /// text as it was (#206), then the <see cref="WithClauses"/> added in code. Shared by dialects (SqlServer uses 5-space
    /// outer / 10-space inner indents; Snowflake passes 4-/8-space).
    /// </summary>
    /// <param name="sb">The builder accumulating the SQL.</param>
    /// <param name="withClauseIndent">Indent used for the CTE name line and the closing <c>)</c>.</param>
    /// <param name="queryBodyIndent">Indent used for each anchor/recursive query body line and the <c>UNION ALL</c>.</param>
    protected virtual void AppendWithClauseSection(StringBuilder sb, string withClauseIndent, string queryBodyIndent)
    {
        if (!IsUsingWithClause)
        {
            return;
        }

        var parsedCtes = SplitRecursive(WithClause, out var parsedRecursive);
        bool hasRecursive = parsedRecursive || _withClauses.Any(wc => wc.IsRecursive);
        sb.Append("WITH");
        if (hasRecursive)
        {
            sb.Append(" RECURSIVE");
        }
        sb.AppendLine();

        if (parsedCtes.Length > 0)
        {
            sb.Append(SqlUtils.IndentBlock(parsedCtes, withClauseIndent, TextRules));
        }

        for (int i = 0; i < _withClauses.Count; i++)
        {
            if (i > 0 || parsedCtes.Length > 0)
            {
                sb.Append(',');
                sb.AppendLine();
            }

            AppendCte(sb, _withClauses[i], withClauseIndent, queryBodyIndent);
        }
        sb.AppendLine();
    }

    // One CTE added in code: its comment, its name and columns, and its query.
    private void AppendCte(StringBuilder sb, IWithClause withClause, string withClauseIndent, string queryBodyIndent)
    {
        var anchorSql = withClause.Query?.GetSql(includeSetupFinish: false).Trim() ?? string.Empty;

        if (!string.IsNullOrWhiteSpace(withClause.Comment))
        {
            sb.AppendLine(SqlUtils.IndentBlock(withClause.Comment, withClauseIndent, TextRules));
        }

        var cteName = withClause.TableName;
        if (withClause.ColumnList != null && withClause.ColumnList.Count > 0)
        {
            var columnList = string.Join(", ", withClause.ColumnList);
            cteName = $"{withClause.TableName} ({columnList})";
        }
        sb.AppendLine($"{withClauseIndent}{cteName} AS (");

        if (withClause.IsRecursive && withClause.RecursiveQuery != null)
        {
            var recursiveSql = withClause.RecursiveQuery.GetSql(includeSetupFinish: false).Trim();
            sb.AppendLine(SqlUtils.IndentBlock(anchorSql, queryBodyIndent, TextRules));
            sb.AppendLine($"{queryBodyIndent}UNION ALL");
            sb.AppendLine(SqlUtils.IndentBlock(recursiveSql, queryBodyIndent, TextRules));
        }
        else
        {
            sb.AppendLine(SqlUtils.IndentBlock(anchorSql, queryBodyIndent, TextRules));
        }

        sb.Append($"{withClauseIndent})");
    }

    // The CTEs in the WITH text. They're read again when the text has changed.
    private List<IWithClause> ParsedCtes()
    {
        if (_parsedCtesText != WithClause)
        {
            _parsedCtes = CteReader.Read(WithClause, TextRules).ConvertAll(ToWithClause);
            _parsedCtesText = WithClause;
        }

        return _parsedCtes;
    }

    private IWithClause ToWithClause(CteItem cte) => new WithClause
    {
        TableName = cte.Name,
        ColumnList = cte.Columns.Count > 0 ? cte.Columns : null,
        Clause = cte.Body,
        Query = QueryOrNull(cte.Anchor ?? cte.Body),
        IsRecursive = cte.Recursive is not null,
        RecursiveQuery = QueryOrNull(cte.Recursive),
    };

    // Null for a CTE that isn't a SELECT the dialect's parser reads, such as PostgreSQL's DELETE … RETURNING.
    private QueryBreakdown? QueryOrNull(string? sql)
    {
        if (string.IsNullOrWhiteSpace(sql)) return null;

        try
        {
            return ParseQuery(sql, isMicrosoftSql: false);
        }
        catch (Exception ex) when (ex is FormatException or SqlParseException)
        {
            return null;
        }
    }

    // The parsed CTEs without a leading RECURSIVE, which goes once after WITH.
    private static string SplitRecursive(string? parsedText, out bool isRecursive)
    {
        const string Recursive = "RECURSIVE";
        var text = parsedText?.Trim() ?? string.Empty;
        isRecursive = text.StartsWith(Recursive, StringComparison.OrdinalIgnoreCase)
            && text.Length > Recursive.Length
            && char.IsWhiteSpace(text[Recursive.Length]);
        return isRecursive ? text[Recursive.Length..].TrimStart() : text;
    }

    /// <summary>
    /// Gets the SQL breakdown as a string (query-specific implementation).
    /// </summary>
    /// <returns>The SELECT SQL statement.</returns>
    protected override string GetSqlBreakdown()
    {
        var sb = new StringBuilder();

        AppendWithClauseSection(sb, withClauseIndent: "     ", queryBodyIndent: "          ");

        AppendClauseSection(sb, "SELECT", SelectClause);

        if (IsUsingFromClause) AppendClauseSection(sb, "FROM", FromClause);

        if (IsUsingWhereClause) AppendClauseSection(sb, "WHERE", WhereClause);

        if (IsUsingGroupByClause) AppendClauseSection(sb, "GROUP BY", GroupByClause);

        if (IsUsingHavingClause) AppendClauseSection(sb, "HAVING", HavingClause);

        AppendBeforeOrderBy(sb);

        if (IsUsingOrderByClause) AppendClauseSection(sb, "ORDER BY", OrderByClause);

        AppendPaging(sb);

        return sb.ToString();
    }

    /// <summary>
    /// Appends what comes between HAVING and ORDER BY: the other queries of a UNION, INTERSECT or EXCEPT, as they were
    /// read, with their comments above them (#179, #219).
    /// </summary>
    /// <param name="sb">The builder accumulating the SQL.</param>
    protected virtual void AppendBeforeOrderBy(StringBuilder sb)
    {
        ArgumentNullException.ThrowIfNull(sb);
        if (!IsUsingSetOperationClause) return;

        if (!string.IsNullOrEmpty(SetOperationClause.Comment)) sb.AppendLine(SetOperationClause.Comment);
        sb.AppendLine(SetOperationClause.Clause);
    }

    /// <summary>
    /// Appends OFFSET and FETCH on one line, after ORDER BY (#190, #191): SQL Server's
    /// <c>OFFSET n ROWS FETCH NEXT m ROWS ONLY</c>. FETCH needs OFFSET, so <c>OFFSET 0 ROWS</c> is written when
    /// there's none; both need ORDER BY, so <c>ORDER BY (SELECT NULL)</c> is written when there's none.
    /// </summary>
    /// <param name="sb">The builder accumulating the SQL.</param>
    protected virtual void AppendPaging(StringBuilder sb)
    {
        ArgumentNullException.ThrowIfNull(sb);
        if (!IsUsingOffsetClause && !IsUsingFetchClause) return;
        if (!IsUsingOrderByClause)
        {
            sb.AppendLine("ORDER BY ");
            sb.AppendLine("     (SELECT NULL)");
        }

        var offset = $"OFFSET {(IsUsingOffsetClause ? OffsetClause.Clause : "0")} ROWS";
        AppendPagingLine(sb, IsUsingFetchClause ? $"{offset} FETCH NEXT {FetchClause.Clause} ROWS ONLY" : offset);
    }

    /// <summary>Appends the OFFSET and FETCH comments, then the paging line.</summary>
    /// <param name="sb">The builder accumulating the SQL.</param>
    /// <param name="line">The paging, keywords included.</param>
    protected void AppendPagingLine(StringBuilder sb, string line)
    {
        ArgumentNullException.ThrowIfNull(sb);
        foreach (var comment in new[] { OffsetClause.Comment, FetchClause.Comment })
        {
            if (!string.IsNullOrEmpty(comment)) sb.AppendLine(comment);
        }

        sb.AppendLine(line);
    }

    /// <summary>
    /// Appends a single clause section — the keyword line, the optional comment line,
    /// and the indented clause body — using the layout shared by every SELECT-query clause.
    /// </summary>
    /// <param name="sb">The builder accumulating the SQL.</param>
    /// <param name="keyword">The leading SQL keyword (e.g. <c>"SELECT"</c>, <c>"GROUP BY"</c>).</param>
    /// <param name="clause">The clause whose comment and body are rendered.</param>
    private void AppendClauseSection(StringBuilder sb, string keyword, ISqlClause clause)
    {
        if (string.IsNullOrEmpty(keyword)) return;

        sb.AppendLine($"{keyword} ");
        AppendClauseBody(sb, clause, "     ");
    }

    /// <summary>Appends a clause's optional comment line and its body, indented.</summary>
    private void AppendClauseBody(StringBuilder sb, ISqlClause clause, string indent)
    {
        if (!string.IsNullOrEmpty(clause.Comment))
        {
            sb.AppendLine(SqlUtils.IndentBlock(clause.Comment, indent, TextRules));
        }
        sb.AppendLine(SqlUtils.IndentBlock(clause.Clause, indent, TextRules));
    }

    /// <summary>
    /// Gets the complete SQL query including optional setup and finish clauses (for backward compatibility).
    /// </summary>
    /// <param name="includeSetupFinish">Whether to include setup and finish clauses.</param>
    /// <returns>The complete SQL query string.</returns>
    public override string GetSql(bool includeSetupFinish = true)
    {
        return base.GetSql(includeSetupFinish);
    }

    /// <summary>
    /// Gets the SQL laid out by <see cref="SqlFormatter"/>: one clause per line, with its items one per line
    /// below it, and keywords upper-cased (#91). <see cref="GetSql"/> keeps each clause as written.
    /// </summary>
    /// <param name="includeSetupFinish">Whether to include setup and finish clauses.</param>
    /// <returns>The formatted SQL.</returns>
    public virtual string GetFormattedSql(bool includeSetupFinish = true) => SqlFormatter.Format(GetSql(includeSetupFinish), TextRules);

    /// <summary>
    /// Creates a deep clone of this query breakdown.
    /// </summary>
    /// <returns>A cloned instance.</returns>
    public override object Clone()
    {
        // Start with base clone (handles SetupClauses and FinishClauses)
        var clone = (QueryBreakdown)base.Clone();

        // Deep copy query-specific properties
        clone.SelectClause = new SqlExpressionClause(splitOnComma: true) { Clause = SelectClause.Clause, Comment = SelectClause.Comment };
        clone.FromClause = new SqlClause { Clause = FromClause.Clause, Comment = FromClause.Comment };
        clone.WhereClause = new SqlExpressionClause(splitOnComma: false) { Clause = WhereClause.Clause, Comment = WhereClause.Comment };
        clone.GroupByClause = new SqlExpressionClause(splitOnComma: true) { Clause = GroupByClause.Clause, Comment = GroupByClause.Comment };
        clone.HavingClause = new SqlExpressionClause(splitOnComma: false) { Clause = HavingClause.Clause, Comment = HavingClause.Comment };
        clone.OrderByClause = new OrderByClause { Clause = OrderByClause.Clause, Comment = OrderByClause.Comment };
        clone.OffsetClause = new RowCountClause { Clause = OffsetClause.Clause, Comment = OffsetClause.Comment };
        clone.FetchClause = new RowCountClause { Clause = FetchClause.Clause, Comment = FetchClause.Comment };
        clone.SetOperationClause = new SqlClause { Clause = SetOperationClause.Clause, Comment = SetOperationClause.Comment };
        clone.WithClause = WithClause;

        // Read again from the text when they're asked for, so the clone has its own.
        clone._parsedCtes = [];
        clone._parsedCtesText = null;

        // Deep copy parameter list
        clone._parameterList = new List<IQueryParam>(_parameterList.Select(p => new QueryParam(p.Name, p.Value)));

        // Deep copy with clauses (recursive cloning for nested queries)
        clone._withClauses = _withClauses.ConvertAll(CloneCte);

        // A dictionary of its own, so a change to the clone's parameters leaves the original's as they were (#240).
        clone._parameters = new Dictionary<string, object>(_parameters, _parameters.Comparer);

        return clone;
    }

    // Sql is only set for a CTE with no query: it's read from the query otherwise, and setting it would put the
    // original's clause objects into the cloned query, sharing them again (#138).
    private static IWithClause CloneCte(IWithClause cte) => new WithClause
    {
        TableName = cte.TableName,
        Sql = cte.Query is null ? cte.Sql : null,
        Query = CloneQuery(cte.Query),
        Clause = cte.Clause,
        Comment = cte.Comment,
        IsRecursive = cte.IsRecursive,
        RecursiveQuery = CloneQuery(cte.RecursiveQuery),
        ColumnList = cte.ColumnList is null ? null : [.. cte.ColumnList],
    };

    // A query that can't be cloned is shared.
    private static IQueryBreakdown? CloneQuery(IQueryBreakdown? query)
        => query is ICloneable cloneable ? (IQueryBreakdown)cloneable.Clone() : query;

    /// <summary>
    /// Gets a LINQ to SQL query of the specified type based on this breakdown.
    /// </summary>
    /// <typeparam name="T">The entity type for the query.</typeparam>
    /// <returns>An empty queryable by default, as QueryBreakdown operates on SQL. Override in derived classes to provide LINQ query reconstruction.</returns>
    /// <remarks>
    /// This base implementation returns an empty queryable since QueryBreakdown represents parsed SQL statements
    /// and has no built-in way to create LINQ queries.
    /// Derived classes (such as LinqQueryBreakdown) can override this method to reconstruct LINQ queries
    /// from the analyzed components.
    /// </remarks>
    public override IQueryable<T> GetQuery<T>() where T : class => Enumerable.Empty<T>().AsQueryable();

    /// <summary>
    /// Gets the complete SQL query string (interface implementation).
    /// </summary>
    /// <param name="includeSetupFinish">Whether to include setup and finish clauses.</param>
    /// <returns>The SQL query string.</returns>
    public string GetSQL(bool includeSetupFinish = true) => GetSql(includeSetupFinish);

    /// <summary>
    /// Gets the names of the tables in the FROM clause, each once (#253): those in its comma list, its joins and its
    /// subqueries.
    /// </summary>
    /// <returns>The names as written, without their aliases.</returns>
    public IReadOnlyList<string> GetTableNames() => SqlUtils.TableNames(FromClause.Clause, TextRules);

    /// <summary>
    /// Merges another query breakdown into this one.
    /// </summary>
    /// <param name="query">The query to merge.</param>
    public void MergeWith(IQueryBreakdown query)
    {
        FromClause.Clause = $"{FromClause.Clause} {query.FromClause.Clause}";

        if (query.IsUsingWhereClause)
        {
            if (NeedsAnd(WhereClause.Clause, query.WhereClause.Clause))
            {
                WhereClause.Clause += " AND ";
            }

            WhereClause.Clause = $"{WhereClause.Clause} {query.WhereClause.Clause}";
        }

        if (query.IsUsingSetupClause)
        {
            SetupClauses.AddRange(query.SetupClauses);
        }

        if (query.IsUsingFinishClause)
        {
            FinishClauses.AddRange(query.FinishClauses);
        }

        foreach (var param in query.ParameterList)
        {
            // A parameter that's only named in the other query keeps the value it has here.
            if (param.Value is null && param.Name != PositionalParameter && GetParameterValue(param.Name) is not null) continue;
            AddParameter(param.Name, param.Value!);
        }
    }

    // Whether two WHERE conditions need an AND between them: not when either is empty, or one
    // already supplies the AND or OR.
    private static bool NeedsAnd(string? current, string? added)
    {
        if (string.IsNullOrEmpty(current) || string.IsNullOrEmpty(added))
        {
            return false;
        }

        string trimmedWhere = added.Trim().ToUpperInvariant();
        if (trimmedWhere.Equals("AND") || trimmedWhere.Equals("OR") ||
            trimmedWhere.StartsWith("AND ") || trimmedWhere.StartsWith("OR "))
        {
            return false;
        }

        string currentWhereTrimmed = current.Trim().ToUpperInvariant();
        return !currentWhereTrimmed.EndsWith(" AND") && !currentWhereTrimmed.EndsWith(" OR");
    }

    /// <summary>
    /// Adds a WHERE clause condition.
    /// </summary>
    /// <param name="sql">The SQL condition to add.</param>
    public void AddWhereClause(string sql)
    {
        if (string.IsNullOrWhiteSpace(sql))
        {
            return;
        }
        AddWhereClause(sql, "and");
    }

    /// <summary>
    /// Adds a WHERE clause condition with a specific logical operation.
    /// Extracts and preserves any SQL comments in the clause.
    /// Automatically extracts parameters from the WHERE clause and adds them to the Parameters dictionary.
    /// </summary>
    /// <param name="sql">The SQL condition to add.</param>
    /// <param name="operation">The logical operation ("and" or "or").</param>
    public virtual void AddWhereClause(string sql, string operation)
    {
        if (string.IsNullOrWhiteSpace(sql))
        {
            return;
        }

        // Extract comments from the incoming SQL
        var cleanSql = DialectParser.ExtractSqlComments(sql, out var comments);
        var commentText = SqlUtils.JoinComments(comments);

        AppendToClause(WhereClause, cleanSql.Trim(), operation, commentText);

        // Extract and add parameters from the WHERE clause
        ExtractAndAddParameters(cleanSql);
    }

    /// <summary>
    /// Creates the visitor that writes expressions as this query's dialect does (#244).
    /// </summary>
    /// <returns>The visitor.</returns>
    protected virtual IVisitor<string> CreateCommandVisitor() => new CommandVisitor();

    /// <summary>
    /// Gets the parser that reads SQL text added to this query: its comments and its parameters (#244).
    /// </summary>
    protected virtual StatementParser DialectParser => Parser;

    /// <summary>
    /// Parses a query added as text, such as a CTE's (#244).
    /// </summary>
    /// <param name="sql">The SELECT statement.</param>
    /// <param name="isMicrosoftSql">Whether to read it as T-SQL instead of this query's dialect.</param>
    /// <returns>The query's breakdown.</returns>
    protected virtual QueryBreakdown ParseQuery(string sql, bool isMicrosoftSql) => Parse(sql);

    private string ToSql(Expression expression) => ToSql(expression, CreateCommandVisitor());

    /// <summary>Writes an expression as SQL.</summary>
    /// <param name="expression">The expression.</param>
    /// <param name="visitor">The visitor for the dialect to write.</param>
    /// <returns>The SQL.</returns>
    protected static string ToSql(Expression expression, IVisitor<string> visitor)
    {
        if (expression is null)
        {
            throw new ArgumentNullException(nameof(expression), ExpressionNullErrorMessage);
        }

        return expression.Accept(visitor);
    }

    /// <summary>Adds an item to a comma-separated clause, such as SELECT, and its comment to the clause's.</summary>
    /// <param name="clause">The clause.</param>
    /// <param name="sql">The item.</param>
    /// <param name="comment">The item's comment, or null.</param>
    protected static void AddToList(ISqlClause clause, string sql, string? comment)
    {
        ArgumentNullException.ThrowIfNull(clause);
        clause.Clause = string.IsNullOrWhiteSpace(clause.Clause) ? sql : $"{clause.Clause}, {sql}";
        if (string.IsNullOrWhiteSpace(comment)) return;

        clause.Comment = string.IsNullOrWhiteSpace(clause.Comment) ? comment : SqlUtils.JoinComments([clause.Comment, comment]);
    }

    /// <summary>
    /// Adds an expression to the SELECT clause.
    /// </summary>
    /// <param name="expression">The expression to add.</param>
    /// <param name="comment">Optional comment to add with the expression.</param>
    public void AddSelectExpression(Expression expression, string? comment = null)
        => AddToList(SelectClause, ToSql(expression), comment);

    /// <summary>
    /// Adds an expression to the WHERE clause.
    /// </summary>
    /// <param name="expression">The expression to add.</param>
    /// <param name="comment">Optional comment to add with the expression.</param>
    /// <param name="operation">The logical operation ("and" or "or"). Defaults to "and".</param>
    public void AddWhereExpression(Expression expression, string? comment = null, string operation = "and")
        => AppendToClause(WhereClause, ToSql(expression), operation, comment);

    /// <summary>
    /// Adds an expression to the GROUP BY clause.
    /// </summary>
    /// <param name="expression">The expression to add.</param>
    /// <param name="comment">Optional comment to add with the expression.</param>
    public virtual void AddGroupByExpression(Expression expression, string? comment = null)
        => AddToList(GroupByClause, ToSql(expression), comment);

    /// <summary>
    /// Adds an expression to the ORDER BY clause.
    /// </summary>
    /// <param name="expression">The expression to add.</param>
    /// <param name="comment">Optional comment to add with the expression.</param>
    public virtual void AddOrderByExpression(Expression expression, string? comment = null)
        => AddToList(OrderByClause, ToSql(expression), comment);

    /// <summary>
    /// Adds an expression to the ORDER BY clause with a direction (#237), written as the dialect writes it.
    /// </summary>
    /// <param name="expression">The expression to add.</param>
    /// <param name="direction">The direction. Ascending is SQL's default, so it isn't written.</param>
    /// <param name="comment">Optional comment to add with the expression.</param>
    public void AddOrderByExpression(Expression expression, SortDirection direction, string? comment = null)
    {
        AddOrderByExpression(expression, comment);
        if (direction == SortDirection.Descending)
        {
            OrderByClause.Clause += " DESC";
        }
    }

    /// <summary>
    /// Adds an expression to the HAVING clause.
    /// </summary>
    /// <param name="expression">The expression to add.</param>
    /// <param name="comment">Optional comment to add with the expression.</param>
    /// <param name="operation">The logical operation ("and" or "or"). Defaults to "and".</param>
    public virtual void AddHavingExpression(Expression expression, string? comment = null, string operation = "and")
        => AppendToClause(HavingClause, ToSql(expression), operation, comment);

    /// <summary>
    /// Adds a Common Table Expression (CTE) to the WITH clause.
    /// </summary>
    /// <param name="withTableName">The table name for the WITH clause.</param>
    /// <param name="withTableQuery">The query breakdown representing the WITH table.</param>
    /// <exception cref="CteValidationException">Thrown when CTE validation fails.</exception>
    /// <remarks>
    /// <para>
    /// CTEs inherit parameters from their parent query. When the same parameter name exists in both the CTE
    /// and the main query, the main query's parameter value takes precedence. This allows CTEs to reference
    /// parameters from the outer scope while permitting the main query to override them.
    /// </para>
    /// <para>
    /// Duplicate CTE names (case-insensitive) are not allowed within the same query.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// var cteQuery = new QueryBreakdown()
    ///     .Select("id, name")
    ///     .From("users")
    ///     .Where("active = 1");
    /// mainQuery.AddWithClause("active_users", cteQuery);
    /// </code>
    /// </example>
    public void AddWithClause(string withTableName, IQueryBreakdown withTableQuery)
    {
        // Validate table name
        if (string.IsNullOrWhiteSpace(withTableName))
        {
            throw new CteValidationException(
                "CTE table name cannot be null, empty, or whitespace.",
                withTableName,
                "TableNameRequired");
        }

        // Validate query
        if (withTableQuery == null)
        {
            throw new CteValidationException(
                "CTE query cannot be null. Provide a valid IQueryBreakdown instance.",
                withTableName,
                "QueryRequired");
        }

        // Check for duplicate CTE names
        if (_withClauses.Any(c => c.TableName.Equals(withTableName, StringComparison.OrdinalIgnoreCase)))
        {
            throw new CteValidationException(
                $"A CTE with the name '{withTableName}' already exists in this query. Each CTE name must be unique.",
                withTableName,
                "DuplicateCteName");
        }

        // Create and add a WithClause object
        var withClause = new WithClause(withTableName, withTableQuery);
        _withClauses.Add(withClause);
    }

    /// <summary>
    /// Adds a Common Table Expression (CTE) with full WithClause configuration to the WITH clause.
    /// This overload allows setting IsRecursive, RecursiveQuery, and ColumnList properties.
    /// </summary>
    /// <param name="withClause">The WithClause object containing the CTE configuration.</param>
    /// <exception cref="CteValidationException">Thrown when CTE validation fails.</exception>
    /// <remarks>
    /// <para>
    /// Use this overload when you need advanced CTE features:
    /// <list type="bullet">
    /// <item><description>Recursive CTEs (set IsRecursive = true and provide RecursiveQuery)</description></item>
    /// <item><description>Explicit column lists (set ColumnList to define output column names)</description></item>
    /// <item><description>Complex CTE configurations requiring fine-grained control</description></item>
    /// </list>
    /// </para>
    /// <para>
    /// Parameter inheritance follows the same rules as other AddWithClause overloads: main query parameters
    /// take precedence over CTE parameters with the same name.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// var withClause = new WithClause("active_users", cteQuery)
    /// {
    ///     ColumnList = new List&lt;string&gt; { "id", "name", "email" },
    ///     IsRecursive = false
    /// };
    /// mainQuery.AddWithClause(withClause);
    /// </code>
    /// </example>
    public void AddWithClause(IWithClause withClause)
    {
        if (withClause == null)
        {
            throw new CteValidationException(
                "WithClause cannot be null. Provide a valid IWithClause instance.",
                null,
                "QueryRequired");
        }

        if (string.IsNullOrWhiteSpace(withClause.TableName))
        {
            throw new CteValidationException(
                "CTE table name cannot be null, empty, or whitespace.",
                withClause.TableName,
                "TableNameRequired");
        }

        // Check for duplicate CTE names
        if (_withClauses.Any(c => c.TableName.Equals(withClause.TableName, StringComparison.OrdinalIgnoreCase)))
        {
            throw new CteValidationException(
                $"A CTE with the name '{withClause.TableName}' already exists in this query. Each CTE name must be unique.",
                withClause.TableName,
                "DuplicateCteName");
        }

        // Validate that either Query or Sql is set
        if (withClause.Query == null && withClause.Sql == null)
        {
            throw new CteValidationException(
                $"CTE '{withClause.TableName}' must have either a Query or Sql property set.",
                withClause.TableName,
                "QueryRequired");
        }

        // Add the provided WithClause object directly
        _withClauses.Add((WithClause)withClause);
    }

    /// <summary>
    /// Adds a Common Table Expression (CTE) to the WITH clause from its SQL, read as this query's dialect (#244).
    /// </summary>
    /// <param name="withTableName">The table name for the WITH clause.</param>
    /// <param name="withTableSql">The SQL query for the WITH table.</param>
    /// <exception cref="CteValidationException">Thrown when CTE validation fails.</exception>
    /// <exception cref="SqlParseException">Thrown when SQL parsing fails.</exception>
    public void AddWithClause(string withTableName, string withTableSql) => AddWithClause(withTableName, withTableSql, isMicrosoftSql: false);

    /// <summary>
    /// Adds a Common Table Expression (CTE) to the WITH clause using a raw SQL string.
    /// The SQL will be parsed into a QueryBreakdown object.
    /// </summary>
    /// <param name="withTableName">The table name for the WITH clause.</param>
    /// <param name="withTableSql">The SQL query for the WITH table.</param>
    /// <param name="isMicrosoftSql">If true, reads the SQL as T-SQL; if false, as this query's dialect.</param>
    /// <exception cref="CteValidationException">Thrown when CTE validation fails.</exception>
    /// <exception cref="SqlParseException">Thrown when SQL parsing fails.</exception>
    /// <remarks>
    /// <para>
    /// This is a convenience overload for adding CTEs when you have a SQL string. The SQL is parsed
    /// automatically using <see cref="Parse(string)"/>. If parsing fails, a <see cref="SqlParseException"/>
    /// is thrown with position information and context to help diagnose the issue.
    /// </para>
    /// <para>
    /// Parameter inheritance: Parameters defined in the CTE SQL can be referenced by the main query.
    /// If the same parameter exists in both the CTE and main query, the main query's value takes precedence.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// mainQuery.AddWithClause("active_users", "SELECT id, name FROM users WHERE active = 1");
    /// </code>
    /// </example>
    public virtual void AddWithClause(string withTableName, string withTableSql, bool isMicrosoftSql)
    {
        // Validate table name
        if (string.IsNullOrWhiteSpace(withTableName))
        {
            throw new CteValidationException(
                "CTE table name cannot be null, empty, or whitespace.",
                withTableName,
                "TableNameRequired");
        }

        // Validate SQL
        if (string.IsNullOrWhiteSpace(withTableSql))
        {
            throw new CteValidationException(
                $"CTE '{withTableName}' SQL cannot be null, empty, or whitespace.",
                withTableName,
                "QueryRequired");
        }

        // Check for duplicate CTE names
        if (_withClauses.Any(c => c.TableName.Equals(withTableName, StringComparison.OrdinalIgnoreCase)))
        {
            throw new CteValidationException(
                $"A CTE with the name '{withTableName}' already exists in this query. Each CTE name must be unique.",
                withTableName,
                "DuplicateCteName");
        }

        // Parse the SQL string into a QueryBreakdown object
        QueryBreakdown parsedQuery;
        try
        {
            parsedQuery = ParseQuery(withTableSql, isMicrosoftSql);
        }
        catch (Exception ex)
        {
            throw new SqlParseException(
                $"Failed to parse SQL for CTE '{withTableName}'.",
                withTableSql,
                0,
                ex);
        }

        // Create and add the WithClause
        var withClause = new WithClause(withTableName, parsedQuery);
        _withClauses.Add(withClause);
    }

    /// <summary>
    /// Parses the SELECT clause into a collection of Expression objects.
    /// Each column/expression in the SELECT list is parsed separately.
    /// </summary>
    /// <returns>An enumerable collection of parsed Expression objects from the SELECT clause.</returns>
    /// <exception cref="FormatException">Thrown when the SELECT clause cannot be parsed.</exception>
    public virtual IEnumerable<Expression> GetSelectExpressions()
        => SelectClause.GetExpressions(CreateExpressionParser());

    /// <summary>
    /// Parses the WHERE clause into an Expression object.
    /// </summary>
    /// <returns>A parsed Expression object from the WHERE clause, or null if WHERE clause is empty.</returns>
    /// <exception cref="FormatException">Thrown when the WHERE clause cannot be parsed.</exception>
    public virtual Expression? GetWhereExpression()
        => WhereClause.GetExpressions(CreateExpressionParser()).FirstOrDefault();

    /// <summary>
    /// Parses the HAVING clause into an Expression object.
    /// </summary>
    /// <returns>A parsed Expression object from the HAVING clause, or null if HAVING clause is empty.</returns>
    /// <exception cref="FormatException">Thrown when the HAVING clause cannot be parsed.</exception>
    public virtual Expression? GetHavingExpression()
        => HavingClause.GetExpressions(CreateExpressionParser()).FirstOrDefault();

    /// <summary>
    /// Creates the appropriate statement expression parser for this query type.
    /// Override in derived classes to provide dialect-specific parsers.
    /// </summary>
    /// <returns>An IStatementExpressionParser instance.</returns>
    protected virtual IStatementExpressionParser CreateExpressionParser()
        => new StatementExpressionParser();

    #endregion

    #region Parsing Methods

    /// <summary>
    /// Parses a T-SQL SELECT statement into a QueryBreakdown object.
    /// </summary>
    /// <param name="sql">The T-SQL SELECT statement to parse.</param>
    /// <returns>A QueryBreakdown object representing the parsed query.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="SqlParseException">Thrown when the SQL statement cannot be parsed.</exception>
    /// <example>
    /// <code>
    /// var query = QueryBreakdown.Parse("SELECT id, name FROM users WHERE active = 1");
    /// Console.WriteLine(query.GetSql());
    /// </code>
    /// </example>
    public static QueryBreakdown Parse(string sql)
    {
        if (string.IsNullOrWhiteSpace(sql))
        {
            throw new ArgumentNullException(nameof(sql), "SQL statement cannot be null, empty, or whitespace.");
        }

        if (!TryParse(sql, out var result, out var error))
        {
            // Try to find approximate error position (if available in error message)
            var position = 0;
            // Look for common parse error patterns that might contain position info
            if (error.Contains("position", StringComparison.OrdinalIgnoreCase))
            {
                // Try to extract position from error message
                var match = System.Text.RegularExpressions.Regex.Match(error, @"position[:\s]+(\d+)",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase, SqlTools.SqlBreakdown.Utilities.RegexDefaults.MatchTimeout);
                if (match.Success && int.TryParse(match.Groups[1].Value, out var parsedPos))
                {
                    position = parsedPos;
                }
            }

            throw new SqlParseException(
                $"Failed to parse SQL statement: {error}",
                sql,
                position);
        }

        return result;
    }

    /// <summary>
    /// Attempts to parse a T-SQL SELECT statement into a QueryBreakdown object.
    /// </summary>
    /// <param name="sql">The T-SQL SELECT statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed QueryBreakdown if successful, or null if parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out QueryBreakdown result)
        => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a T-SQL SELECT statement into a QueryBreakdown object.
    /// </summary>
    /// <param name="sql">The T-SQL SELECT statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed QueryBreakdown if successful, or null if parsing failed.</param>
    /// <param name="errorMessage">When this method returns false, contains a message describing why parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out QueryBreakdown result, out string errorMessage)
    {
        result = null!;
        if (string.IsNullOrWhiteSpace(sql))
        {
            errorMessage = "SQL statement cannot be null or empty.";
            return false;
        }

        var query = new QueryBreakdown();
        if (!query.TryReadStatement(sql, out errorMessage)) return false;

        result = query;
        return true;
    }

    /// <summary>
    /// Reads a SELECT statement into this query with <see cref="DialectParser"/>, so a dialect built on T-SQL's, such
    /// as SAP ASE's (#183), reads it by its own rules. A query that isn't read may be part-filled.
    /// </summary>
    /// <param name="sql">The SQL statement, which isn't empty.</param>
    /// <param name="errorMessage">Why it isn't read; on success, what the parser left there.</param>
    /// <returns>True if it was read; false otherwise.</returns>
    internal bool TryReadStatement(string sql, out string errorMessage)
    {
        errorMessage = null!;

        try
        {
            var parser = DialectParser;

            // Normalize whitespace while preserving comments
            sql = parser.NormalizeSqlPreservingComments(sql);

            // Extract setup clauses (everything before the main SELECT that's not part of it)
            var setupClauses = new List<string>();
            sql = parser.ExtractSetupClauses(sql, setupClauses);

            // Extract finish clauses (cleanup statements after the main query)
            var finishClauses = new ArrayList();
            sql = parser.ExtractFinishClauses(sql, finishClauses);

            // #257: the comment above the query, which would hide its WITH.
            sql = parser.TakeLeadingComments(sql, out var comment);

            // Parameters are found in the whole statement, so the CTEs' count too.
            var statementSql = sql;

            // Parse WITH clause separately if present (before parsing SELECT)
            string? withClause = null;
            if (parser.TryParseWithClause(sql, out withClause, out var mainQuery))
            {
                sql = mainQuery; // Continue with the main query after WITH
            }

            // Parse the main SELECT statement - now with comments preserved
            if (!parser.TryParseSelectStatement(sql, out var clauses, out errorMessage))
            {
                return false;
            }

            // Fill this query
            Comment = comment;
            WithClause = withClause?.Trim();
            SelectClause = clauses!.SelectClause ?? new SqlExpressionClause(splitOnComma: true);
            FromClause = clauses.FromClause ?? new SqlClause();
            WhereClause = clauses.WhereClause ?? new SqlExpressionClause(splitOnComma: false);
            GroupByClause = clauses.GroupByClause ?? new SqlExpressionClause(splitOnComma: true);
            HavingClause = clauses.HavingClause ?? new SqlExpressionClause(splitOnComma: false);
            OrderByClause = clauses.OrderByClause ?? new OrderByClause();
            OffsetClause = clauses.OffsetClause ?? new RowCountClause();
            FetchClause = clauses.FetchClause ?? new RowCountClause();
            SetOperationClause = clauses.SetOperationClause ?? new SqlClause();
            SetupClauses = setupClauses;
            FinishClauses = finishClauses;

            // Extract parameters from all clauses (use comment-free version for this)
            var sqlWithoutComments = parser.RemoveSqlComments(statementSql);
            parser.ExtractParameters(Parameters, sqlWithoutComments);
            ListParsedParameters(Parameters.Keys);

            return true;
        }
        catch (Exception ex)
        {
            errorMessage = $"Unexpected error during parsing: {ex.Message}";
            return false;
        }
    }

    #endregion
}
#pragma warning restore S2325

