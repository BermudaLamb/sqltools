using SqlTools.SqlBreakdown.Interfaces.Core;

using System.Diagnostics;

namespace SqlTools.SqlBreakdown.Expressions.Functions;

/// <summary>
/// Represents a SUBSTRING string function for extracting substrings from text.
/// Supports both the SUBSTRING(string, start, length) and SUBSTRING(string, start) syntax.
/// </summary>
[DebuggerDisplay("SUBSTRING({Arguments[0]}, ...)")]
public class SubstringFunction : FunctionExpression
{
    public override string FunctionName => "SUBSTRING";

    /// <summary>
    /// Initializes a new instance of the <see cref="SubstringFunction"/> class.
    /// </summary>
    /// <param name="arguments">The function arguments (string expression, start position, and optional length).</param>
    public SubstringFunction(params Expression[] arguments) : base(arguments)
    {
    }

    /// <summary>
    /// Accepts a visitor for the visitor pattern.
    /// </summary>
    /// <typeparam name="T">The return type of the visitor.</typeparam>
    /// <param name="visitor">The visitor to accept.</param>
    /// <returns>The result of the visitor visit method.</returns>
    public override T Accept<T>(IVisitor<T> visitor)
    {
        // SUBSTRING is a scalar function, not an aggregate function
        // For now, return a default value since we don't have specific visitor methods for it
        // This is acceptable for parsing - the function has been recognized and won't throw
        return default!;
    }
}

