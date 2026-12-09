using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces.Core;

namespace SqlTools.SqlBreakdown.Expressions;

/// <summary>
/// Represents a column expression for pre-registered tables with a unique column
/// identifier. This class is used when working with a predefined metadata system
/// where columns have registered IDs.
/// </summary>
/// <remarks>
/// RegisteredTableColumnExpression is typically used in enterprise systems where
/// table and column metadata is registered in a central repository. Each column has
/// a unique integer identifier that can be used to retrieve additional metadata such
/// as data type, display name, or business logic. Unlike
/// <see cref="GenericColumnExpression"/>, this class requires both a column ID and
/// a <see cref="RegisteredTableSource"/>, providing stronger type safety and
/// metadata integration.
/// </remarks>
/// <example>
/// <code language="csharp">
/// // Create a registered table source
/// var tableSource = new RegisteredTableSource(
///     tableId: 101,
///     schemaName: "dbo",
///     tableName: "Employees",
///     alias: "EMP"
/// );
///
/// // Create column expressions with IDs
/// var employeeId = new RegisteredTableColumnExpression(1, "EmployeeID", tableSource);
/// var firstName = new RegisteredTableColumnExpression(2, "FirstName", tableSource);
/// var salary = new RegisteredTableColumnExpression(3, "Salary", tableSource);
///
/// // Use in query building
/// var query = new QueryBreakdown();
/// query.AddSelectExpression(employeeId);
/// query.AddSelectExpression(firstName);
/// query.AddWhereExpression(salary &gt; 50000);
/// // Generates: SELECT EMP.EmployeeID, EMP.FirstName FROM dbo.Employees EMP WHERE EMP.Salary &gt; 50000
/// </code>
/// </example>
public class RegisteredTableColumnExpression : ColumnExpression<RegisteredTableSource>
{
    /// <summary>
    /// Gets the unique identifier for this column in the registered metadata system.
    /// </summary>
    /// <value>
    /// A positive integer uniquely identifying the column. Must be greater than 0.
    /// </value>
    public int ColumnId { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="RegisteredTableColumnExpression"/> class.
    /// </summary>
    /// <param name="columnId">
    /// The unique identifier for the column. Must be greater than 0.
    /// </param>
    /// <param name="columnName">
    /// The name of the column as it appears in the database schema.
    /// </param>
    /// <param name="tableSource">
    /// The registered table source containing metadata about the parent table.
    /// </param>
    /// <exception cref="ArgumentException">
    /// Thrown when <paramref name="columnId"/> is less than or equal to 0.
    /// </exception>
    /// <remarks>
    /// Example:
    /// <code language="csharp">
    /// var table = new RegisteredTableSource(100, "sales", "Orders", "ORD");
    /// var column = new RegisteredTableColumnExpression(25, "OrderDate", table);
    /// // Column ID 25 can be used to look up additional metadata about this column
    /// </code>
    /// </remarks>
    public RegisteredTableColumnExpression(int columnId, string columnName, RegisteredTableSource tableSource) : base(columnName, tableSource)
    {
        if (columnId <= 0)
        {
            throw new ArgumentException($"{nameof(columnId)} must be greater than 0", nameof(columnId));
        }

        ColumnId = columnId;
    }
}

