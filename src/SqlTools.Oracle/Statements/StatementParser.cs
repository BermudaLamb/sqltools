using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Utilities;
using SqlClauses = SqlTools.SqlBreakdown.Classes.SqlClauses;
using SqlServerStatementParser = SqlTools.Statements.SqlServer.StatementParser;
using TokenType = SqlTools.SqlBreakdown.Enums.SQL.TokenType;

namespace SqlTools.Statements.Oracle;

/// <summary>
/// Provides Oracle-specific SQL parsing utilities (#170), for Oracle 12c and later.
/// Extends <see cref="SqlTools.Statements.SqlServer.StatementParser"/> for common operations and handles Oracle-specific syntax
/// including double-quoted (case-sensitive) identifiers, <c>:name</c> and <c>:1</c> bind parameters, and 12c's
/// <c>OFFSET n ROWS FETCH NEXT|FIRST m ROWS ONLY</c> paging, which needs no ORDER BY.
/// </summary>
public class StatementParser : SqlServerStatementParser
{
    #region Constants

    // Oracle 12c paging keywords
    public const string KeywordOffset = "OFFSET";
    public const string KeywordFetch = "FETCH";

    #endregion

    #region Clause Extraction Methods

    /// <summary>
    /// Gets the Oracle setup keywords: <c>CREATE</c> and <c>ALTER SESSION</c>. DECLARE starts a PL/SQL block in
    /// Oracle, not a setup statement, and SET is SQL*Plus's, so neither is one.
    /// </summary>
    /// <returns>Array of Oracle setup keywords.</returns>
    protected override string[] GetSetupKeywords() => ["CREATE", "ALTER SESSION"];

    /// <summary>
    /// Gets the Oracle finish clause pattern: <c>DROP TABLE</c>, <c>DROP VIEW</c> and <c>DROP PROCEDURE</c>.
    /// </summary>
    /// <returns>Regex pattern for Oracle finish clauses.</returns>
    protected override string GetFinishClausePattern()
    {
        return @";\s*(DROP\s+(TABLE|VIEW|PROCEDURE))";
    }

    #endregion

    #region SELECT Statement Parsing

    /// <summary>
    /// Handles double-quote character during tokenization.
    /// Oracle: a double-quoted name is a case-sensitive identifier, not a string.
    /// </summary>
    /// <param name="sql">The SQL statement being tokenized.</param>
    /// <param name="position">Current position in the SQL string.</param>
    /// <returns>Token and new position after the token.</returns>
    protected override ((TokenType type, string value, int position) token, int newPosition) HandleDoubleQuote(string sql, int position)
        => HandleDoubleQuoteAsIdentifier(sql, position);

    /// <summary>
    /// Oracle appends OFFSET and FETCH to ORDER BY, where the paging is split off into its own clauses.
    /// </summary>
    /// <returns>OFFSET and FETCH.</returns>
    protected override string[] GetKeywordsAppendedToOrderBy() => [KeywordOffset, KeywordFetch];

    /// <summary>
    /// Oracle's set operators: MINUS, its name for EXCEPT, as well as UNION, INTERSECT and EXCEPT (#219).
    /// </summary>
    /// <returns>The set operators.</returns>
    protected override string[] GetSetOperators() => [.. base.GetSetOperators(), "MINUS"];

    /// <summary>
    /// Finds the clause keywords, then OFFSET and FETCH where they're paging: after FROM, outside brackets,
    /// with OFFSET followed by ROW or ROWS one or two words on and FETCH by FIRST or NEXT. So a column named
    /// <c>offset</c> or <c>fetch</c> stays in its clause (#170).
    /// </summary>
    /// <param name="tokens">The list of parsed tokens.</param>
    /// <param name="keywords">Array of keywords to search for.</param>
    /// <param name="keywordSet">HashSet for efficient keyword lookup.</param>
    /// <param name="clausePositions">Dictionary to populate with found keyword positions.</param>
    protected override void ProcessTokensForKeywords(
        List<(TokenType type, string value, int position)> tokens,
        string[] keywords,
        HashSet<string> keywordSet,
        Dictionary<string, int> clausePositions)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        ArgumentNullException.ThrowIfNull(clausePositions);
        base.ProcessTokensForKeywords(tokens, keywords, keywordSet, clausePositions);

        // Oracle's SELECT always has a FROM, and paging comes after it.
        if (!clausePositions.TryGetValue(KeywordFrom, out var from)) return;

        var depth = 0;
        for (var k = 0; k < tokens.Count; k++)
        {
            depth += tokens[k].type switch
            {
                TokenType.LeftParenthesis => 1,
                TokenType.RightParenthesis => -1,
                _ => 0,
            };

            if (depth == 0 && tokens[k].position > from && PagingKeywordAt(tokens, k) is { } keyword)
            {
                clausePositions.TryAdd(keyword, tokens[k].position);
            }
        }
    }

    /// <summary>
    /// Appends the OFFSET and FETCH text to ORDER BY, creating ORDER BY when there's none, for
    /// <see cref="SqlTools.Statements.SqlServer.StatementParser.SplitPaging"/> to split into their own clauses.
    /// </summary>
    /// <param name="clauses">The extracted clauses to post-process.</param>
    /// <param name="sql">The original SQL statement.</param>
    /// <param name="clausePositions">Dictionary of keyword positions.</param>
    protected override void PostProcessClauses(SqlClauses clauses, string sql, Dictionary<string, int> clausePositions)
    {
        ArgumentNullException.ThrowIfNull(sql);
        ArgumentNullException.ThrowIfNull(clausePositions);
        foreach (var keyword in new[] { KeywordOffset, KeywordFetch })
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
    }

    // OFFSET or FETCH when the word at k starts Oracle's paging; otherwise null.
    private static string? PagingKeywordAt(List<(TokenType type, string value, int position)> tokens, int k)
    {
        if (IsWord(tokens, k, KeywordFetch))
        {
            return IsWord(tokens, k + 1, "FIRST", "NEXT") ? KeywordFetch : null;
        }

        if (IsWord(tokens, k, KeywordOffset))
        {
            // OFFSET 10 ROWS (the number is no token) or OFFSET :skip ROWS.
            return IsWord(tokens, k + 1, "ROW", "ROWS") || IsWord(tokens, k + 2, "ROW", "ROWS") ? KeywordOffset : null;
        }

        return null;
    }

    private static bool IsWord(List<(TokenType type, string value, int position)> tokens, int k, params string[] words)
        => k < tokens.Count
           && tokens[k].type == TokenType.String
           && words.Any(word => string.Equals(tokens[k].value, word, StringComparison.OrdinalIgnoreCase));

    #endregion

    #region Parameter Extraction

    /// <summary>
    /// Extracts Oracle bind parameters, <c>:name</c> and <c>:1</c>, and populates the parameter dictionary.
    /// Text in strings and quoted names is left out, so <c>'10:30'</c> holds none; a <c>:=</c> assignment isn't one.
    /// </summary>
    /// <param name="parameters">The parameter dictionary to populate.</param>
    /// <param name="sql">The SQL statement to extract parameters from.</param>
    public override void ExtractParameters(Dictionary<string, object> parameters, string sql)
    {
        if (parameters is null || string.IsNullOrEmpty(sql)) return;

        // Not preceded by : or a word character, so a::b and the like aren't parameters.
        ExtractParameters(parameters, sql, @"(?<![:\w]):(?:[a-zA-Z_][\w$#]*|\d+)");
    }

    #endregion
}
