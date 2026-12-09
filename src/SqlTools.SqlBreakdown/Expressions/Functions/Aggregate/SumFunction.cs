using System.Diagnostics;

namespace SqlTools.SqlBreakdown.Expressions.Functions.Aggregate;

/// <summary>
/// Returns the sum of non-NULL records for expr. You can use the DISTINCT keyword to compute the sum of unique non-null
/// values. If all records inside a group are NULL, the function returns NULL.
/// </summary>
[DebuggerDisplay("SUM({Arguments[0]})")]
public class SumFunction : AggregateFunctionExpression
{
    public override string FunctionName => "SUM";

    /// <summary>
    /// constructor for SumFunction
    /// </summary>
    /// <param name="argument">An expression that evaluates to a numeric data type (INTEGER, FLOAT, DECIMAL, etc.).</param>
    public SumFunction(Expression argument) : base(argument)
    {

    }
}
