namespace SqlTools.Rules.Rule.Expression;

/// <summary>
/// Represents an object that can be visited by a rule visitor implementing the visitor pattern.
/// </summary>
public interface IVisitable
{
    /// <summary>
    /// Accepts a visitor and allows it to process this visitable object.
    /// </summary>
    /// <typeparam name="T">The return type of the visitor.</typeparam>
    /// <param name="visitor">The visitor to accept.</param>
    /// <returns>The result of the visitor's processing.</returns>
    T Accept<T>(IVisitor<T> visitor);
}
