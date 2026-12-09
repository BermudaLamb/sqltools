namespace SqlTools.SqlBreakdown.Expressions.Functions.Conditional;

/// <summary>
/// Conditional expression functions return values based on logical operations using each expression passed to the function.
/// </summary>
public abstract class ConditionalFunctionExpression : FunctionExpression
{
    protected ConditionalFunctionExpression(params Expression[] arguments) : base(arguments)
    {

    }
}

