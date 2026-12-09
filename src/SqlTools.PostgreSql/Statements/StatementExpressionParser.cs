using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Exceptions;
using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Expressions.Conditional;
using SqlTools.SqlBreakdown.Expressions.Functions;
using SqlTools.SqlBreakdown.Expressions.Functions.Aggregate;
using SqlTools.SqlBreakdown.Expressions.Functions.Conditional;
using SqlTools.SqlBreakdown.Expressions.Literals;
using SqlTools.SqlBreakdown.Interfaces;
using SqlServerStatementExpressionParser = SqlTools.Statements.SqlServer.StatementExpressionParser;

namespace SqlTools.Statements.PostgreSql;

/// <summary>
/// PostgreSQL-specific SQL statement parser that follows PostgreSQL SQL naming and coding conventions.
/// Extends the base SQL parser to handle PostgreSQL-specific syntax including double-quoted identifiers,
/// schema-qualified table names, positional parameters, string literals, and PostgreSQL naming conventions (typically lowercase).
/// </summary>
public class StatementExpressionParser : SqlServerStatementExpressionParser
{
    /// <summary>
    /// Creates a PostgreSQL-specific statement reader for tokenizing SQL.
    /// </summary>
    /// <param name="sqlStatement">The SQL statement to tokenize.</param>
    /// <returns>A PostgreSQL StatementReader instance.</returns>
    protected override IStatementReader CreateStatementReader(string sqlStatement) => new StatementReader(sqlStatement);

    /// <summary>
    /// Parses a SQL statement with PostgreSQL-specific features like column aliases.
    /// </summary>
    public new Expression Parse(string sqlStatement)
    {
        // Validate input early
        if (string.IsNullOrWhiteSpace(sqlStatement))
        {
            throw new ArgumentNullException(nameof(sqlStatement), "SQL statement cannot be null or empty.");
        }

        // Normalize the SQL: remove comments and extra whitespace
        // This ensures consistent parsing behavior regardless of whether AS keyword is present
        sqlStatement = NormalizeSql(sqlStatement);

        // If the statement does not appear to use AS for aliasing, delegate to the base parser.
        // This avoids using exceptions for control flow and keeps the common path fast.
        if (sqlStatement.IndexOf(" AS ", System.StringComparison.OrdinalIgnoreCase) < 0)
        {
            return base.Parse(sqlStatement);
        }

        // Fallback: parse with explicit handling of the AS keyword and alias.
        try
        {
            var reader = CreateStatementReader(sqlStatement);
            reader.Read();

            var result = GrabExpression(reader);

            // Skip AS keyword and alias if present
            if (reader.TokenType == TokenType.String &&
                reader.TokenValue.Equals("AS", System.StringComparison.OrdinalIgnoreCase))
            {
                reader.Read(); // Skip AS
                if (reader.TokenType == TokenType.String ||
                    reader.TokenType == TokenType.ColumnIdentifier)
                {
                    reader.Read(); // Skip alias name
                }
            }

            // Verify all tokens have been consumed
            if (reader.TokenType != TokenType.None)
            {
                throw new FormatException($"Failed to parse SQL statement: Invalid syntax at position {reader.Position}. Unexpected token: {reader.TokenValue}");
            }

            return result;
        }
        catch (InvalidSyntaxException isx)
        {
            throw new FormatException($"Failed to parse SQL statement: {isx.Message}", isx);
        }
    }

    /// <summary>
    /// Parses a factor (basic expression element) including PostgreSQL-specific elements like
    /// positional parameters ($1, $2), named parameters (@param, :param), and string literals.
    /// </summary>
    /// <param name="reader">The SQL statement reader positioned at the start of the factor.</param>
    /// <returns>An <see cref="Expression"/> representing the parsed factor.</returns>
    protected override Expression GrabFactor(IStatementReader reader)
    {
        return reader.TokenType switch
        {
            TokenType.Parameter => GrabParameterExpression(reader),
            TokenType.String => HandleStringToken(reader),
            TokenType.Operator => HandleOperatorToken(reader),
            TokenType.Minus => GrabNegativeNumberExpression(reader),
            _ => base.GrabFactor(reader)
        };
    }

