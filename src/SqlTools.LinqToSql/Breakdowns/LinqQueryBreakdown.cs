using SqlTools.Breakdowns.SqlServer;
using System.Linq.Expressions;
using PostgreSqlBreakdown = SqlTools.Breakdowns.PostgreSql.QueryBreakdown;
using SnowflakeBreakdown = SqlTools.Breakdowns.Snowflake.QueryBreakdown;
using OracleBreakdown = SqlTools.Breakdowns.Oracle.QueryBreakdown;
using MariaDbBreakdown = SqlTools.Breakdowns.MariaDb.QueryBreakdown;
using MySqlBreakdown = SqlTools.Breakdowns.MySql.QueryBreakdown;
using SqliteBreakdown = SqlTools.Breakdowns.Sqlite.QueryBreakdown;
using BigQueryBreakdown = SqlTools.Breakdowns.BigQuery.QueryBreakdown;
using RedshiftBreakdown = SqlTools.Breakdowns.Redshift.QueryBreakdown;
using SapAseBreakdown = SqlTools.Breakdowns.SapAse.QueryBreakdown;
using SqlAnywhereBreakdown = SqlTools.Breakdowns.SqlAnywhere.QueryBreakdown;
using SqlAnywhereSyntax = SqlTools.Breakdowns.SqlAnywhere.SqlAnywhereSyntax;
using ISqlClause = SqlTools.SqlBreakdown.Classes.ISqlClause;

namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>
/// Represents a LINQ to SQL query breakdown, analyzing IQueryable expressions
/// and converting them to SQL Server QueryBreakdown format.
/// </summary>
/// <remarks>
/// This class analyzes LINQ expression trees to extract query components such as
/// SELECT, WHERE, JOIN, GROUP BY, and ORDER BY clauses, making them accessible
/// through the QueryBreakdown interface.
/// </remarks>
public partial class LinqQueryBreakdown : QueryBreakdown
{
    /// <summary>
    /// Gets or sets the original LINQ expression that was analyzed.
    /// </summary>
    public Expression? OriginalExpression { get; set; }

    /// <summary>
    /// Gets or sets the type of the entity being queried.
    /// </summary>
    public Type? EntityType { get; set; }

    /// <summary>
    /// Gets or sets whether this query uses LINQ method syntax.
    /// </summary>
    public bool IsMethodSyntax { get; set; } = true;

    /// <summary>
    /// Gets or sets the list of LINQ method calls in the query chain.
    /// </summary>
    public List<string> MethodCallChain { get; set; } = [];

