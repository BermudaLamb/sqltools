using SqlTools.SqlBreakdown.Interfaces.Core;

using System.Diagnostics;

namespace SqlTools.SqlBreakdown.Expressions.Arithmetic;

/// <summary>
/// Base class for binary arithmetic operations on SQL expressions. Represents operations
/// that combine two expressions using an arithmetic operator (+, -, *, /).
/// </summary>
/// <remarks>
/// Arithmetic expressions are automatically created when using arithmetic operators on
/// <see cref="Expression"/> instances. The generated SQL maintains operator precedence
/// through the visitor pattern implementation.
/// </remarks>
/// <example>
/// <code language="csharp">
/// var price = new GenericColumnExpression("Price", "Products");
/// var quantity = new GenericColumnExpression("Quantity", "Orders");
/// var taxRate = Expression.FromObject(0.08m);
///
/// // Creates MultiplicationExpression and AdditionExpression
/// var total = (price * quantity) * (1.0m + taxRate);
/// // Generates: (Price * Quantity) * (1.0 + 0.08)
/// </code>
/// </example>
[DebuggerDisplay("{ExpressionA,nq} {ArithmeticOperator,nq} {ExpressionB,nq}")]
public abstract class ArithmeticExpression : Expression
{
    /// <summary>
    /// Gets the left-hand expression in the arithmetic operation.
    /// </summary>
    public Expression ExpressionA { get; }

    /// <summary>
    /// Gets the right-hand expression in the arithmetic operation.
    /// </summary>
    public Expression ExpressionB { get; }

    /// <summary>
    /// Gets the arithmetic operator symbol (+, -, *, /).
    /// </summary>
    public abstract string ArithmeticOperator { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ArithmeticExpression"/> class.
    /// </summary>
    /// <param name="a">The left-hand expression.</param>
    /// <param name="b">The right-hand expression.</param>
    /// <remarks>
    /// Arithmetic expressions are typically created using operators:
    /// <code language="csharp">
    /// var price = new GenericColumnExpression("Price", "Products");
    /// var total = price * 1.1m; // Creates MultiplicationExpression
    /// </code>
    /// </remarks>
    protected ArithmeticExpression(Expression a, Expression b)
    {
        ExpressionA = a;
        ExpressionB = b;
    }

    public override T Accept<T>(IVisitor<T> visitor)
    {
        return visitor.VisitArithmeticExpression(this);
    }
}

/// <summary>
/// Represents an addition operation between two numeric expressions.
/// </summary>
/// <remarks>
/// Automatically created when using the + operator on expressions.
/// Generates SQL addition operation (a + b).
/// </remarks>
public class AdditionExpression : ArithmeticExpression
{
    public override string ArithmeticOperator => "+";

    public AdditionExpression(Expression a, Expression b) : base(a, b)
    {

    }
}

/// <summary>
/// Represents a subtraction operation between two numeric expressions.
/// </summary>
/// <remarks>
/// Automatically created when using the - operator on expressions.
/// Generates SQL subtraction operation (a - b).
/// </remarks>
public class SubtractionExpression : ArithmeticExpression
{
    public override string ArithmeticOperator => "-";

    public SubtractionExpression(Expression a, Expression b) : base(a, b)
    {

    }
}

/// <summary>
/// Represents a multiplication operation between two numeric expressions.
/// </summary>
/// <remarks>
/// Automatically created when using the * operator on expressions.
/// Generates SQL multiplication operation (a * b).
/// </remarks>
public class MultiplicationExpression : ArithmeticExpression
{
    public override string ArithmeticOperator => "*";

    public MultiplicationExpression(Expression a, Expression b) : base(a, b)
    {

    }
}

/// <summary>
/// Represents a division operation between two numeric expressions.
/// </summary>
/// <remarks>
/// Automatically created when using the / operator on expressions.
/// Generates SQL division operation (a / b).
/// </remarks>
public class DivisionExpression : ArithmeticExpression
{
    public override string ArithmeticOperator => "/";

    public DivisionExpression(Expression a, Expression b) : base(a, b)
    {

    }
}

