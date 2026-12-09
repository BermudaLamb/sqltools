using SqlTools.Rules.Rule.Expression;

namespace SqlTools.Rules.Rule.Groups;

/// <summary>
/// Base class for rule groups that provides common functionality for grouping and merging rules.
/// </summary>
public abstract class Base : IGroup
{
    /// <summary>
    /// The internal list of rules in this group.
    /// </summary>
    protected readonly List<IRule> RuleList;

    /// <summary>
    /// Gets the collection of rules in this group.
    /// </summary>
    public IReadOnlyCollection<IRule> Rules => RuleList;

    /// <summary>
    /// Gets the merged BoolExpr expression for all rules in this group.
    /// </summary>
    public BoolExpr Expression => GetExpressions().Aggregate(Merge);

    /// <summary>
    /// Gets the expressions from all rules in this group.
    /// </summary>
    /// <returns>An enumerable of BoolExpr rule expressions.</returns>
    protected virtual IEnumerable<BoolExpr> GetExpressions() => RuleList.Select(r => r.Expression);

    /// <summary>
    /// Merges two BoolExpr expressions according to the group's logic.
    /// </summary>
    /// <param name="left">The left BoolExpr expression.</param>
    /// <param name="right">The right BoolExpr expression.</param>
    /// <returns>The merged BoolExpr expression.</returns>
    protected abstract BoolExpr Merge(BoolExpr left, BoolExpr right);

    /// <summary>
    /// Initializes a new instance of the <see cref="Base"/> class.
    /// </summary>
    /// <param name="rules">The collection of rules to include in this group.</param>
    protected Base(IEnumerable<IRule> rules)
    {
        RuleList = rules.ToList();
    }
}
