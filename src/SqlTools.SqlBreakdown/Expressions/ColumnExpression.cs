using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces.Core;

using System.Diagnostics;

namespace SqlTools.SqlBreakdown.Expressions;

/// <summary>
/// Base class for all column expression types in SQL queries. Provides the fundamental
/// column name property and validation for derived column expression classes.
/// </summary>
/// <remarks>
/// This abstract class serves as the foundation for various column expression types
/// including <see cref="GenericColumnExpression"/> and
/// <see cref="RegisteredTableColumnExpression"/>.
/// </remarks>
[DebuggerDisplay("{ColumnName,nq}", Name = "ColumnExpression")]
public abstract class ColumnExpression : Expression
{
    /// <summary>
    /// Gets the name of the column.
    /// </summary>
    /// <value>The column name as it appears in the database schema.</value>
    public string ColumnName { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ColumnExpression"/> class.
    /// </summary>
    /// <param name="columnName">
    /// The name of the column. Cannot be null or whitespace.
    /// </param>
    /// <exception cref="ArgumentException">
    /// Thrown when <paramref name="columnName"/> is null or whitespace.
    /// </exception>
    protected ColumnExpression(string columnName)
    {
        if (string.IsNullOrWhiteSpace(columnName))
        {
            throw new ArgumentException($"{nameof(columnName)} cannot be null or whitespace", nameof(columnName));
        }

        ColumnName = columnName;
    }
}

/// <summary>
/// Generic base class for column expressions that are associated with a specific table
/// source. Provides column name, table source reference, and implements the visitor
/// pattern for SQL generation.
/// </summary>
/// <typeparam name="TSource">
/// The type of table source, must derive from <see cref="SelectSource"/>.
/// </typeparam>
/// <remarks>
/// This generic base class enables type-safe column expressions that maintain a
/// reference to their source table, allowing for proper table qualification in
/// generated SQL statements. The visitor pattern implementation
/// (<see cref="Accept{T}"/>) allows different SQL dialects to generate appropriate
/// syntax for the column reference.
/// </remarks>
/// <example>
/// <code language="csharp">
/// // Example with GenericColumnExpression
/// var tableSource = new TableSource("Employees");
/// var column = new GenericColumnExpression("FirstName", tableSource);
/// var visitor = new CommandVisitor();
/// string sql = column.Accept(visitor); // Returns: Employees.FirstName
/// </code>
/// </example>
[DebuggerDisplay("{Source,nq}.{ColumnName,nq}")]
public abstract class ColumnExpression<TSource> : ColumnExpression
    where TSource : SelectSource
{
    /// <summary>
    /// Gets the table source that this column belongs to.
    /// </summary>
    /// <value>
    /// The source table containing schema, table name, and alias information.
    /// </value>
    public TSource Source { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ColumnExpression{TSource}"/> class.
    /// </summary>
    /// <param name="columnName">
    /// The name of the column. Cannot be null or whitespace.
    /// </param>
    /// <param name="source">The table source. Cannot be null.</param>
    /// <exception cref="ArgumentException">
    /// Thrown when <paramref name="columnName"/> is null or whitespace.
    /// </exception>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="source"/> is null.
    /// </exception>
    protected ColumnExpression(string columnName, TSource source) : base(columnName)
    {
        if (string.IsNullOrWhiteSpace(columnName))
        {
            throw new ArgumentException($"{nameof(columnName)} cannot be null or whitespace", nameof(columnName));
        }

        Source = source ?? throw new ArgumentNullException(nameof(source));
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
    /// The result from the visitor's processing of this column expression.
    /// </returns>
    public override T Accept<T>(IVisitor<T> visitor)
    {
        return visitor.VisitColumnExpression(this);
    }
}

