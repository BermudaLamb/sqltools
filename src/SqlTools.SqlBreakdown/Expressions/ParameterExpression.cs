using SqlTools.SqlBreakdown.Interfaces.Core;

namespace SqlTools.SqlBreakdown.Expressions;

/// <summary>
/// Represents a SQL parameter placeholder in a query expression. Parameters are used
/// for parameterized queries to prevent SQL injection and improve query plan caching.
/// </summary>
/// <remarks>
/// ParameterExpression creates a placeholder that will be replaced with an actual
/// value at query execution time. The parameter name should match the key used when
/// adding parameter values to the query's parameter collection. The parameter prefix
/// (@ or :) is typically managed by the visitor implementation and does not need to
/// be included in the parameter name.
/// <para>Parameter syntax by SQL dialect:</para>
/// <list type="bullet">
/// <item><description>SQL Server/T-SQL: @ParameterName</description></item>
/// <item><description>Snowflake: :ParameterName</description></item>
/// <item><description>Oracle: :ParameterName</description></item>
/// </list>
/// </remarks>
/// <example>
/// <code language="csharp">
/// // Create parameter expressions
/// var userIdParam = new ParameterExpression("UserId");
/// var statusParam = new ParameterExpression("Status");
///
/// // Use in query building
/// var query = new QueryBreakdown();
/// query.FromClause.Clause = "Users";
///
/// var userId = new GenericColumnExpression("UserId", "Users");
/// var status = new GenericColumnExpression("Status", "Users");
///
/// query.AddWhereExpression(userId == userIdParam);
/// query.AddWhereExpression(status == statusParam, null, "AND");
///
/// // Add parameter values
/// query.AddParameter("UserId", 12345);
/// query.AddParameter("Status", "Active");
///
/// // Generates:
/// // SELECT * FROM Users WHERE UserId = @UserId AND Status = @Status
/// // With parameters: @UserId = 12345, @Status = 'Active'
/// </code>
/// </example>
public class ParameterExpression : Expression
{
    /// <summary>
    /// Gets the name of the parameter.
    /// </summary>
    /// <value>
    /// The parameter name without prefix. The prefix (@ or :) is added by the SQL visitor
    /// based on the target SQL dialect.
    /// </value>
    public string ParameterName { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ParameterExpression"/> class.
    /// </summary>
    /// <param name="parameterName">
    /// The name of the parameter. Should not include the parameter prefix (@ or :).
    /// The prefix will be added automatically based on the SQL dialect.
    /// </param>
    /// <remarks>
    /// Example:
    /// <code language="csharp">
    /// // Correct usage - no prefix
    /// var param1 = new ParameterExpression("EmployeeId");
    /// // Will generate @EmployeeId for SQL Server or :EmployeeId for Snowflake
    /// </code>
    /// </remarks>
    public ParameterExpression(string parameterName)
    {
        ParameterName = parameterName;
    }

    /// <summary>
    /// Accepts a visitor for the visitor pattern, allowing different SQL
    /// generation strategies.
    /// </summary>
    /// <typeparam name="T">The return type of the visitor.</typeparam>
    /// <param name="visitor">
    /// The visitor instance that will process this expression.
    /// </param>
    /// <returns>
    /// The result from the visitor's processing of this parameter expression,
    /// typically the parameter placeholder string.
    /// </returns>
    public override T Accept<T>(IVisitor<T> visitor)
    {
        return visitor.VisitParameterExpression(this);
    }
}


