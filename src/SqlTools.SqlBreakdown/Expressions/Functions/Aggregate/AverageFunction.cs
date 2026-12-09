namespace SqlTools.SqlBreakdown.Expressions.Functions.Aggregate;

/// <summary>
/// Returns the average of non-NULL records. If all records inside a group are NULL, the function returns NULL.
/// </summary>
public class AverageFunction : AggregateFunctionExpression
{
    public override string FunctionName => "AVG";

    /// <summary>
    /// constructor for Average aggregate function
    /// </summary>
    /// <param name="argument">An expression that evaluates to a numeric data type (INTEGER, FLOAT, DECIMAL, etc.).</param>
    public AverageFunction(Expression argument) : base(argument)
    {

    }
}


