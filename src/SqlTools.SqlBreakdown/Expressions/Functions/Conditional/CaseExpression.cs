using SqlTools.SqlBreakdown.Interfaces.Core;

using SqlTools.SqlBreakdown.Expressions.Conditional;

namespace SqlTools.SqlBreakdown.Expressions.Functions.Conditional;

/// <summary>
/// <para>
/// Works like a cascading “if-then-else” statement. In the more general form, a series of conditions are evaluated in sequence. When a condition evaluates to TRUE, the evaluation stops and the associated result (after THEN) is returned. If none of the conditions evaluate to TRUE, then the result after the optional ELSE is returned, if present; otherwise NULL is returned.
/// </para>
/// </summary>
public class CaseExpression : ConditionalFunctionExpression
{
    private readonly List<(BooleanExpression condition, Expression result)> _conditionResultPairs;

    public IReadOnlyList<(BooleanExpression condition, Expression result)> ConditionResultPairs => _conditionResultPairs;

    public Expression? ElseResultExpression { get; }

    public override string FunctionName => "CASE";

    /// <summary>
    /// Constructor for <see cref="CaseExpression"/> with only one condition
    /// </summary>
    /// <param name="condition1">Condition if true then <paramref name="result1"/> is returned</param>
    /// <param name="result1">Result returned if <paramref name="condition1"/> is met. The result should be an expression that evaluates to a single value.</param>
    /// <param name="elseResultExpression">Result returned if no conditions are met. If null, and no matches are found, then the result is NULL.</param>
    public CaseExpression(BooleanExpression condition1, Expression result1, Expression? elseResultExpression = null)
        : this(new[] { (condition1, result1) }, elseResultExpression)
    {

    }

    public CaseExpression(
        BooleanExpression condition1, Expression result1,
        BooleanExpression condition2, Expression result2,
        Expression? elseResultExpression = null
    ) : this(new[] { (condition1, result1), (condition2, result2) }, elseResultExpression)
    {

    }

    public CaseExpression(
        BooleanExpression condition1, Expression result1,
        BooleanExpression condition2, Expression result2,
        BooleanExpression condition3, Expression result3,
        Expression? elseResultExpression = null
    ) : this(new[] { (condition1, result1), (condition2, result2), (condition3, result3) }, elseResultExpression)
    {

    }

    private CaseExpression(IEnumerable<(BooleanExpression condition, Expression result)> pairs, Expression? elseResultExpression = null)
    {
        _conditionResultPairs = pairs.ToList();

        ElseResultExpression = elseResultExpression;
    }

    public void AddConditionResultPair(BooleanExpression condition, Expression result)
    {
        _conditionResultPairs.Add((condition, result));
    }

    public override T Accept<T>(IVisitor<T> visitor)
    {
        return visitor.VisitCaseFunctionExpression(this);
    }
}
