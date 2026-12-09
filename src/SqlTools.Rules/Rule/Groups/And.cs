using SqlTools.Rules.Rule.Expression;

namespace SqlTools.Rules.Rule.Groups;

/// <summary>
/// Represents a rule group where all rules must evaluate to true (logical AND).
/// </summary>
public class And : Base
{
    /// <summary>
    /// Merges two BoolExpr expressions using logical AND.
    /// </summary>
    /// <param name="left">The left BoolExpr expression.</param>
    /// <param name="right">The right BoolExpr expression.</param>
    /// <returns>An AND expression combining both expressions.</returns>
    protected override BoolExpr Merge(BoolExpr left, BoolExpr right) => new Expression.And(left, right);

    /// <summary>
    /// Initializes a new instance of the <see cref="And"/> class.
    /// </summary>
    /// <param name="rules">The collection of rules to include in this AND group.</param>
    public And(IEnumerable<IRule> rules) : base(rules) { }
}
