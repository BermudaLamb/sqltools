using System.Text;

namespace SqlTools.SqlBreakdown.Classes;

/// <summary>
/// Summary information about a query for quick analysis.
/// </summary>
public class QuerySummary
{
    /// <summary>
    /// Gets or sets the index of the query in the collection.
    /// </summary>
    public int Index { get; set; }

    /// <summary>
    /// Gets or sets whether the query has a SELECT clause.
    /// </summary>
    public bool HasSelectClause { get; set; }

    /// <summary>
    /// Gets or sets whether the query has a FROM clause.
    /// </summary>
    public bool HasFromClause { get; set; }

    /// <summary>
    /// Gets or sets whether the query has a WHERE clause.
    /// </summary>
    public bool HasWhereClause { get; set; }

    /// <summary>
    /// Gets or sets whether the query has a GROUP BY clause.
    /// </summary>
    public bool HasGroupByClause { get; set; }

    /// <summary>
    /// Gets or sets whether the query has a HAVING clause.
    /// </summary>
    public bool HasHavingClause { get; set; }

    /// <summary>
    /// Gets or sets whether the query has an ORDER BY clause.
    /// </summary>
    public bool HasOrderByClause { get; set; }

    /// <summary>
    /// Gets or sets whether the query has JOIN clauses.
    /// </summary>
    public bool HasJoins { get; set; }

    /// <summary>
    /// Gets or sets whether the query has Common Table Expressions (CTEs).
    /// </summary>
    public bool HasCTE { get; set; }

    /// <summary>
    /// Gets or sets the number of columns in the SELECT clause.
    /// </summary>
    public int ColumnCount { get; set; }

    /// <summary>
    /// Gets or sets the number of parameters used.
    /// </summary>
    public int ParameterCount { get; set; }

    /// <summary>
    /// Gets or sets the number of JOIN clauses.
    /// </summary>
    public int JoinCount { get; set; }

    /// <summary>
    /// Returns a string representation of the query summary.
    /// </summary>
    public override string ToString()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Query #{Index}");
        sb.AppendLine($"  SELECT: {(HasSelectClause ? "Yes" : "No")} ({ColumnCount} columns)");
        sb.AppendLine($"  FROM: {(HasFromClause ? "Yes" : "No")}");
        sb.AppendLine($"  WHERE: {(HasWhereClause ? "Yes" : "No")}");
        sb.AppendLine($"  GROUP BY: {(HasGroupByClause ? "Yes" : "No")}");
        sb.AppendLine($"  HAVING: {(HasHavingClause ? "Yes" : "No")}");
        sb.AppendLine($"  ORDER BY: {(HasOrderByClause ? "Yes" : "No")}");
        sb.AppendLine($"  JOINs: {(HasJoins ? "Yes" : "No")} ({JoinCount} joins)");
        sb.AppendLine($"  CTEs: {(HasCTE ? "Yes" : "No")}");
        sb.Append($"  Parameters: {ParameterCount}");
        return sb.ToString();
    }
}
