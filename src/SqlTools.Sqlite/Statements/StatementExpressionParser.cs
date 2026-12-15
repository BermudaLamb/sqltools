using System.Globalization;
using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Expressions.Literals;
using SqlTools.SqlBreakdown.Interfaces;
using SqlServerStatementExpressionParser = SqlTools.Statements.SqlServer.StatementExpressionParser;

namespace SqlTools.Statements.Sqlite;

/// <summary>
/// SQLite-specific expression parser (#180): reads SQLite's quoted names and its <c>?</c>, <c>?1</c>,
/// <c>:name</c>, <c>@name</c> and <c>$name</c> parameters.
/// </summary>
public class StatementExpressionParser : SqlServerStatementExpressionParser
{
    /// <summary>
    /// Creates a SQLite-specific statement reader for tokenizing SQL.
    /// </summary>
    /// <param name="sqlStatement">The SQL statement to tokenize.</param>
    /// <returns>A SQLite StatementReader instance.</returns>
    protected override IStatementReader CreateStatementReader(string sqlStatement) => new StatementReader(sqlStatement);

    /// <summary>
    /// Parses a factor, reading a parameter as a parameter literal, as written.
    /// </summary>
    /// <param name="reader">The SQL statement reader positioned at the start of the factor.</param>
    /// <returns>An <see cref="Expression"/> representing the parsed factor.</returns>
    protected override Expression GrabFactor(IStatementReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        if (reader.TokenType != TokenType.Parameter) return base.GrabFactor(reader);

        var parameter = new ParameterLiteralExpression(reader.TokenValue);
        reader.Read();
        return parameter;
    }

    /// <summary>
    /// Gets a column's ID from its token: the number it starts with, or one made from its name.
    /// </summary>
    /// <param name="columnToken">The column token string.</param>
    /// <returns>The column ID.</returns>
    protected override int GetColumnIdFromToken(string columnToken)
    {
        ArgumentNullException.ThrowIfNull(columnToken);
        var number = columnToken.Split('_')[0];
        return int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            ? id
            : StringComparer.OrdinalIgnoreCase.GetHashCode(columnToken) & int.MaxValue;
    }

    /// <summary>
    /// Gets the column's name for an ID that isn't known: as written, since SQLite keeps a name's case.
    /// </summary>
    /// <param name="columnToken">The column token string.</param>
    /// <returns>The column name.</returns>
    protected override string GetDefaultColumnName(string columnToken) => columnToken;
}