    /// <summary>
    /// Creates a deep clone of this query breakdown, with a method call chain of its own.
    /// </summary>
    /// <returns>A cloned instance.</returns>
    public override object Clone()
    {
        var clone = (LinqQueryBreakdown)base.Clone();
        clone.MethodCallChain = [.. MethodCallChain];
        return clone;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="LinqQueryBreakdown"/> class.
    /// </summary>
    public LinqQueryBreakdown() : base()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="LinqQueryBreakdown"/> class with SELECT and FROM clauses.
    /// </summary>
    /// <param name="selectClause">The SELECT clause.</param>
    /// <param name="fromClause">The FROM clause (table name or data source).</param>
    public LinqQueryBreakdown(string selectClause, string fromClause) : base(selectClause, fromClause)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="LinqQueryBreakdown"/> class with SELECT, FROM, and WHERE clauses.
    /// </summary>
    /// <param name="selectClause">The SELECT clause.</param>
    /// <param name="fromClause">The FROM clause (table name or data source).</param>
    /// <param name="whereClause">The WHERE clause.</param>
    public LinqQueryBreakdown(string selectClause, string fromClause, string whereClause)
        : base(selectClause, fromClause, whereClause)
    {
    }

    /// <summary>
    /// Analyzes an IQueryable LINQ query and creates a LinqQueryBreakdown.
    /// </summary>
    /// <typeparam name="T">The entity type being queried.</typeparam>
    /// <param name="query">The IQueryable query to analyze.</param>
    /// <returns>A LinqQueryBreakdown representing the query structure.</returns>
    public static LinqQueryBreakdown Analyze<T>(IQueryable<T> query)
    {
        ArgumentNullException.ThrowIfNull(query);

        var breakdown = new LinqQueryBreakdown
        {
            OriginalExpression = query.Expression,
            EntityType = typeof(T)
        };

        var visitor = new Visitors.LinqToSql.LinqExpressionVisitor();
        visitor.Visit(query.Expression);

        // Extract components from visitor
        breakdown.SelectClause.Clause = visitor.SelectClause ?? "*";
        breakdown.FromClause.Clause = visitor.FromClause ?? typeof(T).Name;

        if (!string.IsNullOrEmpty(visitor.WhereClause))
        {
            breakdown.WhereClause.Clause = visitor.WhereClause;
        }

        if (!string.IsNullOrEmpty(visitor.OrderByClause))
        {
            breakdown.OrderByClause.Clause = visitor.OrderByClause;
        }

        if (!string.IsNullOrEmpty(visitor.GroupByClause))
        {
            breakdown.GroupByClause.Clause = visitor.GroupByClause;
        }

        breakdown.MethodCallChain = visitor.MethodCallChain;

        return breakdown;
    }

    /// <summary>
    /// Tries to analyze an IQueryable LINQ query and create a LinqQueryBreakdown.
    /// </summary>
    /// <typeparam name="T">The entity type being queried.</typeparam>
    /// <param name="query">The IQueryable query to analyze.</param>
    /// <param name="result">The resulting LinqQueryBreakdown if successful.</param>
    /// <param name="errorMessage">Error message if analysis fails.</param>
    /// <returns>True if analysis succeeded; otherwise, false.</returns>
    public static bool TryAnalyze<T>(IQueryable<T> query, out LinqQueryBreakdown result, out string errorMessage)
    {
        result = new LinqQueryBreakdown();
        errorMessage = string.Empty;

        try
        {
            result = Analyze(query);
            return true;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            return false;
        }
    }

    /// <summary>
    /// Gets a summary of the LINQ query structure.
    /// </summary>
    /// <returns>A string describing the query composition.</returns>
    public string GetQuerySummary()
    {
        var parts = new List<string>();

        if (!string.IsNullOrEmpty(SelectClause?.Clause))
        {
            parts.Add($"SELECT {SelectClause.Clause}");
        }

        if (!string.IsNullOrEmpty(FromClause?.Clause))
        {
            parts.Add($"FROM {FromClause.Clause}");
        }

        if (!string.IsNullOrEmpty(WhereClause?.Clause))
        {
            parts.Add($"WHERE {WhereClause.Clause}");
        }

        if (!string.IsNullOrEmpty(GroupByClause?.Clause))
        {
            parts.Add($"GROUP BY {GroupByClause.Clause}");
        }

        if (!string.IsNullOrEmpty(OrderByClause?.Clause))
        {
            parts.Add($"ORDER BY {OrderByClause.Clause}");
        }

        return string.Join(" ", parts);
    }

    /// <summary>
    /// Gets the LINQ method call chain as a string.
    /// </summary>
    /// <returns>A string representing the method chain.</returns>
    public string GetMethodChain()
    {
        if (MethodCallChain.Count == 0)
        {
            return "No method calls";
        }

        return string.Join(" -> ", MethodCallChain);
    }

    /// <summary>
    /// Gets a LINQ to SQL query of the specified type based on this breakdown.
    /// </summary>
    /// <typeparam name="T">The entity type for the query.</typeparam>
    /// <returns>An empty queryable. Breakdown analysis is one-way; reconstruction requires the original provider, which is not preserved.</returns>
    /// <remarks>
    /// Always returns an empty queryable today. A future version may reconstruct the LINQ query from
    /// <see cref="OriginalExpression"/> when the provider is available; until then callers receive an
    /// empty result rather than a null reference.
    /// </remarks>
    public override IQueryable<T> GetQuery<T>() where T : class => GetEmptyQueryable<T>();

    /// <summary>
    /// Get and empty queryable of T
    /// </summary>
    /// <typeparam name="T">The entity type for the query.</typeparam>
    /// <returns>An empty IQueryable of the type.</returns>
    public static IQueryable<T> GetEmptyQueryable<T>() where T : class
        => Enumerable.Empty<T>().AsQueryable();

    /// <summary>
    /// Analyzes an INSERT operation for the given entity.
    /// </summary>
    /// <typeparam name="T">The entity type being inserted.</typeparam>
    /// <param name="entity">The entity instance being inserted.</param>
    /// <returns>An InsertBreakdown representing the insert operation.</returns>
    public static Breakdowns.SqlServer.InsertBreakdown AnalyzeInsert<T>(T entity) where T : class
    {
        ArgumentNullException.ThrowIfNull(entity);

        var breakdown = new Breakdowns.SqlServer.InsertBreakdown();
        breakdown.TableName.Clause = typeof(T).Name;

        // Extract property names and values from entity
        var properties = typeof(T).GetProperties();
        var columnNames = new List<string>();
        var valuesList = new List<string>();

        foreach (var prop in properties)
        {
            var value = prop.GetValue(entity);
            columnNames.Add(prop.Name);
            valuesList.Add(value?.ToString() ?? "NULL");
        }

        breakdown.InsertIntoClause.Clause = string.Join(", ", columnNames);
        breakdown.ValuesClause.Clause = string.Join(", ", valuesList);

        return breakdown;
    }

    /// <summary>
    /// Analyzes an INSERT operation for multiple entities.
    /// </summary>
    /// <typeparam name="T">The entity type being inserted.</typeparam>
    /// <param name="entities">The entities being inserted.</param>
    /// <returns>An InsertBreakdown representing the bulk insert operation.</returns>
    public static Breakdowns.SqlServer.InsertBreakdown AnalyzeInsertRange<T>(IEnumerable<T> entities) where T : class
    {
        var entitiesList = entities?.ToList() ?? [];
        if (entitiesList.Count == 0)
        {
            throw new ArgumentException("Must provide at least one entity to insert.", nameof(entities));
        }

        var breakdown = new Breakdowns.SqlServer.InsertBreakdown();
        breakdown.TableName.Clause = typeof(T).Name;

        // Use the entity type to get column names
        var properties = typeof(T).GetProperties();
        var columnNames = new List<string>();

        foreach (var prop in properties)
        {
            columnNames.Add(prop.Name);
        }

        breakdown.InsertIntoClause.Clause = string.Join(", ", columnNames);

        // Add values for each entity
        var allValues = new List<string>();
        foreach (var entity in entitiesList)
        {
            var rowValues = new List<string>();
            foreach (var prop in properties)
            {
                var value = prop.GetValue(entity);
                rowValues.Add(value?.ToString() ?? "NULL");
            }
            allValues.Add($"({string.Join(", ", rowValues)})");
        }

        breakdown.ValuesClause.Clause = string.Join(", ", allValues);

        return breakdown;
    }

    /// <summary>
    /// Analyzes a DELETE operation based on a filter expression.
    /// </summary>
    /// <typeparam name="T">The entity type being deleted.</typeparam>
    /// <param name="filterExpression">The filter expression defining which entities to delete.</param>
    /// <returns>A DeleteBreakdown representing the delete operation.</returns>
    public static Breakdowns.SqlServer.DeleteBreakdown AnalyzeDelete<T>(Expression<Func<T, bool>> filterExpression) where T : class
    {
        ArgumentNullException.ThrowIfNull(filterExpression);

        var breakdown = new Breakdowns.SqlServer.DeleteBreakdown();
        breakdown.FromClause.Clause = typeof(T).Name;

        // Analyze the filter expression to extract WHERE clause
        var visitor = new Visitors.LinqToSql.LinqExpressionVisitor();
        visitor.Visit(filterExpression);

        if (!string.IsNullOrEmpty(visitor.WhereClause))
        {
            breakdown.WhereClause.Clause = visitor.WhereClause;
        }

        return breakdown;
    }

    /// <summary>
    /// Analyzes an UPDATE operation based on filter and update expressions.
    /// </summary>
    /// <typeparam name="T">The entity type being updated.</typeparam>
    /// <param name="filterExpression">The filter expression defining which entities to update.</param>
    /// <param name="updateExpression">The update expression defining what to update.</param>
    /// <returns>An UpdateBreakdown representing the update operation.</returns>
    public static Breakdowns.SqlServer.UpdateBreakdown AnalyzeUpdate<T>(
        Expression<Func<T, bool>> filterExpression,
        Expression<Func<T, T>> updateExpression) where T : class
    {
        ArgumentNullException.ThrowIfNull(filterExpression);
        ArgumentNullException.ThrowIfNull(updateExpression);

        var breakdown = new Breakdowns.SqlServer.UpdateBreakdown();
        breakdown.TableName.Clause = typeof(T).Name;

        // Analyze filter expression for WHERE clause
        var filterVisitor = new Visitors.LinqToSql.LinqExpressionVisitor();
        filterVisitor.Visit(filterExpression);

        if (!string.IsNullOrEmpty(filterVisitor.WhereClause))
        {
            breakdown.WhereClause.Clause = filterVisitor.WhereClause;
        }

        // For the SET clause, we collect property assignments
        var setClauseParts = new List<string>();
        if (updateExpression.Body is System.Linq.Expressions.NewExpression newExpr)
        {
            for (int i = 0; i < newExpr.Arguments.Count; i++)
            {
                var arg = newExpr.Arguments[i];
                var member = newExpr.Members?[i];
                if (member != null)
                {
                    setClauseParts.Add($"{member.Name} = {arg}");
                }
            }
        }

        if (setClauseParts.Count > 0)
        {
            breakdown.SetClause.Clause = string.Join(", ", setClauseParts);
        }

        return breakdown;
    }

    /// <summary>
    /// Analyzes a procedure call breakdown.
    /// </summary>
    /// <param name="procedureName">The name of the stored procedure.</param>
    /// <param name="parameters">The procedure parameters.</param>
    /// <returns>A ProcedureBreakdown representing the procedure call.</returns>
    public static Breakdowns.SqlServer.ProcedureBreakdown AnalyzeProcedure(string procedureName, params object[] parameters)
    {
        if (string.IsNullOrWhiteSpace(procedureName))
        {
            throw new ArgumentException("Procedure name cannot be null or empty.", nameof(procedureName));
        }

        var breakdown = new Breakdowns.SqlServer.ProcedureBreakdown();
        breakdown.ProcedureName.Clause = procedureName;

        if (parameters != null && parameters.Length > 0)
        {
            for (int i = 0; i < parameters.Length; i++)
            {
                var paramName = $"@param{i}";
                var paramValue = parameters[i]?.ToString() ?? "NULL";
                breakdown.Parameters.Add(paramName, paramValue);
            }
        }

        return breakdown;
    }

    /// <summary>
    /// Analyzes a query execution trace context.
    /// </summary>
    /// <typeparam name="T">The entity type being traced.</typeparam>
    /// <param name="query">The query being traced.</param>
    /// <param name="executionContext">Additional execution context.</param>
    /// <returns>A string representation of the trace analysis.</returns>
    public static string AnalyzeTrace<T>(IQueryable<T> query, string? executionContext = null) where T : class
    {
        ArgumentNullException.ThrowIfNull(query);

        var lines = new List<string>
        {
            $"Trace Context for {typeof(T).Name}",
            $"Entity Type: {typeof(T).FullName}",
            $"Query Provider: {query.Provider?.GetType().Name ?? "Unknown"}",
            $"Expression: {query.Expression}"
        };

        if (!string.IsNullOrWhiteSpace(executionContext))
        {
            lines.Add($"Execution Context: {executionContext}");
        }

        lines.Add($"Timestamp: {DateTime.UtcNow:O}");

        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>
    /// Converts this LINQ breakdown to a SQL Server QueryBreakdown.
    /// </summary>
    /// <returns>A SQL Server QueryBreakdown with the same clauses as this breakdown.</returns>
    public SqlTools.Breakdowns.SqlServer.QueryBreakdown ConvertToSqlServerBreakdown()
    {
        return CopyClausesTo(new SqlTools.Breakdowns.SqlServer.QueryBreakdown());
    }

    /// <summary>
    /// Converts this LINQ breakdown to a PostgreSQL QueryBreakdown.
    /// </summary>
    /// <returns>A PostgreSQL QueryBreakdown with the same clauses as this breakdown.</returns>
    public PostgreSqlBreakdown ConvertToPostgreSqlBreakdown()
    {
        return CopyClausesTo(new PostgreSqlBreakdown());
    }

    /// <summary>
    /// Converts this LINQ breakdown to a Snowflake QueryBreakdown.
    /// </summary>
    /// <returns>A Snowflake QueryBreakdown with the same clauses as this breakdown.</returns>
    public SnowflakeBreakdown ConvertToSnowflakeBreakdown()
    {
        return CopyClausesTo(new SnowflakeBreakdown());
    }

    /// <summary>
    /// Converts this LINQ breakdown to an Oracle QueryBreakdown (#170).
    /// </summary>
    /// <returns>An Oracle QueryBreakdown with the same clauses as this breakdown.</returns>
    public OracleBreakdown ConvertToOracleBreakdown()
    {
        return CopyClausesTo(new OracleBreakdown());
    }

    /// <summary>
    /// Converts this LINQ breakdown to a MySQL QueryBreakdown (#178).
    /// </summary>
    /// <returns>A MySQL QueryBreakdown with the same clauses as this breakdown.</returns>
    public MySqlBreakdown ConvertToMySqlBreakdown()
    {
        return CopyClausesTo(new MySqlBreakdown());
    }

    /// <summary>
    /// Converts this LINQ breakdown to a MariaDB QueryBreakdown (#179).
    /// </summary>
    /// <returns>A MariaDB QueryBreakdown with the same clauses as this breakdown.</returns>
    public MariaDbBreakdown ConvertToMariaDbBreakdown()
    {
        return CopyClausesTo(new MariaDbBreakdown());
    }

    /// <summary>
    /// Converts this LINQ breakdown to a SQLite QueryBreakdown (#180).
    /// </summary>
    /// <returns>A SQLite QueryBreakdown with the same clauses as this breakdown.</returns>
    public SqliteBreakdown ConvertToSqliteBreakdown()
    {
        return CopyClausesTo(new SqliteBreakdown());
    }

    /// <summary>
    /// Converts this LINQ breakdown to a BigQuery QueryBreakdown (#181).
    /// </summary>
    /// <returns>A BigQuery QueryBreakdown with the same clauses as this breakdown.</returns>
    public BigQueryBreakdown ConvertToBigQueryBreakdown()
    {
        return CopyClausesTo(new BigQueryBreakdown());
    }

    /// <summary>
    /// Converts this LINQ breakdown to a Redshift QueryBreakdown (#182). Its row count is written as LIMIT.
    /// </summary>
    /// <returns>A Redshift QueryBreakdown with the same clauses as this breakdown.</returns>
    public RedshiftBreakdown ConvertToRedshiftBreakdown()
    {
        return CopyClausesTo(new RedshiftBreakdown());
    }

    /// <summary>
    /// Converts this LINQ breakdown to a SAP ASE QueryBreakdown (#183). Its row count is written as <c>TOP n</c>, which
    /// every version runs, and with an offset as <c>ROWS LIMIT n OFFSET m</c>, which needs SAP ASE 16.0 SP03 or later.
    /// </summary>
    /// <returns>A SAP ASE QueryBreakdown with the same clauses as this breakdown.</returns>
    public SapAseBreakdown ConvertToSapAseBreakdown()
    {
        return CopyClausesTo(new SapAseBreakdown());
    }

    /// <summary>
    /// Converts this LINQ breakdown to a SAP SQL Anywhere QueryBreakdown (#184), in Watcom SQL unless
    /// <paramref name="syntax"/> says Transact-SQL. Its row count and offset are written as <c>TOP n START AT m</c>,
    /// which every version runs, or with <c>LIMIT n OFFSET m</c> when the offset isn't a number.
    /// </summary>
    /// <param name="syntax">The dialect to write it in: Watcom SQL, the default, or Transact-SQL.</param>
    /// <returns>A SQL Anywhere QueryBreakdown with the same clauses as this breakdown.</returns>
    public SqlAnywhereBreakdown ConvertToSqlAnywhereBreakdown(SqlAnywhereSyntax syntax = SqlAnywhereSyntax.Watcom)
    {
        return CopyClausesTo(new SqlAnywhereBreakdown { Syntax = syntax });
    }

    // Every dialect's QueryBreakdown derives from SQL Server's, so one copy of the clauses serves them all.
    private T CopyClausesTo<T>(T target) where T : QueryBreakdown
    {
        target.Comment = Comment;
        CopyClause(SelectClause, target.SelectClause);
        CopyClause(FromClause, target.FromClause);
        CopyClause(WhereClause, target.WhereClause);
        CopyClause(GroupByClause, target.GroupByClause);
        CopyClause(HavingClause, target.HavingClause);
        CopyClause(SetOperationClause, target.SetOperationClause);
        CopyClause(OrderByClause, target.OrderByClause);
        CopyClause(OffsetClause, target.OffsetClause);
        CopyClause(FetchClause, target.FetchClause);
        return target;
    }

    private static void CopyClause(ISqlClause? source, ISqlClause target)
    {
        target.Clause = source?.Clause;
        target.Comment = source?.Comment;
    }

    #region Dialect-Specific SQL Generation

    /// <summary>
    /// Generates SQL Server T-SQL from this breakdown.
    /// </summary>
    /// <returns>SQL Server formatted SQL statement.</returns>
    public string ToSqlServerSql()
    {
        return ConvertToSqlServerBreakdown().GetSql();
    }

    /// <summary>
    /// Generates PostgreSQL SQL from this breakdown.
    /// </summary>
    /// <returns>PostgreSQL formatted SQL statement.</returns>
    public string ToPostgreSqlSql()
    {
        return ConvertToPostgreSqlBreakdown().GetSql();
    }

    /// <summary>
    /// Generates Snowflake SQL from this breakdown.
    /// </summary>
    /// <returns>Snowflake formatted SQL statement.</returns>
    public string ToSnowflakeSql()
    {
        return ConvertToSnowflakeBreakdown().GetSql();
    }

    /// <summary>
    /// Generates Oracle SQL from this breakdown (#170).
    /// </summary>
    /// <returns>Oracle formatted SQL statement.</returns>
    public string ToOracleSql()
    {
        return ConvertToOracleBreakdown().GetSql();
    }

    /// <summary>
    /// Generates MySQL SQL from this breakdown (#178).
    /// </summary>
    /// <returns>MySQL formatted SQL statement.</returns>
    public string ToMySqlSql()
    {
        return ConvertToMySqlBreakdown().GetSql();
    }

    /// <summary>
    /// Generates MariaDB SQL from this breakdown (#179).
    /// </summary>
    /// <returns>MariaDB formatted SQL statement.</returns>
    public string ToMariaDbSql()
    {
        return ConvertToMariaDbBreakdown().GetSql();
    }

    /// <summary>
    /// Generates SQLite SQL from this breakdown (#180).
    /// </summary>
    /// <returns>SQLite formatted SQL statement.</returns>
    public string ToSqliteSql()
    {
        return ConvertToSqliteBreakdown().GetSql();
    }

    /// <summary>
    /// Generates BigQuery SQL from this breakdown (#181).
    /// </summary>
    /// <returns>BigQuery formatted SQL statement.</returns>
    public string ToBigQuerySql()
    {
        return ConvertToBigQueryBreakdown().GetSql();
    }

    /// <summary>
    /// Generates Redshift SQL from this breakdown (#182).
    /// </summary>
    /// <returns>Redshift formatted SQL statement.</returns>
    public string ToRedshiftSql()
    {
        return ConvertToRedshiftBreakdown().GetSql();
    }

    /// <summary>
    /// Generates SAP ASE SQL from this breakdown (#183).
    /// </summary>
    /// <returns>SAP ASE formatted SQL statement.</returns>
    public string ToSapAseSql()
    {
        return ConvertToSapAseBreakdown().GetSql();
    }

    /// <summary>
    /// Generates SAP SQL Anywhere SQL from this breakdown (#184).
    /// </summary>
    /// <param name="syntax">The dialect to write it in: Watcom SQL, the default, or Transact-SQL.</param>
    /// <returns>SQL Anywhere formatted SQL statement.</returns>
    public string ToSqlAnywhereSql(SqlAnywhereSyntax syntax = SqlAnywhereSyntax.Watcom)
    {
        return ConvertToSqlAnywhereBreakdown(syntax).GetSql();
    }

    #endregion

    #region Query Analysis and Validation

    /// <summary>
    /// Determines if this query has a WHERE clause for safe modification operations.
    /// </summary>
    /// <returns>True if WHERE clause exists; otherwise, false.</returns>
    public bool HasWhereClause()
    {
        return !string.IsNullOrWhiteSpace(WhereClause?.Clause);
    }

    /// <summary>
    /// Determines if this query has GROUP BY clause.
    /// </summary>
    /// <returns>True if GROUP BY clause exists; otherwise, false.</returns>
    public bool HasGroupByClause()
    {
        return !string.IsNullOrWhiteSpace(GroupByClause?.Clause);
    }

    /// <summary>
    /// Determines if this query selects all columns (SELECT *).
    /// </summary>
    /// <returns>True if SELECT contains *; otherwise, false.</returns>
    public bool SelectsAllColumns()
    {
        return SelectClause?.Clause?.Contains('*') ?? false;
    }

    /// <summary>
    /// Gets query complexity estimate based on clause count.
    /// </summary>
    /// <returns>Complexity level: Simple, Moderate, or Complex.</returns>
    public string GetComplexityLevel()
    {
        var clauseCount = 0;
        if (HasWhereClause())
        {
            clauseCount++;
        }
        if (HasGroupByClause())
        {
            clauseCount++;
        }
        if (!string.IsNullOrWhiteSpace(HavingClause?.Clause))
        {
            clauseCount++;
        }
        if (!string.IsNullOrWhiteSpace(OrderByClause?.Clause))
        {
            clauseCount++;
        }

        return clauseCount switch
        {
            0 => "Simple",
            1 or 2 => "Moderate",
            _ => "Complex"
        };
    }

    /// <summary>
    /// Gets a detailed natural language explanation of what this query does.
    /// </summary>
    /// <returns>Human-readable query explanation.</returns>
    public string GetDetailedExplanation()
    {
        var lines = new List<string>();

        // Basic query structure
        if (!string.IsNullOrWhiteSpace(SelectClause?.Clause))
        {
            var what = SelectsAllColumns() ? "all columns" : "specific columns";
            lines.Add($"This query selects {what}");
        }

        if (!string.IsNullOrWhiteSpace(FromClause?.Clause))
        {
            lines.Add($"from the {FromClause.Clause} table");
        }

        // Filtering
        if (HasWhereClause())
        {
            lines.Add($"where {WhereClause.Clause}");
        }

        // Grouping
        if (HasGroupByClause())
        {
            lines.Add($"grouped by {GroupByClause.Clause}");
        }

        // Filtering grouped results
        if (!string.IsNullOrWhiteSpace(HavingClause?.Clause))
        {
            lines.Add($"with groups filtered where {HavingClause.Clause}");
        }

        // Sorting
        if (!string.IsNullOrWhiteSpace(OrderByClause?.Clause))
        {
            lines.Add($"sorted by {OrderByClause.Clause}");
        }

        // Complexity note
        var complexity = GetComplexityLevel();
        if (complexity != "Simple")
        {
            lines.Add($"(Complexity: {complexity})");
        }

        return string.Join(" ", lines);
    }

    #endregion
}
