using SqlTools.SqlBreakdown.Interfaces.Core;

namespace SqlTools.SqlBreakdown.Expressions.Functions.DateTime;

public class DateAddFunction : FunctionExpression
{
    public Expression DateExpression { get; }
    public string DatePart { get; }
    public Expression Value { get; }

    public override string FunctionName => "DATEADD";

    /// <summary>
    /// Constructor for <see cref="DateAddFunction"/>
    /// </summary>
    /// <param name="dateExpression">the date, time, or timestamp to which you want to add.</param>
    /// <param name="datePart">units of time that you want to add</param>
    /// <param name="value">Number of units of time that you want to add. For example, if you want to add 2 days, this will be 2.</param>
    public DateAddFunction(Expression dateExpression, string datePart, Expression value) : base(datePart, value, dateExpression)
    {
        DateExpression = dateExpression;
        DatePart = datePart;
        Value = value;
    }

    public override T Accept<T>(IVisitor<T> visitor)
    {
        return visitor.VisitFunctionExpression(this);
    }
}


