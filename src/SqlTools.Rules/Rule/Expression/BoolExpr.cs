namespace SqlTools.Rules.Rule.Expression;

/// <summary>
/// Represents an expression that evaluates to a BoolExpr value (true/false).
/// </summary>
public abstract class BoolExpr : Expression
{
    /// <summary>
    /// Creates a logical AND expression combining two BoolExpr expressions.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <returns>An AND expression combining both operands.</returns>
    public static BoolExpr operator &(BoolExpr left, BoolExpr right) => new And(left, right);

    /// <summary>
    /// Creates a logical OR expression combining two BoolExpr expressions.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <returns>An OR expression combining both operands.</returns>
    public static BoolExpr operator |(BoolExpr left, BoolExpr right) => new Or(left, right);
}
