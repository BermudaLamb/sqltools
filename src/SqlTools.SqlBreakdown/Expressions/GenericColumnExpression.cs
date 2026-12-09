using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces.Core;

namespace SqlTools.SqlBreakdown.Expressions;

/// <summary>
/// Represents a generic column reference in a SQL query with support for table and
/// schema qualification. This class provides a flexible way to reference columns
/// without requiring pre-registered table metadata, making it ideal for dynamic
/// query construction and ad-hoc queries.
/// </summary>
/// <remarks>
/// Unlike <see cref="RegisteredTableColumnExpression"/>, which requires a
/// pre-registered table source with column IDs, GenericColumnExpression allows
/// referencing any column by name with optional table and schema qualification.
/// This class supports operator overloading for building complex expressions using
/// standard mathematical and comparison operators (+, -, *, /, ==, !=, &gt;, &lt;, &gt;=, &lt;=).
/// </remarks>
/// <example>
/// <code language="csharp">
/// // Simple column reference
/// var price = new GenericColumnExpression("Price", "Products");
///
/// // Column with schema qualification
/// var customerId = new GenericColumnExpression("CustomerID", "dbo", "Customers");
///
/// // Using operator overloads for arithmetic
/// var priceWithTax = price * 1.1m;
/// var totalPrice = price + 10;
///
/// // Using comparison operators
/// var expensiveItems = price &gt; 100;
///
/// // Building a complete query
/// var query = new QueryBreakdown();
/// query.FromClause.Clause = "Products";
/// query.AddSelectExpression(price);
/// query.AddSelectExpression(priceWithTax, "PriceWithTax");
/// query.AddWhereExpression(expensiveItems);
/// // Generates: SELECT Price, (Price * 1.1) AS PriceWithTax FROM Products WHERE Price &gt; 100
/// </code>
/// </example>
public class GenericColumnExpression : ColumnExpression<TableSource>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="GenericColumnExpression"/> class
    /// with schema and table qualification.
    /// </summary>
    /// <param name="columnName">The name of the column.</param>
    /// <param name="schema">The schema name (e.g., "dbo").</param>
    /// <param name="tableName">The table name.</param>
    /// <remarks>
    /// Example:
    /// <code language="csharp">
    /// var column = new GenericColumnExpression("EmployeeID", "hr", "Employees");
    /// // Results in: hr.Employees.EmployeeID in the generated SQL
    /// </code>
    /// </remarks>
    public GenericColumnExpression(string columnName, string schema, string tableName) : this(columnName, new TableSource(tableName, schema))
    {

    }

    /// <summary>
    /// Initializes a new instance of the <see cref="GenericColumnExpression"/> class
    /// with table qualification.
    /// </summary>
    /// <param name="columnName">The name of the column.</param>
    /// <param name="tableName">The table name.</param>
    /// <remarks>
    /// Example:
    /// <code language="csharp">
    /// var column = new GenericColumnExpression("ProductName", "Products");
    /// // Results in: Products.ProductName in the generated SQL
    /// </code>
    /// </remarks>
    public GenericColumnExpression(string columnName, string tableName) : this(columnName, new TableSource(tableName))
    {

    }

    /// <summary>
    /// Initializes a new instance of the <see cref="GenericColumnExpression"/> class
    /// with a table source.
    /// </summary>
    /// <param name="columnName">The name of the column.</param>
    /// <param name="source">
    /// The table source containing table and optional schema information.
    /// </param>
    /// <remarks>
    /// Example:
    /// <code language="csharp">
    /// var tableSource = new TableSource("Orders", "sales");
    /// var column = new GenericColumnExpression("OrderDate", tableSource);
    /// // Results in: sales.Orders.OrderDate in the generated SQL
    /// </code>
    /// </remarks>
    public GenericColumnExpression(string columnName, TableSource source) : base(columnName, source)
    {

    }
}

