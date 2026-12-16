using System.Text;
using SqlTools.SqlBreakdown.Utilities;
using SqlClauses = SqlTools.SqlBreakdown.Classes.SqlClauses;
using SqlExpressionClause = SqlTools.SqlBreakdown.Classes.SqlExpressionClause;
using SqlServerStatementParser = SqlTools.Statements.SqlServer.StatementParser;
using TokenType = SqlTools.SqlBreakdown.Enums.SQL.TokenType;

namespace SqlTools.Statements.PostgreSql;

/// <summary>
/// Provides PostgreSQL-specific SQL parsing utilities for normalizing and cleaning PostgreSQL SQL statements.
/// Extends <see cref="SqlTools.Statements.SqlServer.StatementParser"/> for common operations and handles PostgreSQL-specific syntax
/// including double-quoted identifiers, $1, $2 positional parameters, LIMIT/OFFSET support, and RETURNING clause.
/// </summary>
public class StatementParser : SqlServerStatementParser
{
    #region Constants

    // PostgreSQL-specific keywords
    public const string KeywordLimit = "LIMIT";
    public const string KeywordOffset = "OFFSET";
    public const string KeywordReturning = "RETURNING";

    #endregion

    #region Clause Extraction Methods

    /// <summary>
    /// Gets the PostgreSQL-specific setup keywords.
    /// Includes "CREATE TEMPORARY TABLE", "CREATE TEMP TABLE", and "SET" statements.
    /// </summary>
    /// <returns>Array of PostgreSQL-specific setup keywords.</returns>
    protected override string[] GetSetupKeywords()
        => [.. base.GetSetupKeywords(), .. GetPostgreSqlSpecificSetupKeywords()];

    /// <summary>
    /// Gets PostgreSQL-specific setup keywords.
    /// </summary>
    /// <returns>Array of PostgreSQL-specific keywords.</returns>
    private static string[] GetPostgreSqlSpecificSetupKeywords()
        => ["CREATE TEMPORARY TABLE", "CREATE TEMP TABLE", "CREATE SCHEMA", "SET"];

    /// <summary>
    /// Gets the PostgreSQL-specific finish clause pattern.
    /// Includes "DROP TABLE", "DROP VIEW", and "DROP SCHEMA" statements.
    /// </summary>
    /// <returns>Regex pattern for PostgreSQL finish clauses.</returns>
    protected override string GetFinishClausePattern()
    {
        return @";\s*(DROP\s+(TABLE|VIEW|SCHEMA|TEMPORARY\s+TABLE|TEMP\s+TABLE))";
    }

    #endregion

    #region SELECT Statement Parsing

    /// <summary>
    /// Gets the array of SQL keywords to search for in PostgreSQL statements.
    /// Includes PostgreSQL-specific LIMIT, OFFSET, and RETURNING keywords.
    /// </summary>
    /// <returns>Array of keywords to find.</returns>
    protected override string[] GetKeywordsToFind()
        => [.. base.GetKeywordsToFind(), .. GetPostgreSqlSpecificKeywords()];

    /// <summary>
    /// Gets PostgreSQL-specific keywords.
    /// </summary>
    /// <returns>Array of PostgreSQL-specific keywords.</returns>
    private static string[] GetPostgreSqlSpecificKeywords()
        => [KeywordLimit, KeywordOffset, KeywordReturning];

    /// <summary>
    /// Determines whether a character can start a word (keyword or identifier).
    /// PostgreSQL: Letters or underscores can start identifiers (like Snowflake).
    /// </summary>
    /// <param name="c">The character to check.</param>
    /// <returns>True if the character is a letter or underscore.</returns>
    protected override bool IsWordStartCharacter(char c) => char.IsLetter(c) || c == '_';

    /// <summary>
    /// Handles double-quote character during tokenization.
    /// PostgreSQL: Treats double-quote as identifier (like Snowflake).
    /// </summary>
    /// <param name="sql">The SQL statement being tokenized.</param>
    /// <param name="position">Current position in the SQL string.</param>
    /// <returns>Token and new position after the token.</returns>
    protected override ((TokenType type, string value, int position) token, int newPosition) HandleDoubleQuote(string sql, int position)
        => HandleDoubleQuoteAsIdentifier(sql, position);

    /// <summary>
    /// PostgreSQL appends LIMIT and OFFSET to ORDER BY (#74).
    /// </summary>
    /// <returns>LIMIT and OFFSET.</returns>
    protected override string[] GetKeywordsAppendedToOrderBy() => [KeywordLimit, KeywordOffset];

    /// <summary>
    /// Post-processes extracted clauses to handle PostgreSQL-specific LIMIT and OFFSET clauses.
    /// </summary>
    /// <param name="clauses">The extracted clauses to post-process.</param>
    /// <param name="sql">The original SQL statement.</param>
    /// <param name="clausePositions">Dictionary of keyword positions.</param>
    protected override void PostProcessClauses(SqlClauses clauses, string sql, Dictionary<string, int> clausePositions)
    {
        // PostgreSQL-specific: Append LIMIT/OFFSET to ORDER BY if present
        foreach (var keyword in new[] { KeywordLimit, KeywordOffset })
        {
            if (clausePositions.TryGetValue(keyword, out int start))
            {
                var end = clausePositions.Values
                    .Where(v => v > start)
                    .Order()
                    .FirstOrDefault(sql.Length);
                AppendToOrderBy(clauses, sql[start..end]);
            }
        }

        // Handle RETURNING clause separately (not part of standard SELECT)
        // RETURNING is typically used with INSERT/UPDATE/DELETE, not SELECT
        // For SELECT, we'll ignore it; for other statement types, it would be handled differently
    }

    #endregion

    #region Parameter Extraction

    /// <summary>
    /// Extracts PostgreSQL parameters from SQL and populates the parameter dictionary.
    /// PostgreSQL-specific: Searches for $1, $2, $3, ... syntax and named parameters.
    /// </summary>
    /// <param name="parameters">The parameter dictionary to populate.</param>
    /// <param name="sql">The SQL statement to extract parameters from.</param>
    public override void ExtractParameters(Dictionary<string, object> parameters, string sql)
    {
        if (parameters == null || string.IsNullOrEmpty(sql)) { return; }

        sql = SqlUtils.CodeOnly(sql);

        // Extract positional parameters: $1, $2, $3, etc.
        int index = 0;
        while ((index = sql.IndexOf('$', index)) != -1)
        {
            // Check if followed by a number
            int numStart = index + 1;
            if (numStart < sql.Length && char.IsDigit(sql[numStart]))
            {
                int numEnd = numStart;
                while (numEnd < sql.Length && char.IsDigit(sql[numEnd]))
                {
                    numEnd++;
                }

                string paramName = sql.Substring(index, numEnd - index); // e.g., "$1", "$2"
                if (!parameters.ContainsKey(paramName))
                {
                    parameters[paramName] = null!;
                }

                index = numEnd;
            }
            else
            {
                index++;
            }
        }

        // Also extract named parameters (e.g., :param or @param for compatibility)
        base.ExtractParameters(parameters, sql);

        // :param, not preceded by : or a word character, so a ::type cast isn't a parameter.
        ExtractParameters(parameters, sql, @"(?<![:\w]):([a-zA-Z_][a-zA-Z0-9_]*)");
    }

    #endregion
}

