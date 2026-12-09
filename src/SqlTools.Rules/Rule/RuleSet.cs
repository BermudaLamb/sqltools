using SqlTools.Rules.Rule.Expression;
using SqlTools.Rules.Rule.Groups;

namespace SqlTools.Rules.Rule;

/// <summary>
/// Represents a complete set of rules with a unique identifier and a root rule group.
/// </summary>
public class RuleSet : IGroup
{
    /// <summary>
    /// Gets the unique identifier for this rule set.
    /// </summary>
    public Guid RuleSetId { get; }

    /// <summary>
    /// Gets the root rule group containing all rules in this set.
    /// </summary>
    public IGroup RootRuleGroup { get; }

    /// <summary>
    /// Gets the merged BoolExpr expression from the root rule group.
    /// </summary>
    public BoolExpr Expression => RootRuleGroup.Expression;

    /// <summary>
    /// Gets the collection of rules from the root rule group.
    /// </summary>
    public IReadOnlyCollection<IRule> Rules => RootRuleGroup.Rules;

    /// <summary>
    /// Initializes a new instance of the <see cref="RuleSet"/> class.
    /// </summary>
    /// <param name="rootRuleGroup">The root rule group containing all rules.</param>
    /// <param name="ruleSetId">The unique identifier for this rule set.</param>
    public RuleSet(IGroup rootRuleGroup, Guid ruleSetId)
    {
        RootRuleGroup = rootRuleGroup;
        RuleSetId = ruleSetId;
    }

    /// <summary>
    /// Gets all single rules from the rule set, recursively traversing all rule groups.
    /// </summary>
    /// <returns>An enumerable of all single rules in the rule set.</returns>
    public IEnumerable<SingleRule> GetAllSingleRules() => GetAllSingleRules(RootRuleGroup);

    /// <summary>
    /// Recursively gets all single rules from a rule group and its nested groups.
    /// </summary>
    /// <param name="group">The rule group to traverse.</param>
    /// <returns>An enumerable of all single rules found in the group.</returns>
    private static List<SingleRule> GetAllSingleRules(IGroup group)
    {
        var rules = new List<SingleRule>();
        foreach (var rule in group.Rules)
        {
            switch (rule)
            {
                case Base childGroup:
                    rules.AddRange(GetAllSingleRules(childGroup));
                    break;
                case SingleRule single:
                    rules.Add(single);
                    break;
            }
        }

        return rules;
    }
}