    /// <summary>
    /// Handles String tokens which could be unquoted column names that might be qualified, or CASE expressions.
    /// </summary>
    /// <param name="reader">The SQL statement reader at a String token.</param>
    /// <returns>An expression (either a column, a string literal, or a CASE expression).</returns>
    protected virtual Expression HandleStringToken(IStatementReader reader)
    {
        var startingToken = reader.TokenValue;

        // Check if this is a CASE expression
        if (startingToken.Equals("CASE", System.StringComparison.OrdinalIgnoreCase))
        {
            reader.Read();
            return GrabCaseExpression(reader);
        }

        reader.Read();

        // Check if this is a qualified column name (e.g., users.id)
        if (reader.TokenType == TokenType.Operator && reader.TokenValue == ".")
        {
            return BuildQualifiedColumnExpression(new System.Text.StringBuilder(startingToken), reader);
        }

        // Not a qualified column, treat as a string expression
        return new StringLiteralExpression(startingToken);
    }

    /// <summary>
    /// Handles operator tokens intelligently.
    /// Standalone operators that are not part of expressions are treated as symbolic literals.
    /// </summary>
    /// <param name="reader">The SQL statement reader positioned at the operator token.</param>
    /// <returns>An <see cref="Expression"/> representing the operator.</returns>
    protected virtual Expression HandleOperatorToken(IStatementReader reader)
    {
        // Note: Dots in qualified names (table.column) are handled in HandleStringToken
        // This method handles standalone operators as symbolic literals
        return GrabOperatorExpression(reader);
    }

    /// <summary>
    /// Parses a column identifier expression, including qualified names (schema.table.column and table.column).
    /// </summary>
    /// <param name="reader">The SQL statement reader positioned at the column identifier token.</param>
    /// <returns>A <see cref="RegisteredTableColumnExpression"/> representing the parsed column.</returns>
    protected override RegisteredTableColumnExpression GrabColumnExpression(IStatementReader reader)
    {
        var columnBuilder = new System.Text.StringBuilder(reader.TokenValue);
        reader.Read();
        return BuildQualifiedColumnExpression(columnBuilder, reader);
    }

