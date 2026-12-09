using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Interfaces;

namespace SqlTools.SqlBreakdown.Classes;

/// <summary>
/// Defines the contract for SQL clauses that can be parsed into Expression objects.
/// </summary>
public interface ISqlExpressionClause : ISqlClause
{
    /// <summary>
    /// Parses the clause into one or more Expression objects.
    /// </summary>
    /// <param name="parser">The statement expression parser to use for parsing.</param>
    /// <returns>An enumerable collection of parsed Expression objects.</returns>
    IEnumerable<Expression> GetExpressions(IStatementExpressionParser parser);
}

