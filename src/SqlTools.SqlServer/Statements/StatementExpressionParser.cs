using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Exceptions;
using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Expressions.Functions.Aggregate;
using SqlTools.SqlBreakdown.Expressions.Literals;
using SqlTools.SqlBreakdown.Interfaces;

namespace SqlTools.Statements.SqlServer;

/// <summary>
/// Takes in a string representation of a sql statement and returns it as an <see cref="Expression"/>
/// </summary>
public class StatementExpressionParser : IStatementExpressionParser
{
    /// <summary>
    /// Parses a SQL statement string into an Expression tree.
    /// </summary>
    /// <param name="sqlStatement">The SQL statement string to parse.</param>
    /// <returns>An <see cref="Expression"/> representing the parsed SQL statement.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sqlStatement is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public Expression Parse(string sqlStatement)
    {
        if (string.IsNullOrWhiteSpace(sqlStatement))
        {
            throw new ArgumentNullException(nameof(sqlStatement), "SQL statement cannot be null or empty.");
        }

        if (!TryParse(sqlStatement, out var result, out var error))
        {
            throw new FormatException($"Failed to parse SQL statement: {error}");
        }

        return result;
    }

    /// <summary>
    /// Attempts to parse a SQL statement string into an Expression tree.
    /// </summary>
    /// <param name="sqlStatement">The SQL statement string to parse.</param>
    /// <param name="result">When this method returns, contains the parsed Expression if successful, or null if parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public bool TryParse(string sqlStatement, out Expression result)
        => TryParse(sqlStatement, out result, out _);

    /// <summary>
    /// Attempts to parse a SQL statement string into an Expression tree.
    /// </summary>
    /// <param name="sqlStatement">The SQL statement string to parse.</param>
    /// <param name="result">When this method returns, contains the parsed Expression if successful, or null if parsing failed.</param>
    /// <param name="errorMessage">When this method returns false, contains a message describing why parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public bool TryParse(string sqlStatement, out Expression result, out string errorMessage)
    {
        result = null!;
        errorMessage = null!;

        try
        {
            if (string.IsNullOrWhiteSpace(sqlStatement))
            {
                errorMessage = "SQL statement cannot be null or empty.";
                return false;
            }

            // Normalize the SQL: remove comments and extra whitespace
            sqlStatement = NormalizeSql(sqlStatement);

            var reader = CreateStatementReader(sqlStatement);
            reader.Read();

            result = GrabExpression(reader);

            // Verify all tokens have been consumed
            if (reader.TokenType != TokenType.None)
            {
                errorMessage = $"Invalid syntax at position {reader.Position}. Unexpected token: {reader.TokenValue}";
                return false;
            }

            return true;
        }
        catch (InvalidSyntaxException ex)
        {
            errorMessage = ex.Message;
            return false;
        }
        catch (NotSupportedException ex)
        {
            errorMessage = ex.Message;
            return false;
        }
        catch (Exception ex)
        {
            errorMessage = $"Unexpected error during parsing: {ex.Message}";
            return false;
        }
    }

    /// <summary>
    /// Creates the appropriate statement reader for tokenizing SQL.
    /// Override in derived classes to provide dialect-specific readers.
    /// </summary>
    /// <param name="sqlStatement">The SQL statement to tokenize.</param>
    /// <returns>A StatementReader instance.</returns>
    protected virtual IStatementReader CreateStatementReader(string sqlStatement)
    {
        return new StatementReader(sqlStatement);
    }

    /// <summary>
    /// Parses an expression handling addition and subtraction operations.
    /// </summary>
    /// <param name="reader">The SQL statement reader positioned at the start of the expression.</param>
    /// <returns>An <see cref="Expression"/> representing the parsed expression with addition/subtraction operations.</returns>
    protected Expression GrabExpression(IStatementReader reader)
    {
        var left = GrabTerm(reader);

        while (reader.TokenType is TokenType.Plus or TokenType.Minus)
        {
            var operation = reader.TokenType;
            reader.Read();
            var right = GrabTerm(reader);
            switch (operation)
            {
                case TokenType.Plus:
                    left += right;
                    break;
                case TokenType.Minus:
                    left -= right;
                    break;
            }
        }

        return left;
    }

    /// <summary>
    /// Parses a term handling multiplication and division operations.
    /// </summary>
    /// <param name="reader">The SQL statement reader positioned at the start of the term.</param>
    /// <returns>An <see cref="Expression"/> representing the parsed term with multiplication/division operations.</returns>
    protected Expression GrabTerm(IStatementReader reader)
    {
        var left = GrabFactor(reader);

        while (reader.TokenType is TokenType.Multiply or TokenType.Divide)
        {
            var operation = reader.TokenType;
            reader.Read();
            var right = GrabFactor(reader);
            switch (operation)
            {
                case TokenType.Multiply:
                    left *= right;
                    break;
                case TokenType.Divide:
                    left /= right;
                    break;
            }
        }

        return left;
    }

    /// <summary>
    /// Parses a factor (basic expression element) such as a number, column, function, or parenthesized expression.
    /// </summary>
    /// <param name="reader">The SQL statement reader positioned at the start of the factor.</param>
    /// <returns>An <see cref="Expression"/> representing the parsed factor.</returns>
    /// <exception cref="NotSupportedException">Thrown when the token type is not supported.</exception>
    protected virtual Expression GrabFactor(IStatementReader reader)
    {
        return reader.TokenType switch
        {
            TokenType.LeftParenthesis => GrabParenthesisExpression(reader),
            TokenType.FunctionStart => GrabFunctionExpression(reader),
            TokenType.Number => GrabNumberExpression(reader),
            TokenType.ColumnIdentifier => GrabColumnExpression(reader),
            _ => throw new NotSupportedException($"not expecting token of type {reader.TokenType}")
        };
    }

