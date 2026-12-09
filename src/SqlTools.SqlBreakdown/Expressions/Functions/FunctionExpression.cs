namespace SqlTools.SqlBreakdown.Expressions.Functions;

/// <summary>
/// Abstract base class for SQL function expressions. Represents function calls in SQL
/// queries with a function name and zero or more argument expressions.
/// </summary>
/// <remarks>
/// Function expressions enable type-safe representation of SQL functions such as
/// aggregate functions (COUNT, SUM, AVG), date functions (DATEADD, DATEDIFF), string
/// functions (SUBSTRING, CONCAT), and more. Derived classes specify the function name
/// and implement the visitor pattern for SQL generation.
/// </remarks>
/// <example>
/// <code language="csharp">
/// // Example aggregate function
/// public class CountFunction : FunctionExpression
/// {
///     public override string FunctionName => "COUNT";
///
///     public CountFunction(Expression column) : base(column) { }
/// }
///
/// // Usage
/// var qty = new GenericColumnExpression("Quantity", "Orders");
/// var countQty = new CountFunction(qty);
/// // Generates: COUNT(Quantity)
/// </code>
/// </example>
public abstract class FunctionExpression : Expression
{
    /// <summary>
    /// Gets the name of the SQL function.
    /// </summary>
    /// <value>
    /// The function name as it should appear in the generated SQL (e.g., "COUNT",
    /// "SUM", "DATEADD").
    /// </value>
    public abstract string FunctionName { get; }

    /// <summary>
    /// Gets the array of expressions that serve as arguments to the function.
    /// </summary>
    /// <value>Zero or more expressions representing the function arguments.</value>
    public Expression[] Arguments { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="FunctionExpression"/> class.
    /// </summary>
    /// <param name="arguments">
    /// Variable number of expressions serving as function arguments.
    /// </param>
    protected FunctionExpression(params Expression[] arguments)
    {
        Arguments = arguments;
    }
}

