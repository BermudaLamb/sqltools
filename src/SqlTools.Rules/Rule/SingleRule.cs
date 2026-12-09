using SqlTools.Rules.Rule.Expression;

namespace SqlTools.Rules.Rule;

/// <summary>
/// Represents a single rule with a name and a BoolExpr expression.
/// </summary>
public class SingleRule : IRule
{
    /// <summary>
    /// Gets the name of the rule.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the BoolExpr expression that defines the rule logic.
    /// </summary>
    public BoolExpr Expression { get; }

    /// <summary>
    /// Gets the property of the input that is used in the <see cref="Expression"/>.
    /// Returns null if the Expression does not use a property from the input.
    /// </summary>
    public Property? Property
    {
        get
        {
            return Expression switch
            {
                Comparison { Left: Property property } => property,
                Any any => any.CollectionProperty,
                _ => null
            };
        }
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SingleRule"/> class.
    /// </summary>
    /// <param name="name">The name of the rule.</param>
    /// <param name="expression">The BoolExpr expression that defines the rule logic.</param>
    public SingleRule(string name, BoolExpr expression)
    {
        Name = name;
        Expression = expression;
    }
}
