using SqlTools.Rules.Rule.Expression;

namespace SqlTools.Rules.Rule.Groups;

/// <summary>
/// Represents a rule group where at least one rule must evaluate to true (logical OR).
/// </summary>
public class Or : Base
{
    /// <summary>
    /// Merges two BoolExpr expressions using logical OR.
    /// </summary>
    /// <param name="left">The left BoolExpr expression.</param>
    /// <param name="right">The right BoolExpr expression.</param>
    /// <returns>An OR expression combining both expressions.</returns>
    protected override BoolExpr Merge(BoolExpr left, BoolExpr right) => new Expression.Or(left, right);

    /// <summary>
    /// Initializes a new instance of the <see cref="Or"/> class.
    /// </summary>
    /// <param name="rules">The collection of rules to include in this OR group.</param>
    public Or(IEnumerable<IRule> rules) : base(rules) { }
}