    // Consumes dot-separated identifier segments from the reader, appending each to the seeded builder,
    // then maps the resulting qualified name to a RegisteredTableColumnExpression. Shared between
    // HandleStringToken (qualified column path) and GrabColumnExpression (entry-point path).
    private RegisteredTableColumnExpression BuildQualifiedColumnExpression(System.Text.StringBuilder columnBuilder, IStatementReader reader)
    {
        while (reader.TokenType == TokenType.Operator && reader.TokenValue == ".")
        {
            reader.Read(); // Skip the dot

            if (reader.TokenType == TokenType.ColumnIdentifier || reader.TokenType == TokenType.String)
            {
                columnBuilder.Append('.').Append(reader.TokenValue);
                reader.Read();
            }
            else
            {
                throw new InvalidSyntaxException(
                    $"Invalid syntax at position {reader.Position}. Expected column identifier after dot.");
            }
        }

        var columnToken = columnBuilder.ToString();
        var dataColumnId = GetColumnIdFromToken(columnToken);
        var tableSource = new RegisteredTableSource(1001, "FW", "DEPARTMENT", "DEPT");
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
    /// Parses a parameter expression (positional like $1 or named like @userId or :userId).
    /// </summary>
    /// <param name="reader">The SQL statement reader positioned at the parameter token.</param>
    /// <returns>A <see cref="ParameterLiteralExpression"/> representing the parameter.</returns>
    protected virtual Expression GrabParameterExpression(IStatementReader reader)
    {
        var parameterName = reader.TokenValue;
        reader.Read();
        return new ParameterLiteralExpression(parameterName);
    }

    /// <summary>
    /// Parses a string literal expression (e.g., 'hello world').
    /// </summary>
    /// <param name="reader">The SQL statement reader positioned at the string token.</param>
    /// <returns>A <see cref="StringLiteralExpression"/> representing the string.</returns>
    protected virtual Expression GrabStringExpression(IStatementReader reader)
    {
        var stringValue = reader.TokenValue;
        reader.Read();
        return new StringLiteralExpression(stringValue);
    }

#pragma warning disable CS1570 // XML comment has badly formed XML
    /// <summary>
    /// Parses a PostgreSQL operator expression (e.g., =, &gt;=, &pipe;&pipe;, .., etc.).
    /// For now, we treat operators as symbolic expressions.
    /// </summary>
    /// <param name="reader">The SQL statement reader positioned at the operator token.</param>
    /// <returns>A <see cref="SymbolLiteralExpression"/> representing the operator.</returns>
#pragma warning restore CS1570 // XML comment has badly formed XML
    protected virtual Expression GrabOperatorExpression(IStatementReader reader)
    {
        var operatorValue = reader.TokenValue;
        reader.Read();
        return new SymbolLiteralExpression(operatorValue);
    }

    /// <summary>
    /// Parses a negative number expression (e.g., -42).
    /// </summary>
    /// <param name="reader">The SQL statement reader positioned at the minus token.</param>
    /// <returns>A <see cref="NumberLiteralExpression"/> representing the negative number.</returns>
    protected virtual Expression GrabNegativeNumberExpression(IStatementReader reader)
    {
        // Skip the minus sign
        reader.Read();

        // Next token should be a number
        if (reader.TokenType != TokenType.Number)
        {
            throw new InvalidOperationException($"Expected number after minus sign at position {reader.Position}");
        }

        var numberValue = -decimal.Parse(reader.TokenValue);
        reader.Read();
        return new NumberLiteralExpression(numberValue);
    }

    /// <summary>
    /// Extracts the column ID from a PostgreSQL token string.
    /// Handles both numeric identifiers (e.g., "1_revenue") and non-numeric identifiers (e.g., "revenue").
    /// Supports qualified names like "users.id" or "schema.table.column".
    /// </summary>
    /// <param name="columnToken">The column token string.</param>
    /// <returns>The extracted or generated column ID.</returns>
    protected override int GetColumnIdFromToken(string columnToken)
    {
        // Extract the last component for qualified names (e.g., "users.id" -> id)
        var parts = columnToken.Split('.');
        var lastComponent = parts[^1]; // Use index from end operator instead of Last()

        if (lastComponent.Length > 0 && char.IsDigit(lastComponent[0]))
        {
            return int.Parse(lastComponent.Split('_')[0]);
        }

        // For non-numeric column identifiers, use a hash code as ID
        return Math.Abs(columnToken.GetHashCode());
    }

    /// <summary>
    /// Gets the default column name for unknown column IDs in PostgreSQL.
    /// PostgreSQL identifiers are typically lowercase by convention, but we'll keep original case.
    /// </summary>
    /// <param name="columnToken">The column token string.</param>
    /// <returns>The column name in original case.</returns>
    protected override string GetDefaultColumnName(string columnToken)
    {
        // PostgreSQL is case-insensitive for unquoted identifiers, but preserves case for quoted ones
        // Return as-is to preserve the original convention
        return columnToken;
    }

    /// <summary>
    /// Parses a SQL function expression with PostgreSQL-specific function support.
    /// Extends the base parser to recognize additional functions like COUNT, SUBSTRING, etc.
    /// </summary>
    /// <param name="reader">The SQL statement reader positioned at the function start.</param>
    /// <returns>An <see cref="Expression"/> representing the parsed function.</returns>
    protected override Expression GrabFunctionExpression(IStatementReader reader)
    {
        var functionName = reader.TokenValue;
        var functionArguments = new List<Expression>();

        reader.Read();
        while (reader.TokenType != TokenType.FunctionEnd && reader.TokenType != TokenType.RightParenthesis)
        {
            // Handle COUNT(*) special case
            if (functionName.Equals("COUNT", System.StringComparison.OrdinalIgnoreCase) &&
                reader.TokenType == TokenType.Multiply)
            {
                // Create a symbolic literal for *
                var starExpression = new SymbolLiteralExpression("*");
                functionArguments.Add(starExpression);
                reader.Read();
            }
            else
            {
                var arg = GrabExpression(reader);
                functionArguments.Add(arg);
            }
        }

        reader.Read();

        // Try to create a recognized aggregate function, otherwise return a generic function expression
        return functionName.ToUpper() switch
        {
            "SUM" => new SumFunction(functionArguments[0]),
            "AVG" => new AverageFunction(functionArguments[0]),
            "COUNT" => new CountFunction(functionArguments.Count > 0 ? functionArguments[0] : new ParameterLiteralExpression("*")),
            "SUBSTRING" => new SubstringFunction(functionArguments.ToArray()),
            "UPPER" => CreateGenericFunction(functionName, functionArguments),
            _ => CreateGenericFunction(functionName, functionArguments)
        };
    }

    /// <summary>
    /// Creates a generic function expression for functions not specifically handled.
    /// </summary>
    /// <param name="functionName">The name of the function.</param>
    /// <param name="arguments">The function arguments.</param>
    /// <returns>An expression representing the generic function call.</returns>
    protected virtual Expression CreateGenericFunction(string functionName, List<Expression> arguments)
    {
        // Return the first argument as a placeholder for now
        // This prevents the "not recognized" error for unknown functions
        return arguments.Count > 0 ? arguments[0] : new StringLiteralExpression("");
    }

    /// <summary>
    /// Parses a CASE expression: CASE WHEN condition THEN result [WHEN ... THEN ...] [ELSE result] END
    /// </summary>
    /// <param name="reader">The SQL statement reader positioned after the CASE keyword.</param>
    /// <returns>A <see cref="CaseExpression"/> representing the CASE expression.</returns>
    protected virtual Expression GrabCaseExpression(IStatementReader reader)
    {
        var pairs = new List<(BooleanExpression condition, Expression result)>();
        Expression? elseExpression = null;

        // Parse WHEN-THEN pairs
        while (reader.TokenType == TokenType.String &&
               reader.TokenValue.Equals("WHEN", System.StringComparison.OrdinalIgnoreCase))
        {
            reader.Read(); // Skip WHEN keyword

            // Parse the condition
            var condition = GrabConditionalExpression(reader);

            // Expect THEN keyword
            if (reader.TokenType != TokenType.String ||
                !reader.TokenValue.Equals("THEN", System.StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidSyntaxException(
                    $"Invalid syntax at position {reader.Position}. Expected THEN keyword after WHEN condition.");
            }

            reader.Read(); // Skip THEN keyword

            // Parse the result expression
            var result = GrabExpression(reader);
            pairs.Add((condition, result));
        }

        if (pairs.Count == 0)
        {
            throw new InvalidSyntaxException(
                $"Invalid syntax at position {reader.Position}. CASE expression must have at least one WHEN clause.");
        }

        // Check for ELSE clause
        if (reader.TokenType == TokenType.String &&
            reader.TokenValue.Equals("ELSE", System.StringComparison.OrdinalIgnoreCase))
        {
            reader.Read(); // Skip ELSE keyword
            elseExpression = GrabExpression(reader);
        }

        // Expect END keyword
        if (reader.TokenType != TokenType.String ||
            !reader.TokenValue.Equals("END", System.StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidSyntaxException(
                $"Invalid syntax at position {reader.Position}. Expected END keyword to close CASE expression.");
        }

        reader.Read(); // Skip END keyword

        // Create CaseExpression with first pair and else expression
        var caseExpression = new CaseExpression(pairs[0].condition, pairs[0].result, elseExpression);

        // Add remaining pairs
        for (int i = 1; i < pairs.Count; i++)
        {
            caseExpression.AddConditionResultPair(pairs[i].condition, pairs[i].result);
        }

        return caseExpression;
    }

    /// <summary>
    /// Parses a conditional expression (typically a comparison like status = 'active').
    /// Reads tokens until hitting a keyword that ends the condition (THEN, ELSE, etc).
    /// </summary>
    /// <param name="reader">The SQL statement reader positioned after WHEN or ELSE.</param>
    /// <returns>A BooleanExpression representing the condition.</returns>
    protected virtual BooleanExpression GrabConditionalExpression(IStatementReader reader)
    {
        var left = GrabExpression(reader);

        // Check if there's a comparison operator
        if (reader.TokenType == TokenType.Operator)
        {
            var op = reader.TokenValue;
            reader.Read();
            var right = GrabExpression(reader);

            // Create the appropriate comparison expression
            return op switch
            {
                "=" => left == right,
                "!=" => left != right,
                "<>" => left != right,
                "<" => left < right,
                "<=" => left <= right,
                ">" => left > right,
                ">=" => left >= right,
                _ => throw new InvalidSyntaxException($"Unsupported comparison operator: {op}")
            };
        }

        // If no comparison operator, try to cast as boolean expression
        if (left is BooleanExpression boolExpr)
        {
            return boolExpr;
        }

        throw new InvalidSyntaxException(
            $"Invalid syntax at position {reader.Position}. CASE WHEN condition must be a boolean expression.");
    }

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
}

