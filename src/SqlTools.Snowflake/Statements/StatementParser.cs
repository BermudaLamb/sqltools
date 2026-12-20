using System.Text;
using SqlClauses = SqlTools.SqlBreakdown.Classes.SqlClauses;
using SqlExpressionClause = SqlTools.SqlBreakdown.Classes.SqlExpressionClause;
using SqlServerStatementParser = SqlTools.Statements.SqlServer.StatementParser;
using TokenType = SqlTools.SqlBreakdown.Enums.SQL.TokenType;

namespace SqlTools.Statements.Snowflake;

/// <summary>
/// Provides Snowflake-specific SQL parsing utilities for normalizing and cleaning Snowflake SQL statements.
/// Extends <see cref="SqlTools.Statements.SqlServer.StatementParser"/> for common operations and handles Snowflake-specific syntax
/// including double-quoted identifiers, :parameter syntax, QUALIFY and LIMIT keywords.
/// </summary>
public class StatementParser : SqlServerStatementParser
{
    #region Constants

    // Snowflake-specific keywords
    public const string KeywordLimit = "LIMIT";
    public const string KeywordQualify = "QUALIFY";

    #endregion

    /// <summary>
    /// Snowflake's strings have backslash escapes, such as <c>'it\'s'</c>.
    /// </summary>
    protected override bool HasBackslashEscapes => true;

    #region Clause Extraction Methods

    /// <summary>
    /// Gets the Snowflake-specific setup keywords.
    /// Includes "ALTER SESSION" which is not in standard T-SQL setup patterns.
    /// </summary>
    /// <returns>Array of Snowflake setup keywords.</returns>
    protected override string[] GetSetupKeywords()
        => [.. base.GetSetupKeywords(), .. GetSnowflakeSpecificSetupKeywords()];

    /// <summary>
    /// Gets Snowflake-specific setup keywords.
    /// Includes "ALTER SESSION".
    /// </summary>
    /// <returns>Array of Snowflake-specific setup keywords.</returns>
    /// <remarks>
    /// These keywords are specific to Snowflake and are not part of standard T-SQL setup clauses.
    /// </remarks>
    private static string[] GetSnowflakeSpecificSetupKeywords()
        => ["ALTER SESSION"];

    /// <summary>
    /// Gets the Snowflake-specific finish clause pattern.
    /// Includes "DROP STAGE" which is Snowflake-specific.
    /// </summary>
    /// <returns>Regex pattern for Snowflake finish clauses.</returns>
    protected override string GetFinishClausePattern()
    {
        return @";\s*(DROP\s+TABLE|DROP\s+VIEW|DROP\s+STAGE)";
    }

    #endregion

    #region SELECT Statement Parsing

    /// <summary>
    /// Gets the array of SQL keywords to search for in Snowflake statements.
    /// Includes Snowflake-specific LIMIT and QUALIFY keywords.
    /// </summary>
    /// <returns>Array of keywords to find.</returns>
    protected override string[] GetKeywordsToFind()
        => [.. base.GetKeywordsToFind(), .. GetSnowflakeSpecificKeywords()];

    /// <summary>
    /// Gets Snowflake-specific keywords.
    /// Includes "LIMIT" and "QUALIFY".
    /// </summary>
    /// <returns>Array of Snowflake-specific keywords.</returns>
    /// <remarks>
    /// These keywords are specific to Snowflake and are not part of standard T-SQL clauses.
    /// </remarks>
    private static string[] GetSnowflakeSpecificKeywords()
        => [KeywordLimit, KeywordQualify];

    /// <summary>
    /// Determines whether a character can start a word (keyword or identifier).
    /// Snowflake: Letters or underscores can start identifiers.
    /// </summary>
    /// <param name="c">The character to check.</param>
    /// <returns>True if the character is a letter or underscore.</returns>
    protected override bool IsWordStartCharacter(char c) => char.IsLetter(c) || c == '_';

    /// <summary>
    /// Handles double-quote character during tokenization.
    /// Snowflake: Treats double-quote as identifier (not string literal).
    /// </summary>
    /// <param name="sql">The SQL statement being tokenized.</param>
    /// <param name="position">Current position in the SQL string.</param>
    /// <returns>Token and new position after the token.</returns>
    protected override ((TokenType type, string value, int position) token, int newPosition) HandleDoubleQuote(string sql, int position)
        => HandleDoubleQuoteAsIdentifier(sql, position);

    /// <summary>
    /// Snowflake appends LIMIT to ORDER BY (#74).
    /// </summary>
    /// <returns>LIMIT.</returns>
    protected override string[] GetKeywordsAppendedToOrderBy() => [KeywordLimit];

    /// <summary>
    /// Snowflake's set operators: MINUS, its other name for EXCEPT, as well as UNION, INTERSECT and EXCEPT (#219).
    /// </summary>
    /// <returns>The set operators.</returns>
    protected override string[] GetSetOperators() => [.. base.GetSetOperators(), "MINUS"];

    /// <summary>
    /// Post-processes extracted clauses to handle Snowflake-specific LIMIT clause.
    /// Appends LIMIT to ORDER BY clause as per Snowflake syntax.
    /// </summary>
    /// <param name="clauses">The extracted clauses to post-process.</param>
    /// <param name="sql">The original SQL statement.</param>
    /// <param name="clausePositions">Dictionary of keyword positions.</param>
    protected override void PostProcessClauses(SqlClauses clauses, string sql, Dictionary<string, int> clausePositions)
    {
        // Snowflake-specific: Append LIMIT to ORDER BY if present
        if (clausePositions.TryGetValue(KeywordLimit, out int value))
        {
            AppendToOrderBy(clauses, sql[value..]);
        }
    }

    #endregion

    #region Parameter Extraction

    /// <summary>
    /// Extracts Snowflake parameters from SQL and populates the parameter dictionary.
    /// Snowflake-specific: Searches for :paramName (Snowflake native) syntax only.
    /// </summary>
    /// <param name="parameters">The parameter dictionary to populate.</param>
    /// <param name="sql">The SQL statement to extract parameters from.</param>
    public override void ExtractParameters(Dictionary<string, object> parameters, string sql)
    {
        // Extract Snowflake native :param format only
        // Not preceded by : or a word character, so a ::TYPE cast or a col:field path isn't a parameter.
        ExtractParameters(parameters, sql, @"(?<![:\w]):([a-zA-Z_][a-zA-Z0-9_]*)");
    }

    #endregion
}

