using SqlTools.SqlBreakdown.Interfaces.Core;

namespace SqlTools.SqlBreakdown.Expressions.Functions.DateTime;

public class DatePartFunction : FunctionExpression
{
    public Expression DateExpression { get; }
    public string DatePart { get; }

    public override string FunctionName => "DATE_PART";

    public DatePartFunction(Expression dateExpression, string datePart) : base(datePart, dateExpression)
    {
        DateExpression = dateExpression;
        DatePart = datePart;
    }

    public override T Accept<T>(IVisitor<T> visitor)
    {
        return visitor.VisitFunctionExpression(this);
    }
}


