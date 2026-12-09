using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Expressions.Literals;
using SqlTools.SqlBreakdown.Interfaces.Core;

namespace SqlTools.SqlBreakdown.Classes;

public class SelectClauseColumn : IVisitable
{
    public string? Alias { get; }
    public Expression Expression { get; }

    public SelectClauseColumn(Expression expression, string alias)
    {
        Expression = expression;
        Alias = string.IsNullOrWhiteSpace(alias) ? null : alias;
    }

    public T Accept<T>(IVisitor<T> visitor)
    {
        return visitor.VisitSelectClauseColumn(this);
    }

    public static SelectClauseColumn Null(string alias) => new(new NullLiteralExpression(), alias);
    public static SelectClauseColumn Number(decimal number, string alias) => new(new NumberLiteralExpression(number), alias);
    public static SelectClauseColumn String(string value, string alias) => new(new StringLiteralExpression(value), alias);
    public static SelectClauseColumn DateTime(DateTime dateTime, string alias) => new(new DateTimeLiteralExpression(dateTime), alias);

    public static SelectClauseColumn TableColumn(int columnId, string columnName, RegisteredTableSource tableSource, string alias) =>
        new(new RegisteredTableColumnExpression(columnId, columnName, tableSource), alias);

    public static SelectClauseColumn TableColumn(RegisteredTableColumnExpression column, string alias) => new(column, alias);

}