    /// <summary>
    /// Parses an expression enclosed in parentheses.
    /// </summary>
    /// <param name="reader">The SQL statement reader positioned at the left parenthesis.</param>
    /// <returns>An <see cref="Expression"/> representing the parsed expression within the parentheses.</returns>
    /// <exception cref="InvalidSyntaxException">Thrown when expected parentheses are not found.</exception>
    protected Expression GrabParenthesisExpression(IStatementReader reader)
    {
        if (reader.TokenType != TokenType.LeftParenthesis)
        {
            throw new InvalidSyntaxException($"Invalid syntax at position {reader.Position}. Expected {TokenType.LeftParenthesis} but {reader.TokenType} is given.");
        }

        reader.Read();

        var node = GrabExpression(reader);

        if (reader.TokenType != TokenType.RightParenthesis)
        {
            throw new InvalidSyntaxException($"Invalid syntax at position {reader.Position}. Expected {TokenType.RightParenthesis} but {reader.TokenType} is given.");
        }

        reader.Read();

        return node;

    }

    /// <summary>
    /// Parses a SQL function expression (e.g., SUM, AVG) with its arguments.
    /// </summary>
    /// <param name="reader">The SQL statement reader positioned at the function start.</param>
    /// <returns>An <see cref="Expression"/> representing the parsed function.</returns>
    /// <exception cref="NotSupportedException">Thrown when the function name is not recognized.</exception>
    protected virtual Expression GrabFunctionExpression(IStatementReader reader)
    {
        var functionName = reader.TokenValue;
        var functionArguments = new List<Expression>();

        reader.Read();
        while (reader.TokenType != TokenType.FunctionEnd)
        {
            var arg = GrabExpression(reader);
            functionArguments.Add(arg);
        }

        reader.Read();

        return functionName.ToUpper() switch
        {
            "SUM" => new SumFunction(functionArguments[0]),
            "AVG" => new AverageFunction(functionArguments[0]),
            _ => throw new NotSupportedException($"function with name {functionName} not recognized")
        };
    }

    /// <summary>
    /// Parses a numeric literal expression.
    /// </summary>
    /// <param name="reader">The SQL statement reader positioned at the numeric token.</param>
    /// <returns>A <see cref="LiteralExpression"/> representing the parsed number.</returns>
    protected virtual LiteralExpression GrabNumberExpression(IStatementReader reader)
    {
        var numberValue = decimal.Parse(reader.TokenValue);
        reader.Read();
        return new NumberLiteralExpression(numberValue);
    }

    /// <summary>
    /// Parses a column identifier expression.
    /// Note: This is a mock implementation for testing purposes.
    /// </summary>
    /// <param name="reader">The SQL statement reader positioned at the column identifier token.</param>
    /// <returns>A <see cref="RegisteredTableColumnExpression"/> representing the parsed column.</returns>
    protected virtual RegisteredTableColumnExpression GrabColumnExpression(IStatementReader reader)
    {
        var columnToken = reader.TokenValue;
        var dataColumnId = GetColumnIdFromToken(columnToken);
        var tableSource = new RegisteredTableSource(1001, "FW", "DEPARTMENT", "DEPT");
        reader.Read();
        return dataColumnId switch
        {
            1 => new RegisteredTableColumnExpression(dataColumnId, "DEPARTMENT_ID", tableSource),
            2 => new RegisteredTableColumnExpression(dataColumnId, "NAME", tableSource),
            3 => new RegisteredTableColumnExpression(dataColumnId, "REVENUE", tableSource),
            4 => new RegisteredTableColumnExpression(dataColumnId, "DISCHARGE_DATE", tableSource),
            586883 => new RegisteredTableColumnExpression(dataColumnId, "FIXED_COST", tableSource),
            586664 => new RegisteredTableColumnExpression(dataColumnId, "VARIABLE_COST", tableSource),
            _ => new RegisteredTableColumnExpression(dataColumnId, GetDefaultColumnName(columnToken), tableSource)
        };
    }

    /// <summary>
    /// Extracts the column ID from a token string.
    /// Default implementation assumes tokens start with a numeric ID followed by underscore.
    /// </summary>
    /// <param name="columnToken">The column token string.</param>
    /// <returns>The extracted column ID.</returns>
    protected virtual int GetColumnIdFromToken(string columnToken)
    {
        return int.Parse(columnToken.Split('_')[0]);
    }

    /// <summary>
    /// Gets the default column name for unknown column IDs.
    /// </summary>
    /// <param name="columnToken">The column token string.</param>
    /// <returns>The default column name.</returns>
    protected virtual string GetDefaultColumnName(string columnToken)
    {
        return "FOOBAR";
    }

    #region Helper Methods

    /// <summary>
    /// Normalizes SQL by removing comments and extra whitespace.
    /// </summary>
    /// <param name="sql">The SQL statement to normalize.</param>
    /// <returns>The normalized SQL statement.</returns>
    private static string NormalizeSql(string sql)
    {
        var parser = new StatementParser();
        return parser.NormalizeSql(sql);
    }

    #endregion
}
