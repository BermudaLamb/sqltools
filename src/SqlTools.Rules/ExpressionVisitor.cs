using System.Globalization;
using SqlTools.Rules.Rule.Expression;

namespace SqlTools.Rules;

public interface IVisitor<out T>
{
    T VisitParameter(Parameter parameter);
    T VisitProperty(Property property);
    T VisitCollectionProperty(CollectionProperty collectionProperty);

    T VisitAny(Any Any);

    T VisitLiteral(Literal literalRule);

    T VisitEquals(Equal Equal);
    T VisitNotEquals(NotEqual notEqual);
    T VisitGreaterThan(GreaterThan GreaterThan);

    T VisitAnd(And And);
    T VisitOr(Or Or);
    T VisitWith(With With);
}

public abstract class Visitor : IVisitor<Expression>
{
    public virtual Expression Visit(IVisitable expression) => expression.Accept(this);

    public virtual Expression VisitParameter(Parameter parameter) => parameter;

    public virtual Expression VisitProperty(Property property) => property;

    public virtual Expression VisitCollectionProperty(CollectionProperty collectionProperty) => collectionProperty;

    public virtual Expression VisitAny(Any Any) => new Any(
        (CollectionProperty)Visit(Any.CollectionProperty),
        (BoolExpr)Visit(Any.BoolExpr),
        (Parameter)Visit(Any.PredicateParameter));

    public virtual Expression VisitLiteral(Literal literalRule) => literalRule;

    public virtual Expression VisitEquals(Equal Equal) => Validate(Equal);

    public virtual Expression VisitNotEquals(NotEqual notEqual) => Validate(notEqual);

    public virtual Expression VisitGreaterThan(GreaterThan GreaterThan) => Validate(GreaterThan);

    public virtual Expression VisitAnd(And And) =>
        new And((BoolExpr)Visit(And.Left), (BoolExpr)Visit(And.Right));

    public virtual Expression VisitOr(Or Or) =>
        new Or((BoolExpr)Visit(Or.Left), (BoolExpr)Visit(Or.Right));

    public virtual Expression VisitWith(With With) =>
        new With((BoolExpr)Visit(With.Left), (BoolExpr)Visit(With.Right));

    protected virtual Expression Validate(Comparison comparison)
    {
        return comparison.Update(Visit(comparison.Left), Visit(comparison.Right));
    }
}

public class LocalVisitor : IVisitor<string>
{
    public virtual string Visit(IVisitable expression) => expression.Accept(this);

    public virtual string VisitLiteral(Literal literalRule) => literalRule switch
    {
        NumberLiteral number => number.Value.ToString(CultureInfo.InvariantCulture),
        StringLiteral stringRule => $"\"{stringRule.Value}\"",
        not null => literalRule.Value.ToString() ?? string.Empty,
        _ => string.Empty
    };

    public virtual string VisitEquals(Equal Equal)
    {
        return $"{Equal.Left.Accept(this)} == {Equal.Right.Accept(this)}";
    }

    public virtual string VisitNotEquals(NotEqual notEqual)
    {
        return $"{notEqual.Left.Accept(this)} != {notEqual.Right.Accept(this)}";
    }

    public virtual string VisitGreaterThan(GreaterThan GreaterThan)
    {
        return $"{GreaterThan.Left.Accept(this)} > {GreaterThan.Right.Accept(this)}";
    }

    public virtual string VisitAnd(And And)
    {
        return $"{And.Left.Accept(this)} && {And.Right.Accept(this)}";
    }

    public virtual string VisitOr(Or Or)
    {
        return $"{Or.Left.Accept(this)} || {Or.Right.Accept(this)}";
    }

    public virtual string VisitWith(With With)
    {
        // just converting it to an AND expression for now
        var and = new And(With.Left, With.Right);
        return and.Accept(this);
    }

    public virtual string VisitParameter(Parameter parameter) => $"{parameter.ParameterName}";

    public virtual string VisitProperty(Property property)
    {
        return property.Expression is null
            ? $"{property.PropertyName}"
            : $"{property.Expression.Accept(this)}.{property.PropertyName}";
    }

    public virtual string VisitCollectionProperty(CollectionProperty collectionProperty) => VisitProperty(collectionProperty);

    public virtual string VisitAny(Any Any)
    {
        return $"{Any.CollectionProperty.Accept(this)}.Any({Any.PredicateParameter.Accept(this)} => {Any.BoolExpr.Accept(this)})";
    }
}
