namespace SqlTools.Rules.Rule.Expression;

/// <summary>
/// Represents a collection property access in a rule expression.
/// </summary>
public class CollectionProperty : Property
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CollectionProperty"/> class.
    /// </summary>
    /// <param name="expression">The containing expression.</param>
    /// <param name="propertyName">The name of the collection property.</param>
    public CollectionProperty(Expression? expression, string propertyName) : base(expression, propertyName)
    {

    }

    /// <inheritdoc/>
    public override T Accept<T>(IVisitor<T> visitor) => visitor.VisitCollectionProperty(this);

    /// <summary>
    /// Creates an ANY expression that checks if any element in the collection satisfies a condition.
    /// </summary>
    /// <param name="func">A function that defines the condition to check for each element.</param>
    /// <returns>An ANY expression.</returns>
    public Any Any(Func<Parameter, BoolExpr> func)
    {
        var parameter = new Parameter("p");
        var BoolExpr = func(parameter);
        return new Any(this, BoolExpr, parameter);
    }
}
