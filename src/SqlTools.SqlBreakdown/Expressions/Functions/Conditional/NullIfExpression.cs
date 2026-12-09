using SqlTools.SqlBreakdown.Interfaces.Core;

namespace SqlTools.SqlBreakdown.Expressions.Functions.Conditional;

public class NullIfExpression : ConditionalFunctionExpression
{
    public Expression A { get; }
    public override string FunctionName => "NULLIF";

    public NullIfExpression(Expression a) : base(a)
    {
        A = a;
    }

    public override T Accept<T>(IVisitor<T> visitor)
    {
        return visitor.VisitFunctionExpression(this);
    }
}

