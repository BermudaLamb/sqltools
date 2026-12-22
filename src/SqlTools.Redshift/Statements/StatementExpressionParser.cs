using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Interfaces;
using PostgreSqlStatementExpressionParser = SqlTools.Statements.PostgreSql.StatementExpressionParser;

namespace SqlTools.Statements.Redshift;

/// <summary>
/// Parses Redshift expressions (#182). It's PostgreSQL's parser, reading with Redshift's <see cref="StatementReader"/>,
/// with what Redshift adds: <c>APPROXIMATE COUNT(DISTINCT ...)</c> is read as the count, and the
/// <c>WITHIN GROUP (ORDER BY ...)</c> of <c>LISTAGG</c> or <c>PERCENTILE_CONT</c> is passed over, as an expression has
/// no place for either.
/// </summary>
public class StatementExpressionParser : PostgreSqlStatementExpressionParser
{
    /// <summary>
    /// Creates the reader for Redshift.
    /// </summary>
    /// <param name="sqlStatement">The expression to read.</param>
    /// <returns>A Redshift StatementReader instance.</returns>
    protected override IStatementReader CreateStatementReader(string sqlStatement) => new StatementReader(sqlStatement);

    /// <summary>
    /// Reads a word: <c>APPROXIMATE</c> before a function call is read as the call, and anything else as PostgreSQL does.
    /// </summary>
    /// <param name="reader">The reader, at the word.</param>
    /// <returns>The expression.</returns>
    protected override Expression HandleStringToken(IStatementReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        if (!reader.TokenValue.Equals("APPROXIMATE", StringComparison.OrdinalIgnoreCase)) return base.HandleStringToken(reader);

        reader.Read();
        return reader.TokenType == TokenType.FunctionStart ? GrabFunctionExpression(reader) : base.HandleStringToken(reader);
    }

    /// <summary>
    /// Reads a function call, and passes over the <c>WITHIN GROUP (ORDER BY ...)</c> after it.
    /// </summary>
    /// <param name="reader">The reader, at the function's name.</param>
    /// <returns>The expression.</returns>
    protected override Expression GrabFunctionExpression(IStatementReader reader)
    {
        var function = base.GrabFunctionExpression(reader);
        if (reader.TokenType != TokenType.String || !reader.TokenValue.Equals("WITHIN", StringComparison.OrdinalIgnoreCase))
        {
            return function;
        }

        // GROUP (, or GROUP( as a function's start.
        reader.Read();
        var depth = reader.TokenType == TokenType.FunctionStart ? 1 : 0;
        reader.Read();
        depth += reader.TokenType == TokenType.LeftParenthesis ? 1 : 0;
        while (depth > 0 && reader.TokenType != TokenType.None)
        {
            reader.Read();
            depth += reader.TokenType switch
            {
                TokenType.LeftParenthesis or TokenType.FunctionStart => 1,
                TokenType.RightParenthesis or TokenType.FunctionEnd => -1,
                _ => 0,
            };
        }

        reader.Read();
        return function;
    }
}
