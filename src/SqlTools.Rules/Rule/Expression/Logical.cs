namespace SqlTools.Rules.Rule.Expression;

/// <summary>
/// Represents a logical operation on two BoolExpr input expressions (e.g., AND, OR).
/// </summary>
public abstract class Logical : BoolExpr
{
    /// <summary>
    /// Gets the left operand of the logical expression.
    /// </summary>
    public BoolExpr Left { get; }

    /// <summary>
    /// Gets the right operand of the logical expression.
    /// </summary>
    public BoolExpr Right { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="Logical"/> class.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    protected Logical(BoolExpr left, BoolExpr right)
    {
        Left = left;
        Right = right;
    }
}
