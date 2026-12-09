using SqlTools.SqlBreakdown.Expressions.Conditional.Comparisons;
using SqlTools.SqlBreakdown.Expressions.Conditional.Logical;
using SqlTools.SqlBreakdown.Expressions.Literals;

namespace SqlTools.SqlBreakdown.Expressions.Conditional;

/// <summary>
/// Base class for expressions that evaluate to a boolean (true/false) result. Provides
/// logical operators (AND, OR, NOT) for combining boolean conditions.
/// </summary>
/// <remarks>
/// Boolean expressions are the foundation for WHERE clauses, HAVING clauses, and other
/// conditional SQL constructs. This class provides operator overloading for logical
/// operations and smart negation that optimizes expression trees.
/// </remarks>
/// <example>
/// <code language="csharp">
/// var price = new GenericColumnExpression("Price", "Products");
/// var category = new GenericColumnExpression("Category", "Products");
///
/// // Comparison operations return BooleanExpression
/// BooleanExpression expensive = price &gt; 100;
/// BooleanExpression inCategory = category == "Electronics";
///
/// // Combine with logical operators
/// var complexFilter = expensive &amp; inCategory; // AND
/// var alternativeFilter = expensive &pipe; inCategory; // OR
/// var notExpensive = !expensive; // NOT
///
/// // Use in query
/// query.AddWhereExpression(complexFilter);
/// // Generates: WHERE Price &gt; 100 AND Category = 'Electronics'
/// </code>
/// </example>
public abstract class BooleanExpression : Expression
{
    /// <summary>
    /// Combines two boolean expressions with a logical AND operation.
    /// </summary>
    /// <param name="a">The left boolean expression.</param>
    /// <param name="b">The right boolean expression.</param>
    /// <returns>
    /// An <see cref="AndExpression"/> combining both expressions, or the non-null
    /// expression if one operand is null.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown when both expressions are null.
    /// </exception>
    public static BooleanExpression operator &(BooleanExpression? a, BooleanExpression? b)
    {
        if (a is null && b is not null)
        {
            return b;
        }

        if (b is null && a is not null)
        {
            return a;
        }

        if (a is null && b is null)
        {
            throw new InvalidOperationException("both expressions cannot be null");
        }

        return new AndExpression(a!, b!);
    }

    /// <summary>
    /// Combines two boolean expressions with a logical OR operation.
    /// </summary>
    /// <param name="a">The left boolean expression.</param>
    /// <param name="b">The right boolean expression.</param>
    /// <returns>
    /// An <see cref="OrExpression"/> combining both expressions, or the non-null
    /// expression if one operand is null.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown when both expressions are null.
    /// </exception>
    public static BooleanExpression operator |(BooleanExpression? a, BooleanExpression? b)
    {
        if (a is null && b is not null)
        {
            return b;
        }

        if (b is null && a is not null)
        {
            return a;
        }

        if (a is null && b is null)
        {
            throw new InvalidOperationException("both expressions cannot be null");
        }

        return new OrExpression(a!, b!);
    }

    /// <summary>
    /// Negates a boolean expression, applying logical NOT. Applies intelligent
    /// optimization to flip comparison operators rather than wrapping in NOT.
    /// </summary>
    /// <param name="a">The boolean expression to negate.</param>
    /// <returns>
    /// An optimized negated expression. For example, (a == b) becomes (a != b),
    /// and (IN) becomes (NOT IN), rather than wrapping in a NOT expression.
    /// </returns>
    public static BooleanExpression operator !(BooleanExpression a)
    {
        return a switch
        {
            EqualToExpression equalTo => new NotEqualToExpression(equalTo.ExpressionA, equalTo.ExpressionB),
            NotEqualToExpression notEqual => new EqualToExpression(notEqual.ExpressionA, notEqual.ExpressionB),
            InExpression inExpression => new NotInExpression(inExpression.SearchExpression, inExpression.ValuesToCompare),
            NotInExpression notInExpression => new InExpression(notInExpression.SearchExpression, notInExpression.ValuesToCompare),
            _ => new NotExpression(a)
        };
    }

    /// <summary>
    /// Gets a boolean literal expression representing TRUE.
    /// </summary>
    public static BooleanExpression True => new BooleanLiteralExpression(true);

    /// <summary>
    /// Gets a boolean literal expression representing FALSE.
    /// </summary>
    public static BooleanExpression False => new BooleanLiteralExpression(false);
}

