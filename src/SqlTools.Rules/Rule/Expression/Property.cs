using System.Diagnostics;

namespace SqlTools.Rules.Rule.Expression;

/// <summary>
/// Represents a property access in a rule expression.
/// </summary>
[DebuggerDisplay("\\{{Expression,nq}.{PropertyName,nq}\\}")]
public class Property : Expression
{
    /// <summary>
    /// Gets the containing object of the field or property.
    /// </summary>
    public Expression? Expression { get; }

    /// <summary>
    /// Gets the name of the property.
    /// </summary>
    public string PropertyName { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="Property"/> class with no containing expression.
    /// </summary>
    /// <param name="propertyName">The name of the property.</param>
    public Property(string propertyName) : this((Expression?)null, propertyName)
    {

    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Property"/> class with a parameter name.
    /// </summary>
    /// <param name="parameterName">The name of the parameter.</param>
    /// <param name="propertyName">The name of the property.</param>
    public Property(string parameterName, string propertyName) : this(new Parameter(parameterName), propertyName)
    {

    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Property"/> class.
    /// </summary>
    /// <param name="expression">The containing expression.</param>
    /// <param name="propertyName">The name of the property.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="propertyName"/> is null.</exception>
    public Property(Expression? expression, string propertyName)
    {
        Expression = expression;
        // maybe do some regex validation for args to ensure it's not a bogus name (no whitespace, no punctuation marks, etc)
        PropertyName = propertyName ?? throw new ArgumentNullException(nameof(propertyName));
    }

    /// <inheritdoc/>
    public override T Accept<T>(IVisitor<T> visitor) => visitor.VisitProperty(this);
}
