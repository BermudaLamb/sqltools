namespace SqlTools.SqlBreakdown.Classes;

/// <summary>
/// Defines the contract for a WITH clause (Common Table Expression).
/// </summary>
public interface IWithClause : ISqlClause
{
    /// <summary>
    /// Gets or sets the table name for the CTE.
    /// </summary>
    string TableName { get; set; }

    /// <summary>
    /// Gets or sets the parsed SQL clauses representing the CTE query.
    /// </summary>
    SqlClauses? Sql { get; set; }

    /// <summary>
    /// Gets or sets the query breakdown representing the CTE.
    /// This provides access to the full query structure including parameters.
    /// </summary>
    Interfaces.QueryEngine.IQueryBreakdown? Query { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether this CTE is recursive.
    /// Recursive CTEs require a UNION ALL pattern with an anchor member and recursive member.
    /// </summary>
    bool IsRecursive { get; set; }

    /// <summary>
    /// Gets or sets the recursive query (UNION ALL part) for recursive CTEs.
    /// This query represents the recursive member that joins back to the CTE.
    /// Only applicable when IsRecursive is true.
    /// </summary>
    Interfaces.QueryEngine.IQueryBreakdown? RecursiveQuery { get; set; }

    /// <summary>
    /// Gets or sets the explicit column list for the CTE.
    /// When specified, defines column names for the CTE that can differ from the underlying query columns.
    /// Example: WITH users (id, name, email) AS (...)
    /// </summary>
    /// <remarks>
    /// <para>
    /// Column list rules:
    /// <list type="bullet">
    /// <item><description>Must match the number of columns in the CTE's SELECT clause</description></item>
    /// <item><description>Column names override the names from the underlying query</description></item>
    /// <item><description>Required for recursive CTEs to define consistent column names across anchor and recursive members</description></item>
    /// <item><description>Column names should follow SQL identifier rules (alphanumeric, underscores, no special characters)</description></item>
    /// <item><description>Case sensitivity depends on database collation settings</description></item>
    /// </list>
    /// </para>
    /// </remarks>
    List<string>? ColumnList { get; set; }
}

