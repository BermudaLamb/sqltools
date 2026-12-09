using SqlTools.SqlBreakdown.Interfaces.Core;

namespace SqlTools.SqlBreakdown.Expressions.Conditional;

/// <summary>
/// Tests whether an expression matches any value in an explicit list of values.
/// Generates SQL IN clause.
/// </summary>
/// <remarks>
/// InExpression is equivalent to a series of OR conditions checking equality with each
/// value in the list. The SQL visitor generates optimized IN syntax.
/// </remarks>
/// <example>
/// <code language="csharp">
/// var category = new GenericColumnExpression("Category", "Products");
///
/// // Create IN expression
/// var filter = new InExpression(
///     category,
///     "Electronics",
///     "Computers",
///     "Software"
/// );
///
/// // Use in query
/// query.AddWhereExpression(filter);
/// // Generates: WHERE Category IN ('Electronics', 'Computers', 'Software')
/// </code>
/// </example>
public class InExpression : BooleanExpression
{
    /// <summary>
    /// Gets the expression to search for in the value list.
    /// </summary>
    public Expression SearchExpression { get; }

    /// <summary>
    /// Gets the array of values to compare against.
    /// </summary>
    public Expression[] ValuesToCompare { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="InExpression"/> class.
    /// </summary>
    /// <param name="searchExpression">The expression to search for.</param>
    /// <param name="valuesToCompare">
    /// Expressions representing the values to compare against. The search expression
    /// matches if it equals any of these values.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="valuesToCompare"/> is null.
    /// </exception>
    /// <remarks>
    /// Example:
    /// <code language="csharp">
    /// var category = new GenericColumnExpression("Category", "Products");
    /// var filter = new InExpression(category, "Electronics", "Computers");
    /// // Generates: Category IN ('Electronics', 'Computers')
    /// </code>
    /// </remarks>
    public InExpression(Expression searchExpression, params Expression[] valuesToCompare)
    {
        SearchExpression = searchExpression;
        ValuesToCompare = valuesToCompare ?? throw new ArgumentNullException(nameof(valuesToCompare));
    }

    public override T Accept<T>(IVisitor<T> visitor)
    {
        return visitor.VisitInExpression(this);
    }
}

