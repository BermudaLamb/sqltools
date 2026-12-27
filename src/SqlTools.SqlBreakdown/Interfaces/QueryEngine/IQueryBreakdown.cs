using System.Collections;
using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.SqlBreakdown.Interfaces.QueryEngine;

/// <summary>
/// Represents a SQL query broken down into its component parts (SELECT, FROM, WHERE, etc.).
/// </summary>
public interface IQueryBreakdown
{
    /// <summary>
    /// Gets or sets the setup clauses executed before the main query (e.g., temp table creation).
    /// </summary>
    List<string> SetupClauses { get; set; }

    /// <summary>
    /// Gets a value indicating whether the query uses setup clauses.
    /// </summary>
    bool IsUsingSetupClause { get; }

    /// <summary>
    /// Gets or sets the finish clauses executed after the main query (e.g., temp table cleanup).
    /// </summary>
    ArrayList FinishClauses { get; set; }

    /// <summary>
    /// Gets a value indicating whether the query uses finish clauses.
    /// </summary>
    bool IsUsingFinishClause { get; }

    /// <summary>
    /// Gets or sets the WITH clauses (Common Table Expressions).
    /// </summary>
    IReadOnlyList<IWithClause> WithClauses { get; }

    /// <summary>
    /// Gets a value indicating whether the query uses WITH clauses.
    /// </summary>
    bool IsUsingWithClause { get; }

    /// <summary>
    /// Gets or sets the SELECT clause of the query.
    /// </summary>
    SqlExpressionClause SelectClause { get; set; }

    /// <summary>
    /// Gets or sets the FROM clause of the query.
    /// </summary>
    SqlClause FromClause { get; set; }

    /// <summary>
    /// Gets a value indicating whether the query uses a FROM clause.
    /// </summary>
    bool IsUsingFromClause { get; }

    /// <summary>
    /// Gets a value indicating whether the query uses a GROUP BY clause.
    /// </summary>
    bool IsUsingGroupByClause { get; }

    /// <summary>
    /// Gets or sets the GROUP BY clause of the query.
    /// </summary>
    SqlExpressionClause GroupByClause { get; set; }

    /// <summary>
    /// Gets a value indicating whether the query uses a WHERE clause.
    /// </summary>
    bool IsUsingWhereClause { get; }

    /// <summary>
    /// Gets or sets the WHERE clause of the query.
    /// </summary>
    SqlExpressionClause WhereClause { get; set; }

    /// <summary>
    /// Adds a condition to the WHERE clause.
    /// </summary>
    /// <param name="sql">The SQL condition to add.</param>
    void AddWhereClause(string sql);

    /// <summary>
    /// Gets or sets the ORDER BY clause of the query.
    /// </summary>
    OrderByClause OrderByClause { get; set; }

    /// <summary>
    /// Gets a value indicating whether the query uses an ORDER BY clause.
    /// </summary>
    bool IsUsingOrderByClause { get; }

    /// <summary>
    /// Gets or sets the OFFSET clause: the number of rows to skip, without the OFFSET and ROWS keywords (#190).
    /// </summary>
    RowCountClause OffsetClause { get; set; }

    /// <summary>
    /// Gets a value indicating whether the query uses an OFFSET clause.
    /// </summary>
    bool IsUsingOffsetClause { get; }

    /// <summary>
    /// Gets or sets the FETCH clause: the number of rows to return, without the FETCH NEXT … ROWS ONLY (or LIMIT)
    /// keywords (#191).
    /// </summary>
    RowCountClause FetchClause { get; set; }

    /// <summary>
    /// Gets a value indicating whether the query uses a FETCH clause.
    /// </summary>
    bool IsUsingFetchClause { get; }

    /// <summary>
    /// Gets or sets the HAVING clause of the query.
    /// </summary>
    SqlExpressionClause HavingClause { get; set; }

    /// <summary>
    /// Gets a value indicating whether the query uses a HAVING clause.
    /// </summary>
    bool IsUsingHavingClause { get; }

    /// <summary>
    /// Adds a parameter to the query.
    /// </summary>
    /// <param name="parameterName">The parameter name.</param>
    /// <param name="value">The parameter value.</param>
    void AddParameter(string parameterName, object value);

    /// <summary>
    /// Adds multiple parameters to the query.
    /// </summary>
    /// <param name="queryParams">The parameters to add.</param>
    void AddParameter(IEnumerable<IQueryParam> queryParams);

    /// <summary>
    /// Gets the list of parameters for this query.
    /// </summary>
    IEnumerable<IQueryParam> ParameterList { get; }

    /// <summary>
    /// Gets the parameter dictionary containing parameter names and their values. Parameter values can be set or
    /// updated after parsing.
    /// </summary>
    Dictionary<string, object> Parameters { get; }

    /// <summary>
    /// Gets the names of the tables in the FROM clause, each once: those in its comma list, its joins and its
    /// subqueries.
    /// </summary>
    /// <returns>The names as written, without their aliases.</returns>
    IReadOnlyList<string> GetTableNames();

    /// <summary>
    /// Gets the complete SQL statement for this query.
    /// </summary>
    /// <param name="includeSetupFinish">Whether to include setup and finish clauses.</param>
    /// <returns>The SQL statement.</returns>
    string GetSQL(bool includeSetupFinish = true);

    /// <summary>
    /// Gets the complete SQL statement for this query (preferred method name following naming conventions).
    /// </summary>
    /// <param name="includeSetupFinish">Whether to include setup and finish clauses.</param>
    /// <returns>The SQL statement.</returns>
    string GetSql(bool includeSetupFinish = true);

    /// <summary>
    /// Merges another query breakdown into this one.
    /// </summary>
    /// <param name="query">The query to merge.</param>
    void MergeWith(IQueryBreakdown query);

    /// <summary>
    /// Gets the SQL clauses from this query breakdown.
    /// </summary>
    /// <returns>A SqlClauses object containing the current clause properties.</returns>
    SqlClauses GetClauses();

    /// <summary>
    /// Applies SQL clauses from a SqlClauses object to this query breakdown.
    /// Only non-null clauses are applied.
    /// </summary>
    /// <param name="clauses">The SQL clauses to apply.</param>
    void ApplyClauses(SqlClauses? clauses);
}

/// <summary>
/// Represents a named parameter and its value for a SQL query.
/// </summary>
public interface IQueryParam
{
    /// <summary>
    /// Gets the parameter name.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Gets the parameter value.
    /// </summary>
    object Value { get; }
}

