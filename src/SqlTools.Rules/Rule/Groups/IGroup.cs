namespace SqlTools.Rules.Rule.Groups;

/// <summary>
/// Represents a group of rules that can be evaluated together.
/// </summary>
public interface IGroup : IRule
{
    /// <summary>
    /// Gets the collection of rules in this group.
    /// </summary>
    IReadOnlyCollection<IRule> Rules { get; }
}
