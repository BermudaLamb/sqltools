using System.Diagnostics;

namespace SqlTools.SqlBreakdown.Expressions.Functions.Aggregate;

/// <summary>
/// Represents a COUNT aggregate function that counts rows or non-NULL values.
/// COUNT(*) counts all rows, while COUNT(column) counts non-NULL values in the column.
/// </summary>
[DebuggerDisplay("COUNT({Arguments[0]})")]
public class CountFunction : AggregateFunctionExpression
{
    public override string FunctionName => "COUNT";

    /// <summary>
    /// Initializes a new instance of the <see cref="CountFunction"/> class.
    /// </summary>
    /// <param name="argument">The expression to count (column or * for all rows).</param>
    public CountFunction(Expression argument) : base(argument)
    {
    }

    /// <summary>
    /// Gets the expression being counted.
    /// </summary>
    public Expression Expression => Arguments[0];
}


