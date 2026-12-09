using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Expressions.Arithmetic;
using SqlTools.SqlBreakdown.Expressions.Conditional;
using SqlTools.SqlBreakdown.Expressions.Conditional.Comparisons;
using SqlTools.SqlBreakdown.Expressions.Conditional.Logical;
using SqlTools.SqlBreakdown.Expressions.Functions;
using SqlTools.SqlBreakdown.Expressions.Functions.Aggregate;
using SqlTools.SqlBreakdown.Expressions.Functions.Conditional;
using SqlTools.SqlBreakdown.Expressions.Literals;

namespace SqlTools.SqlBreakdown.Interfaces.Core;

public interface IVisitor<T>
{
    // Column
    T VisitTableSource(TableSource tableSource);
    T VisitColumnExpression<TSource>(ColumnExpression<TSource> column) where TSource : SelectSource;
    T VisitSelectClauseColumn(SelectClauseColumn selectClauseColumn);

    T VisitParameterExpression(ParameterExpression parameterExpression);

    // Literal
    T VisitNumberLiteralExpression(NumberLiteralExpression numberLiteral);
    T VisitStringLiteralExpression(StringLiteralExpression stringLiteral);
    T VisitDateTimeLiteralExpression(DateTimeLiteralExpression dateTimeLiteral);
    T VisitNullLiteralExpression(NullLiteralExpression nullLiteral);
    T VisitBooleanLiteralExpression(BooleanLiteralExpression booleanLiteral);
    T VisitParameterLiteralExpression(ParameterLiteralExpression parameterLiteral);
    T VisitSymbolLiteralExpression(SymbolLiteralExpression symbolLiteral);

    // Conditional/Boolean
    T VisitComparisonExpression(ComparisonOperatorExpression comparison);
    T VisitAndExpression(AndExpression logical);
    T VisitOrExpression(OrExpression logical);
    T VisitNotExpression(NotExpression logical);
    T VisitInExpression(InExpression inExpression);
    T VisitNotInExpression(NotInExpression inExpression);
    T VisitLikeExpression(LikeExpression likeExpression);
    T VisitNotLikeExpression(NotLikeExpression notLikeExpression);
    T VisitBetweenExpression(BetweenExpression betweenExpression);

    // Function
    T VisitFunctionExpression(FunctionExpression function);
    T VisitAggregateFunctionExpression(AggregateFunctionExpression aggregateFunction);
    T VisitCaseFunctionExpression(CaseExpression caseFunction);

    // Arithmetic
    T VisitArithmeticExpression(ArithmeticExpression arithmeticExpression);

    // RuleEngine
    T VisitInputPropertyExpression(InputPropertyExpression inputPropertyExpression);
}

