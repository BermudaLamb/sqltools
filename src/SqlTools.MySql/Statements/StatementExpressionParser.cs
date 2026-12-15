using System.Globalization;
using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Expressions.Literals;
using SqlTools.SqlBreakdown.Interfaces;
using SqlServerStatementExpressionParser = SqlTools.Statements.SqlServer.StatementExpressionParser;

namespace SqlTools.Statements.MySql;

/// <summary>
/// MySQL-specific expression parser (#178): it reads with the MySQL <see cref="StatementReader"/>, so backtick
/// names are columns and <c>?</c> and <c>@name</c> are parameters. MySQL keeps a name's case, so a column's
/// default name is the name as written.
/// </summary>
public class StatementExpressionParser : SqlServerStatementExpressionParser
{
    /// <summary>
    /// Creates the MySQL statement reader.
    /// </summary>
    /// <param name="sqlStatement">The SQL statement to tokenize.</param>
    /// <returns>A MySQL StatementReader instance.</returns>
    protected override IStatementReader CreateStatementReader(string sqlStatement) => new StatementReader(sqlStatement);

    /// <summary>
    /// Parses a factor, reading a parameter (<c>?</c> or <c>@name</c>) as a parameter literal.
    /// </summary>
    /// <param name="reader">The SQL statement reader positioned at the start of the factor.</param>
    /// <returns>An <see cref="Expression"/> representing the parsed factor.</returns>
    protected override Expression GrabFactor(IStatementReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        if (reader.TokenType is not TokenType.Parameter)
        {
            return base.GrabFactor(reader);
        }

        var parameter = new ParameterLiteralExpression(reader.TokenValue);
        reader.Read();
        return parameter;
    }

    /// <summary>
    /// The column ID a token starts with (<c>12_revenue</c> gives 12), or, for a name such as <c>`order id`</c>,
    /// a number made from the name.
    /// </summary>
    /// <param name="columnToken">The column token string.</param>
    /// <returns>The column ID.</returns>
    protected override int GetColumnIdFromToken(string columnToken)
    {
        ArgumentNullException.ThrowIfNull(columnToken);
        var digits = new string(columnToken.TakeWhile(char.IsDigit).ToArray());
        return digits.Length > 0
            ? int.Parse(digits, CultureInfo.InvariantCulture)
            : StringComparer.Ordinal.GetHashCode(columnToken) & int.MaxValue;
    }

    /// <summary>
    /// The column's name as written: MySQL column names keep their case.
    /// </summary>
    /// <param name="columnToken">The column token string.</param>
    /// <returns>The column name.</returns>
    protected override string GetDefaultColumnName(string columnToken)
    {
        ArgumentNullException.ThrowIfNull(columnToken);
        return columnToken;
    }
}
