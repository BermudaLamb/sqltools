using SqlTools.SqlBreakdown.Interfaces.Core;

using SqlTools.SqlBreakdown.Expressions.Conditional;

namespace SqlTools.SqlBreakdown.Expressions.Literals;

/// <summary>
/// Represents a boolean literal value (TRUE or FALSE) in a SQL expression.
/// </summary>
/// <remarks>
/// BooleanLiteralExpression stores boolean values and generates TRUE or FALSE keywords
/// in SQL. Accessible via <see cref="BooleanExpression.True"/> and
/// <see cref="BooleanExpression.False"/> static properties.
/// </remarks>
/// <example>
/// <code language="csharp">
/// // Explicit creation
/// var trueValue = new BooleanLiteralExpression(true);
/// var falseValue = new BooleanLiteralExpression(false);
///
/// // Via static properties
/// BooleanExpression alwaysTrue = BooleanExpression.True;
/// BooleanExpression alwaysFalse = BooleanExpression.False;
///
/// // In expressions
/// var active = new GenericColumnExpression("IsActive", "Users");
/// var filter = active == BooleanExpression.True;
/// // Generates: IsActive = TRUE
/// </code>
/// </example>
public class BooleanLiteralExpression : BooleanExpression
{
    /// <summary>
    /// Gets the boolean value.
    /// </summary>
    /// <value>True or false.</value>
    public bool Value { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="BooleanLiteralExpression"/> class.
    /// </summary>
    /// <param name="value">The boolean value (true or false).</param>
    /// <remarks>
    /// Example:
    /// <code language="csharp">
    /// var trueValue = new BooleanLiteralExpression(true);
    /// // Or use: BooleanExpression.True or BooleanExpression.False
    /// </code>
    /// </remarks>
    public BooleanLiteralExpression(bool value)
    {
        Value = value;
    }

    public override T Accept<T>(IVisitor<T> visitor)
    {
        return visitor.VisitBooleanLiteralExpression(this);
    }
}

