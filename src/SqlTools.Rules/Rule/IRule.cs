using SqlTools.Rules.Rule.Expression;

namespace SqlTools.Rules.Rule;

/// <summary>
/// Represents a rule that contains a BoolExpr expression for evaluation.
/// </summary>
public interface IRule
{
    /// <summary>
    /// Gets the BoolExpr expression that defines the rule logic.
    /// </summary>
    public BoolExpr Expression { get; }
}
