using System.Diagnostics;

namespace SqlTools.Rules.Rule.Expression;

/// <summary>
/// Represents a parameter in a rule expression.
/// </summary>
[DebuggerDisplay("{ParameterName}")]
public class Parameter : Expression
{
    /// <summary>
    /// Gets the name of the parameter.
    /// </summary>
    public string ParameterName { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="Parameter"/> class.
    /// </summary>
    /// <param name="parameterName">The name of the parameter.</param>
    public Parameter(string parameterName) => ParameterName = parameterName;

    /// <inheritdoc/>
    public override T Accept<T>(IVisitor<T> visitor) => visitor.VisitParameter(this);

    /// <summary>
    /// Creates a property expression for accessing a property on this parameter.
    /// </summary>
    /// <param name="propertyName">The name of the property.</param>
    /// <returns>A property expression.</returns>
    public Property Property(string propertyName) => new(this, propertyName);

    /// <summary>
    /// Creates a collection property expression for accessing a collection property on this parameter.
    /// </summary>
    /// <param name="collectionPropertyName">The name of the collection property.</param>
    /// <returns>A collection property expression.</returns>
    public CollectionProperty CollectionProperty(string collectionPropertyName) => new(this, collectionPropertyName);
}
