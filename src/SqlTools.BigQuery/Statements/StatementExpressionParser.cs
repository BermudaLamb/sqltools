using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Expressions.Literals;
using SqlTools.SqlBreakdown.Interfaces;
using SqlServerStatementExpressionParser = SqlTools.Statements.SqlServer.StatementExpressionParser;

namespace SqlTools.Statements.BigQuery;

/// <summary>
/// Parses GoogleSQL expressions (#181), with names in backticks as columns, and <c>@name</c> and <c>?</c> as parameters.
/// </summary>
public class StatementExpressionParser : SqlServerStatementExpressionParser
{
    /// <summary>
    /// Creates the reader for GoogleSQL.
    /// </summary>
    /// <param name="sqlStatement">The expression to read.</param>
    /// <returns>A BigQuery StatementReader instance.</returns>
    protected override IStatementReader CreateStatementReader(string sqlStatement) => new StatementReader(sqlStatement);

    /// <summary>
    /// Parses a factor; a parameter is a literal, named as written.
    /// </summary>
    /// <param name="reader">The reader, at the start of the factor.</param>
    /// <returns>The parsed factor.</returns>
    protected override Expression GrabFactor(IStatementReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var name = reader.TokenType == TokenType.Parameter ? reader.TokenValue : null;
        if (name is null) return base.GrabFactor(reader);

        reader.Read();
        return new ParameterLiteralExpression(name);
    }

    /// <summary>
    /// Gets a column's ID: the number its name starts with, as in <c>12_revenue</c>, or one made from its name.
    /// </summary>
    /// <param name="columnToken">The column's name.</param>
    /// <returns>The column ID.</returns>
    protected override int GetColumnIdFromToken(string columnToken)
    {
        ArgumentNullException.ThrowIfNull(columnToken);
        return int.TryParse(columnToken.Split('_', 2)[0], out var id)
            ? id
            : columnToken.GetHashCode(StringComparison.OrdinalIgnoreCase) & int.MaxValue;
    }

    /// <summary>
    /// Gets the name of a column, as written.
    /// </summary>
    /// <param name="columnToken">The column's name.</param>
    /// <returns>The same name.</returns>
    protected override string GetDefaultColumnName(string columnToken) => columnToken;
}
