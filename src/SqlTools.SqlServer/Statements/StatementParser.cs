using System.Collections;
using System.Text;
using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.Statements.SqlServer;

/// <summary>
/// Provides shared SQL parsing utilities for normalizing and cleaning SQL statements.
/// </summary>
public class StatementParser
{
    #region Constants

    public const string KeywordWith = "WITH";
    public const string KeywordSelect = "SELECT";
    public const string KeywordFrom = "FROM";
    public const string KeywordWhere = "WHERE";
    public const string KeywordGroupBy = "GROUP BY";
    public const string KeywordHaving = "HAVING";
    public const string KeywordOrderBy = "ORDER BY";

    /// <summary>
    /// Where <see cref="FindClausePositions"/> keeps the start of the first UNION, INTERSECT or EXCEPT outside brackets,
    /// which ends the first query's clauses (#219).
    /// </summary>
    public const string KeywordSetOperation = "SET OPERATION";

    private static readonly char[] separator = new[] { '\r', '\n' };
    private static readonly char[] semicolonSeparator = new[] { ';' };

    // #210: quoted text, then comments, then whitespace. Text matched as quoted is left as it is.
    private const string QuotedText = @"'[^']*'|""[^""]*""|\[[^\]\r\n]*\]";
    private const string QuotedTextWithEscapes = @"'(?:[^'\\]|\\.)*'|""[^""]*""";
    private const string CommentOrSpace = @"|(?<comment>--[^\r\n]*|/\*.*?\*/)|(?<space>\s+)";

    private static readonly Regex NormalizePattern = new(
        $"(?<quoted>(?i:{SqlTextSpans.PrefixedStrings})|{QuotedText}){CommentOrSpace}", RegexOptions.Singleline, RegexDefaults.MatchTimeout);

    private static readonly Regex NormalizePatternWithEscapes = new(
        $"(?<quoted>(?i:{SqlTextSpans.PrefixedStrings})|{QuotedTextWithEscapes}){CommentOrSpace}", RegexOptions.Singleline, RegexDefaults.MatchTimeout);

    // A bracket, or the SELECT that can start the main query after its CTEs.
    private static readonly Regex BracketOrSelect = new(
        @"[()]|(?<![\w@$#.])SELECT\b", RegexOptions.IgnoreCase, RegexDefaults.MatchTimeout);

    private static readonly Regex LeadingSemicolons = new(@"^[\s;]+", RegexOptions.None, RegexDefaults.MatchTimeout);

    // #218: where a query starts: at a CTE's WITH, as in WITH a (x) AS (, or at the first SELECT.
    private static readonly Regex QueryStart = new(
        @"\bWITH\s+(?:RECURSIVE\s+)?(?:[\w$#@]+|""[^""]+""|\[[^\]]+\]|`[^`]+`)\s*(?:\([^()]*\)\s*)?AS\s*(?:(?:NOT\s+)?MATERIALIZED\s*)?\(|\bSELECT\b",
        RegexOptions.IgnoreCase, RegexDefaults.MatchTimeout);

    #endregion

    #region Normalization Methods

    /// <summary>
    /// Whether a backslash escapes the next character in a string, as in <c>'it\'s'</c>. False in T-SQL.
    /// </summary>
    protected virtual bool HasBackslashEscapes => false;

    /// <summary>
    /// What the dialect's strings and comments have beyond standard SQL.
    /// </summary>
    protected virtual SqlTextRules TextRules => HasBackslashEscapes ? SqlTextRules.BackslashEscapes : SqlTextRules.None;

    /// <summary>
    /// Normalizes SQL by removing comments and extra whitespace. Text in quotes is left as it is (#210).
    /// </summary>
    /// <param name="sql">The SQL statement to normalize.</param>
    /// <returns>The normalized SQL statement.</returns>
    public virtual string NormalizeSql(string sql)
    {
        // Remove SQL comments before processing
        sql = RemoveSqlComments(sql);
        // Replace multiple whitespace/newlines with single space
        sql = ReplaceOutsideQuotes(sql, _ => " ");
        return sql.Trim();
    }

    /// <summary>
    /// Normalizes SQL whitespace while preserving comments and line breaks. Text in quotes is left as it is (#210).
    /// </summary>
    /// <param name="sql">The SQL statement to normalize.</param>
    /// <returns>The normalized SQL statement with comments preserved.</returns>
    public virtual string NormalizeSqlPreservingComments(string sql)
    {
        // One space for a run of them, but line breaks are kept: they end -- comments.
        return ReplaceOutsideQuotes(sql, SpaceOrLineBreaks).Trim();
    }

    // Replaces each run of whitespace outside quotes, and inside comments.
    private string ReplaceOutsideQuotes(string sql, Func<string, string> replaceSpace)
    {
        var pattern = HasBackslashEscapes ? NormalizePatternWithEscapes : NormalizePattern;
        return pattern.Replace(sql, match =>
        {
            if (match.Groups["space"].Success)
            {
                return replaceSpace(match.Value);
            }

            return match.Groups["comment"].Success
                ? Regex.Replace(match.Value, @"\s+", space => replaceSpace(space.Value), RegexOptions.None, RegexDefaults.MatchTimeout).TrimEnd()
                : match.Value;
        });
    }

    private static string SpaceOrLineBreaks(string space)
    {
        var lineBreaks = SqlUtils.CountLineBreaks(space);
        return lineBreaks > 0 ? new string('\n', lineBreaks) : " ";
    }

    /// <summary>
    /// Removes single-line (--) and multi-line (/* */) SQL comments from the SQL statement.
    /// </summary>
    /// <param name="sql">The SQL statement containing comments.</param>
    /// <returns>The SQL statement with comments removed.</returns>
    public virtual string RemoveSqlComments(string sql) => StripComments(sql, null);

    /// <summary>
    /// Runs <see cref="ExtractSqlComments"/> on <paramref name="rawText"/> and assigns the
    /// cleaned text to <paramref name="target"/>'s <see cref="ISqlClause.Clause"/> (trimmed)
    /// and the merged comments to its <see cref="ISqlClause.Comment"/>. Helper for
    /// dialect-specific <c>QueryBreakdown</c> constructors that need to ingest
    /// comment-bearing SQL fragments.
    /// </summary>
    /// <param name="rawText">The SQL fragment to clean.</param>
    /// <param name="target">The clause to populate.</param>
    public void PopulateClauseWithComments(string rawText, ISqlClause target)
    {
        var clean = ExtractSqlComments(rawText, out var comments);
        target.Clause = clean.Trim();
        target.Comment = SqlUtils.JoinComments(comments);
    }

    public virtual string ExtractSqlComments(string sql, out List<string> comments)
    {
        comments = [];
        return StripComments(sql, comments);
    }

    /// <summary>
    /// The SQL outside its comments, adding each complete comment to <paramref name="comments"/> when it's given.
    /// Comment marks inside a string don't start a comment. A quote after a backslash ends a string or not by the
    /// dialect's <see cref="TextRules"/> (#271). An unclosed /* comment runs to the end and isn't added.
    /// </summary>
#pragma warning disable S127 // "for" loop stop conditions should be invariant
    private string StripComments(string sql, List<string>? comments)
    {
        var result = new StringBuilder();
        for (int i = 0; i < sql.Length; i++)
        {
            var end = CommentEnd(sql, i);
            if (end < 0) break;
            if (end > i)
            {
                comments?.Add(sql[i..end]);
                i = end - 1;
                continue;
            }

            var stringEnd = sql[i] is '\'' or '"' ? SqlTextSpans.EndOfQuoted(sql, i, TextRules) : SqlTextSpans.EndOfPrefixedString(sql, i);
            if (stringEnd > i)
            {
                result.Append(sql, i, stringEnd - i);
                i = stringEnd - 1;
                continue;
            }

            result.Append(sql[i]);
        }

        return result.ToString();
    }
#pragma warning restore S127

    // Where the comment starting at i ends: before the line break for --, after the */ for /*.
    // i when no comment starts there; -1 for a /* that's never closed.
    private static int CommentEnd(string sql, int i)
    {
        if (StartsWithAt(sql, i, '-', '-'))
        {
            var lineBreak = sql.IndexOfAny(separator, i + 2);
            return lineBreak < 0 ? sql.Length : lineBreak;
        }

        if (StartsWithAt(sql, i, '/', '*'))
        {
            var close = sql.IndexOf("*/", i + 2, StringComparison.Ordinal);
            return close < 0 ? -1 : close + 2;
        }

        return i;
    }

    private static bool StartsWithAt(string sql, int i, char first, char second) =>
        i + 1 < sql.Length && sql[i] == first && sql[i + 1] == second;

    #endregion

    #region Clause Extraction Methods

    /// <summary>
    /// Gets the setup keywords to look for before the main SELECT statement.
    /// </summary>
    /// <returns>Array of setup keywords.</returns>
    protected virtual string[] GetSetupKeywords()
    {
        return new[] { "CREATE", "DECLARE", "SET" };
    }

    /// <summary>
    /// Takes off the statements before the query, such as DECLARE, SET and CREATE TABLE. The query starts at its WITH
    /// when it has CTEs (#218), and otherwise at its SELECT. A semicolon before the first statement is left out, as in
    /// <c>;WITH a AS (...)</c>. A comment above the first statement stays with it, and one above the query with the
    /// query, where <see cref="TakeLeadingComments"/> finds it (#257).
    /// </summary>
    /// <param name="sql">The SQL.</param>
    /// <param name="setupClauses">Where the setup statements go, each with the semicolon that ended it.</param>
    /// <returns>The SQL from its query on.</returns>
    public virtual string ExtractSetupClauses(string sql, List<string> setupClauses)
    {
        ArgumentNullException.ThrowIfNull(sql);
        ArgumentNullException.ThrowIfNull(setupClauses);

        var comment = TakeFirstComments(ref sql);
        if (IsWholeStatement(sql))
        {
            return comment + sql;
        }

        var queryIndex = QueryStart.Match(sql).Index;
        var beforeQuery = sql[..queryIndex].Trim();
        if (!GetSetupKeywords().Any(keyword => beforeQuery.StartsWith(keyword, StringComparison.OrdinalIgnoreCase)))
        {
            return comment + sql;
        }

        // Simplified: a semicolon in a string ends a statement too. The last piece has no semicolon of its own when
        // it leads into the query, as CREATE VIEW v AS does.
        var pieces = beforeQuery.Split(semicolonSeparator);
        pieces[0] = comment + pieces[0];
        for (var i = 0; i < pieces.Length - 1; i++)
        {
            var statement = pieces[i].Trim();
            if (statement.Length > 0)
            {
                setupClauses.Add($"{statement};");
            }
        }

        var last = pieces[^1].Trim();
        if (TakeLeadingComments(last, out _).Length == 0)
        {
            return $"{last}\n{sql[queryIndex..]}".TrimStart();
        }

        setupClauses.Add(last);
        return sql[queryIndex..];
    }

    /// <summary>
    /// Takes off the comments at the start of the SQL, before any code (#257).
    /// </summary>
    /// <param name="sql">The SQL.</param>
    /// <param name="comment">The comments as they were, with their marks, or null when there are none.</param>
    /// <returns>The SQL from its first code on.</returns>
    public string TakeLeadingComments(string sql, out string? comment)
    {
        ArgumentNullException.ThrowIfNull(sql);
        var code = AfterSpace(sql, 0);
        var commentEnd = 0;
        while (code < sql.Length && EndOfComment(sql, code) is var end && end > code)
        {
            commentEnd = end;
            code = AfterSpace(sql, end);
        }

        comment = commentEnd == 0 ? null : sql[..commentEnd].Trim();
        return sql[code..];
    }

    /// <summary>
    /// Where the comment that starts at <paramref name="start"/> ends, or <paramref name="start"/> or less when there's
    /// none, or it isn't closed. Override it in a dialect with comments of its own.
    /// </summary>
    /// <param name="sql">The SQL.</param>
    /// <param name="start">Where to look.</param>
    /// <returns>The index after the comment.</returns>
    protected virtual int EndOfComment(string sql, int start) => CommentEnd(sql, start);

    /// <summary>
    /// Whether the SQL is one statement with a SELECT in its body, such as a stored program, so nothing before that
    /// SELECT is setup. Comments before it are left out.
    /// </summary>
    /// <param name="sql">The SQL.</param>
    /// <returns>True to leave the SQL whole.</returns>
    protected virtual bool IsWholeStatement(string sql) => false;

    // Takes the comments and stray semicolons off the start of the SQL. The comments end with a line break.
    private string TakeFirstComments(ref string sql)
    {
        sql = TakeLeadingComments(LeadingSemicolons.Replace(sql, string.Empty), out var comment);
        sql = LeadingSemicolons.Replace(sql, string.Empty);
        return comment is null ? string.Empty : $"{comment}\n";
    }

    private static int AfterSpace(string sql, int i)
    {
        while (i < sql.Length && char.IsWhiteSpace(sql[i])) i++;
        return i;
    }

    /// <summary>
    /// Gets the regex pattern for finish clauses (DROP statements, etc.).
    /// </summary>
    /// <returns>Regex pattern string.</returns>
    protected virtual string GetFinishClausePattern()
    {
        return @";\s*(DROP\s+TABLE|DROP\s+PROCEDURE)";
    }

    public virtual string ExtractFinishClauses(string sql, ArrayList finishClauses)
    {
        // Look for DROP TABLE or other cleanup statements after the main query
        var finishPattern = GetFinishClausePattern();
        var match = Regex.Match(
            sql, finishPattern, RegexOptions.IgnoreCase, RegexDefaults.MatchTimeout);

        if (match.Success)
        {
            var finishSql = sql.Substring(match.Index + 1).Trim();
            var statements = finishSql.Split(semicolonSeparator, StringSplitOptions.RemoveEmptyEntries);
            foreach (var stmt in statements)
            {
                var trimmed = stmt.Trim();
                if (!string.IsNullOrEmpty(trimmed))
                {
                    finishClauses.Add(trimmed);
                }
            }
            return sql.Substring(0, match.Index);
        }

        return sql;
    }

    public virtual bool TryParseWithClause(string sql, out string? withClause, out string mainQuery)
    {
        withClause = null;
        mainQuery = sql;

        // Check if SQL starts with WITH
        var withMatch = Regex.Match(
            sql, @"^\s*WITH\b", RegexOptions.IgnoreCase, RegexDefaults.MatchTimeout);

        if (!withMatch.Success)
        {
            return false;
        }

        // The main SELECT that follows the CTEs: the first outside brackets. Text in strings and comments is left out (#234).
        var depth = 0;
        var withStart = withMatch.Index + withMatch.Length;
        foreach (Match match in BracketOrSelect.Matches(SqlUtils.CodeOnly(sql, TextRules), withStart))
        {
            if (match.Value == "(")
            {
                depth++;
            }
            else if (match.Value == ")")
            {
                depth--;
            }
            else if (depth == 0)
            {
                withClause = sql[withStart..match.Index].Trim();
                mainQuery = sql[match.Index..].Trim();
                return true;
            }
        }

        return false;
    }

    #endregion

    #region SELECT Statement Parsing

    /// <summary>
    /// Gets the array of SQL keywords to search for in the statement.
    /// </summary>
    /// <returns>Array of keywords to find.</returns>
    protected virtual string[] GetKeywordsToFind()
        => [KeywordWith, KeywordSelect, KeywordFrom, KeywordWhere, KeywordGroupBy, KeywordHaving, KeywordOrderBy];

    /// <summary>
    /// Gets the words that combine the query with another (#219): UNION, INTERSECT and EXCEPT.
    /// </summary>
    /// <returns>The set operators.</returns>
    protected virtual string[] GetSetOperators() => ["UNION", "INTERSECT", "EXCEPT"];

    public virtual bool TryParseSelectStatement(string sql, out SqlClauses? clauses, out string errorMessage)
    {
        clauses = null;
        errorMessage = null!;

        try
        {
            // Check if it starts with WITH or SELECT (skip leading comments)
            var sqlTrimmed = sql.TrimStart();
            // Skip leading comments
            while (sqlTrimmed.StartsWith("--") || sqlTrimmed.StartsWith("/*"))
            {
                if (sqlTrimmed.StartsWith("--"))
                {
                    // Skip to end of line
                    var newlineIdx = sqlTrimmed.IndexOf('\n');
                    if (newlineIdx < 0)
                    {
                        break; // No newline found, can't continue
                    }

                    sqlTrimmed = sqlTrimmed.Substring(newlineIdx + 1).TrimStart();
                }
                else if (sqlTrimmed.StartsWith("/*"))
                {
                    // Skip to end of multiline comment
                    var endIdx = sqlTrimmed.IndexOf("*/");
                    if (endIdx < 0)
                    {
                        break; // No end found, can't continue
                    }

                    sqlTrimmed = sqlTrimmed.Substring(endIdx + 2).TrimStart();
                }
            }

            if (!Regex.IsMatch(sqlTrimmed, @"^\s*(WITH|SELECT)\b",
                RegexOptions.IgnoreCase, RegexDefaults.MatchTimeout))
            {
                errorMessage = "SQL statement must start with WITH or SELECT.";
                clauses = null;
                return false;
            }

            var clausePositions = FindClausePositions(sql);

            if (!clausePositions.ContainsKey(KeywordSelect))
            {
                errorMessage = "No SELECT clause found.";
                clauses = null;
                return false;
            }

            clauses = ExtractAllClauses(sql, clausePositions);
            return true;
        }
        catch (Exception ex)
        {
            errorMessage = $"Error parsing SELECT statement: {ex.Message}";
            clauses = null;
            return false;
        }
    }

    public virtual Dictionary<string, int> FindClausePositions(string sql)
    {
        var clausePositions = new Dictionary<string, int>();
        var keywords = GetKeywordsToFind();
        var keywordSet = new HashSet<string>(keywords, StringComparer.OrdinalIgnoreCase);

        // Tokenize the SQL using dialect-specific rules
        var tokens = TokenizeSql(sql);

        // Now find keywords at appropriate depth levels
        ProcessTokensForKeywords(tokens, keywords, keywordSet, clausePositions);

        return clausePositions;
    }
#pragma warning restore S127

    /// <summary>
    /// Tokenizes SQL statement into a list of tokens for keyword extraction.
    /// SQL Server-specific: Treats both single and double quotes as string literals.
    /// Handles comments during tokenization.
    /// </summary>
    /// <param name="sql">The SQL statement to tokenize.</param>
    /// <returns>List of tokens with type, value, and position.</returns>
    protected virtual List<(TokenType type, string value, int position)> TokenizeSql(string sql)
    {
        var tokens = new List<(TokenType type, string value, int position)>();
        var handleComments = ShouldHandleComments();
        var i = 0;
        while (i < sql.Length)
        {
            var afterComment = handleComments ? SkipComment(sql, i) : i;
            if (afterComment > i)
            {
                i = afterComment;
                continue;
            }

            if (char.IsWhiteSpace(sql[i]))
            {
                i++;
                continue;
            }

            var (token, next) = ReadToken(sql, i);
            if (token is { } read) tokens.Add(read);
            i = next;
        }

        return tokens;
    }

    // Past the comment starting at i, its line break included for --; i when no comment starts there.
    private static int SkipComment(string sql, int i)
    {
        var end = CommentEnd(sql, i);
        if (end < 0) return sql.Length;
        if (end > i && end < sql.Length && sql[i] == '-') return end + 1;
        return end;
    }

    // The token at i, or none for operators, commas and other characters; and where the next starts.
    private ((TokenType type, string value, int position)? token, int next) ReadToken(string sql, int i)
    {
        var stringEnd = SqlTextSpans.EndOfPrefixedString(sql, i);
        if (stringEnd > i)
        {
            return ((TokenType.String, sql[i..stringEnd], i), stringEnd);
        }

        var c = sql[i];
        switch (c)
        {
            case '(':
                return ((TokenType.LeftParenthesis, "(", i), i + 1);
            case ')':
                return ((TokenType.RightParenthesis, ")", i), i + 1);
            case '"':
                // Dialect-specific: a string literal or an identifier.
                var (quoted, afterQuote) = HandleDoubleQuote(sql, i);
                return (quoted, afterQuote);
            case '[':
                return ReadEnclosed(sql, i, ']', TokenType.ColumnIdentifier);
            case '\'':
                return ReadString(sql, i);
        }

        if (!IsWordStartCharacter(c))
        {
            return (null, i + 1);
        }

        var end = i;
        while (end < sql.Length && (char.IsLetterOrDigit(sql[end]) || sql[end] == '_')) end++;
        return ((TokenType.String, sql[i..end], i), end);
    }

    // A string literal from the opening quote at position, quotes included, read by the dialect's TextRules (#271).
    private ((TokenType type, string value, int position) token, int newPosition) ReadString(string sql, int position)
    {
        var end = SqlTextSpans.EndOfQuoted(sql, position, TextRules);
        return ((TokenType.String, sql[position..end], position), end);
    }

    // The text inside an opening character at position and its closing one, without them.
    private static ((TokenType type, string value, int position) token, int newPosition) ReadEnclosed(string sql, int position, char closing, TokenType type)
    {
        var close = sql.IndexOf(closing, position + 1);
        return close < 0
            ? ((type, sql[(position + 1)..], position), sql.Length)
            : ((type, sql[(position + 1)..close], position), close + 1);
    }

    /// <summary>
    /// Determines whether comments should be handled during tokenization.
    /// SQL Server: true (handles -- and /* */ comments).
    /// </summary>
    /// <returns>True if comments should be handled during tokenization.</returns>
    protected virtual bool ShouldHandleComments() => true;

    /// <summary>
    /// Determines whether a character can start a word (keyword or identifier).
    /// SQL Server: Only letters can start words.
    /// </summary>
    /// <param name="c">The character to check.</param>
    /// <returns>True if the character can start a word.</returns>
    protected virtual bool IsWordStartCharacter(char c) => char.IsLetter(c);

    /// <summary>
    /// Handles double-quote character during tokenization.
    /// SQL Server: Treats double-quote as string literal (same as single quote).
    /// </summary>
    /// <param name="sql">The SQL statement being tokenized.</param>
    /// <param name="position">Current position in the SQL string.</param>
    /// <returns>Token and new position after the token.</returns>
    protected virtual ((TokenType type, string value, int position) token, int newPosition) HandleDoubleQuote(string sql, int position)
    {
        // SQL Server: double-quote is a string literal (same as single quote)
        char quote = '"';
        int start = position;
        var str = new StringBuilder();
        str.Append(quote);
        position++;
        while (position < sql.Length && sql[position] != quote)
        {
            str.Append(sql[position]);
            position++;
        }
        if (position < sql.Length)
        {
            str.Append(sql[position]); // Include closing quote
            position++;
        }
        return ((TokenType.String, str.ToString(), start), position);
    }

    /// <summary>
    /// Helper used by dialects (PostgreSQL, Snowflake) where double-quoted text is an
    /// identifier rather than a string literal. Reads from the opening quote at
    /// <paramref name="position"/> and returns the inner text as a
    /// <see cref="TokenType.ColumnIdentifier"/> token.
    /// </summary>
    /// <param name="sql">The SQL statement being tokenized.</param>
    /// <param name="position">The current position in the SQL string (must point at the opening <c>"</c>).</param>
    /// <returns>The identifier token and the new position past the closing <c>"</c>.</returns>
    protected static ((TokenType type, string value, int position) token, int newPosition) HandleDoubleQuoteAsIdentifier(string sql, int position)
    {
        int start = position;
        position++; // Skip opening quote
        var identifier = new StringBuilder();
        while (position < sql.Length && sql[position] != '"')
        {
            identifier.Append(sql[position]);
            position++;
        }
        if (position < sql.Length)
        {
            position++; // Skip closing quote
        }
        return ((TokenType.ColumnIdentifier, identifier.ToString(), start), position);
    }

    /// <summary>
    /// Processes a list of tokens to find SQL keywords at the top level (outside parentheses). After the first UNION,
    /// INTERSECT or EXCEPT, kept as <see cref="KeywordSetOperation"/>, the clauses are the other queries', so only
    /// ORDER BY and the paging are found there: they're the whole query's (#219).
    /// </summary>
    /// <param name="tokens">The list of parsed tokens.</param>
    /// <param name="keywords">Array of keywords to search for.</param>
    /// <param name="keywordSet">HashSet for efficient keyword lookup.</param>
    /// <param name="clausePositions">Dictionary to populate with found keyword positions.</param>
    protected virtual void ProcessTokensForKeywords(
        List<(TokenType type, string value, int position)> tokens,
        string[] keywords,
        HashSet<string> keywordSet,
        Dictionary<string, int> clausePositions)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        ArgumentNullException.ThrowIfNull(clausePositions);
        var setOperators = new HashSet<string>(GetSetOperators(), StringComparer.OrdinalIgnoreCase);

        // The keywords of the queries after the first set operator, of which only some are kept.
        var afterSetOperation = new Dictionary<string, int>();
        var found = clausePositions;
        int parenthesisDepth = 0;
        bool skipNextToken = false;

        for (int tokenIndex = 0; tokenIndex < tokens.Count; tokenIndex++)
        {
            // Handle skipping of consumed tokens (e.g., "BY" after "GROUP" or "ORDER")
            if (skipNextToken)
            {
                skipNextToken = false;
                continue;
            }

            var (type, value, position) = tokens[tokenIndex];

            if (type == TokenType.LeftParenthesis)
            {
                parenthesisDepth++;
                continue;
            }

            if (type == TokenType.RightParenthesis)
            {
                parenthesisDepth--;
                continue;
            }

            // Only process keywords at top level (outside parentheses)
            if (parenthesisDepth != 0 || type != TokenType.String) continue;

            if (!clausePositions.ContainsKey(KeywordSetOperation) && setOperators.Contains(value))
            {
                clausePositions[KeywordSetOperation] = position;
                found = afterSetOperation;
                continue;
            }

            skipNextToken = TryRecordKeywordAtToken(tokens, tokenIndex, value, position, keywords, keywordSet, found);
        }

        foreach (var keyword in GetKeywordsAppendedToOrderBy().Append(KeywordOrderBy))
        {
            if (afterSetOperation.TryGetValue(keyword, out var position)) clausePositions.TryAdd(keyword, position);
        }
    }

    /// <summary>
    /// Records the keyword at the given token (single-word or multi-word) into <paramref name="clausePositions"/>.
    /// </summary>
    /// <returns>True if a multi-word keyword (GROUP BY / ORDER BY) was matched and the following token should be skipped.</returns>
    private static bool TryRecordKeywordAtToken(
        List<(TokenType type, string value, int position)> tokens,
        int tokenIndex,
        string value,
        int position,
        string[] keywords,
        HashSet<string> keywordSet,
        Dictionary<string, int> clausePositions)
    {
        // Check for multi-word keywords (GROUP BY, ORDER BY); they consume the following BY token.
        if (TryRecordMultiWordKeyword(tokens, tokenIndex, "GROUP", KeywordGroupBy, clausePositions) ||
            TryRecordMultiWordKeyword(tokens, tokenIndex, "ORDER", KeywordOrderBy, clausePositions))
        {
            return true;
        }

        if (keywordSet.Contains(value))
        {
            var matchedKeyword = keywords.FirstOrDefault(k =>
                string.Equals(k, value, StringComparison.OrdinalIgnoreCase));
            if (matchedKeyword != null && !clausePositions.ContainsKey(matchedKeyword))
            {
                clausePositions[matchedKeyword] = position;
            }
        }

        return false;
    }

    /// <summary>
    /// Records a two-word keyword (e.g., "GROUP BY") when the token at <paramref name="tokenIndex"/> matches
    /// <paramref name="firstWord"/> and is immediately followed by "BY".
    /// </summary>
    /// <returns>True if the multi-word keyword pattern matched.</returns>
    private static bool TryRecordMultiWordKeyword(
        List<(TokenType type, string value, int position)> tokens,
        int tokenIndex,
        string firstWord,
        string canonicalKeyword,
        Dictionary<string, int> clausePositions)
    {
        var (_, value, position) = tokens[tokenIndex];

        if (!string.Equals(value, firstWord, StringComparison.OrdinalIgnoreCase) ||
            tokenIndex + 1 >= tokens.Count ||
            tokens[tokenIndex + 1].type != TokenType.String ||
            !string.Equals(tokens[tokenIndex + 1].value, "BY", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!clausePositions.ContainsKey(canonicalKeyword))
        {
            clausePositions[canonicalKeyword] = position;
        }

        return true;
    }

    public virtual SqlClauses ExtractAllClauses(string sql, Dictionary<string, int> clausePositions)
    {
        // #74: a clause stops at a keyword the dialect appends to ORDER BY (LIMIT, OFFSET), so it isn't there twice.
        // #219: and the first query's stop at a UNION, INTERSECT or EXCEPT.
        string[] stops = [.. GetKeywordsAppendedToOrderBy(), KeywordSetOperation];
        int End(string keyword, int end)
        {
            var start = clausePositions[keyword];
            return clausePositions
                .Where(position => position.Value > start && stops.Contains(position.Key, StringComparer.OrdinalIgnoreCase))
                .Select(position => position.Value)
                .Append(end)
                .Min();
        }

        // The other queries run to the ORDER BY after them, which is the whole query's.
        SqlClause? SetOperation()
        {
            if (!clausePositions.TryGetValue(KeywordSetOperation, out var start)) return null;

            var orderBy = clausePositions.TryGetValue(KeywordOrderBy, out var order) && order > start ? order : sql.Length;
            return ExtractClauseWithComments(sql, clausePositions, KeywordSetOperation, 0, End(KeywordSetOperation, orderBy));
        }

        var clauses = new SqlClauses
        {
            SelectClause = ExtractExpressionClauseWithComments(sql, clausePositions, KeywordSelect, KeywordSelect.Length,
                    End(KeywordSelect, GetNextClausePosition(clausePositions, sql.Length, KeywordFrom)), splitOnComma: true),
            FromClause = clausePositions.ContainsKey(KeywordFrom) ?
                ExtractClauseWithComments(sql, clausePositions, KeywordFrom, KeywordFrom.Length,
                        End(KeywordFrom, GetNextClausePosition(clausePositions, sql.Length, KeywordWhere, KeywordGroupBy, KeywordOrderBy))) : null,
            WhereClause = clausePositions.ContainsKey(KeywordWhere) ?
                ExtractExpressionClauseWithComments(sql, clausePositions, KeywordWhere, KeywordWhere.Length,
                        End(KeywordWhere, GetNextClausePosition(clausePositions, sql.Length, KeywordGroupBy, KeywordOrderBy)), splitOnComma: false) : null,
            GroupByClause = clausePositions.ContainsKey(KeywordGroupBy) ?
                ExtractExpressionClauseWithComments(sql, clausePositions, KeywordGroupBy, KeywordGroupBy.Length,
                        End(KeywordGroupBy, GetNextClausePosition(clausePositions, sql.Length, KeywordHaving, KeywordOrderBy)), splitOnComma: true) : null,
            HavingClause = clausePositions.ContainsKey(KeywordHaving) ?
                ExtractExpressionClauseWithComments(sql, clausePositions, KeywordHaving, KeywordHaving.Length,
                        End(KeywordHaving, GetNextClausePosition(clausePositions, sql.Length, KeywordOrderBy)), splitOnComma: false) : null,
            OrderByClause = clausePositions.ContainsKey(KeywordOrderBy) ?
                ToOrderBy(ExtractExpressionClauseWithComments(sql, clausePositions, KeywordOrderBy, KeywordOrderBy.Length,
                        End(KeywordOrderBy, sql.Length), splitOnComma: true)) : null,
            SetOperationClause = SetOperation()
        };

        // Allow derived classes to post-process clauses for dialect-specific pagination (LIMIT, OFFSET, TOP, etc.)
        PostProcessClauses(clauses, sql, clausePositions);
        SplitPaging(clauses);

        return clauses;
    }

    private static OrderByClause ToOrderBy(SqlExpressionClause clause) => new() { Clause = clause.Clause, Comment = clause.Comment };

    /// <summary>
    /// Moves OFFSET, FETCH and LIMIT from the end of ORDER BY into their own clauses, keeping only their row
    /// counts (#190, #191). ORDER BY's comment goes with them when there's no ordering left.
    /// </summary>
    /// <param name="clauses">The extracted clauses.</param>
    protected void SplitPaging(SqlClauses clauses)
    {
        ArgumentNullException.ThrowIfNull(clauses);

        // #220: the dialect has read its paging itself, so a word such as offset in ORDER BY is a column.
        if (clauses.OffsetClause is not null || clauses.FetchClause is not null) return;

        var orderBy = clauses.OrderByClause;
        if (orderBy is null || string.IsNullOrEmpty(orderBy.Clause)
            || !PagingText.TrySplit(orderBy.Clause, GetKeywordsAppendedToOrderBy().Length > 0, out var order, out var offset, out var fetch))
        {
            return;
        }

        var comment = order.Length == 0 ? orderBy.Comment : null;
        orderBy.Clause = order;
        if (comment is not null) orderBy.Comment = null;
        if (offset is not null)
        {
            clauses.OffsetClause = new RowCountClause { Clause = offset, Comment = comment };
            comment = null;
        }

        if (fetch is not null)
        {
            clauses.FetchClause = new RowCountClause { Clause = fetch, Comment = comment };
        }
    }

    /// <summary>
    /// Post-processes extracted clauses to handle dialect-specific pagination syntax (LIMIT, OFFSET, TOP, etc.).
    /// Base implementation does nothing - override in derived classes for dialect-specific behavior.
    /// </summary>
    /// <param name="clauses">The extracted clauses to post-process.</param>
    /// <param name="sql">The original SQL statement.</param>
    /// <param name="clausePositions">Dictionary of keyword positions.</param>
    protected virtual void PostProcessClauses(SqlClauses clauses, string sql, Dictionary<string, int> clausePositions)
    {
        // Base implementation: no post-processing needed for standard SQL Server
    }

    /// <summary>
    /// The keywords that <see cref="PostProcessClauses"/> appends to ORDER BY, such as LIMIT. The other clauses stop
    /// where one starts, so its text isn't kept twice. None for SQL Server.
    /// </summary>
    /// <returns>The keywords.</returns>
    protected virtual string[] GetKeywordsAppendedToOrderBy() => [];

    /// <summary>
    /// Appends a dialect's clause, such as <c>LIMIT 10</c>, to ORDER BY, creating ORDER BY if there's none.
    /// Comments in it join ORDER BY's comment, as they would if the text were part of ORDER BY.
    /// </summary>
    /// <param name="clauses">The extracted clauses.</param>
    /// <param name="text">The clause's text, keyword included.</param>
    protected void AppendToOrderBy(SqlClauses clauses, string text)
    {
        ArgumentNullException.ThrowIfNull(clauses);
        var clause = ExtractSqlComments(text, out var comments).Trim();
        if (clause.Length == 0) return;

        clauses.OrderByClause ??= new OrderByClause();
        var orderBy = clauses.OrderByClause;
        orderBy.Clause = string.IsNullOrEmpty(orderBy.Clause) ? clause : $"{orderBy.Clause} {clause}";
        if (comments.Count > 0)
        {
            var comment = SqlUtils.JoinComments(comments);
            orderBy.Comment = SqlUtils.JoinComments([orderBy.Comment, comment]);
        }
    }

    public virtual SqlClause ExtractClauseWithComments(string sql, Dictionary<string, int> positions, string keyword, int keywordLength, int endPosition)
    {
        var startPosition = positions[keyword] + keywordLength;
        var clauseText = sql.Substring(startPosition, endPosition - startPosition);

        // Extract comments from this clause
        var clauseWithoutComments = ExtractSqlComments(clauseText, out var comments);

        return new SqlClause
        {
            Clause = clauseWithoutComments.Trim(),
            Comment = SqlUtils.JoinComments(comments)
        };
    }

    /// <summary>
    /// Extracts a SQL expression clause (SELECT, WHERE, HAVING) with comments.
    /// </summary>
    public virtual SqlExpressionClause ExtractExpressionClauseWithComments(string sql, Dictionary<string, int> positions, string keyword, int keywordLength, int endPosition, bool splitOnComma)
    {
        var startPosition = positions[keyword] + keywordLength;
        var clauseText = sql.Substring(startPosition, endPosition - startPosition);

        // Extract comments from this clause
        var clauseWithoutComments = ExtractSqlComments(clauseText, out var comments);

        return new SqlExpressionClause(splitOnComma)
        {
            Clause = clauseWithoutComments.Trim(),
            Comment = SqlUtils.JoinComments(comments)
        };
    }

    public virtual string ExtractClause(string sql, Dictionary<string, int> positions, string keyword, int keywordLength, int endPosition)
    {
        var startPosition = positions[keyword] + keywordLength;
        return sql.Substring(startPosition, endPosition - startPosition).Trim();
    }

    public virtual int GetNextClausePosition(Dictionary<string, int> clausePositions, int defaultEnd, params string[] keywords)
    {
        return keywords.Where(clausePositions.ContainsKey)
            .Select(keyword => clausePositions[keyword])
            .DefaultIfEmpty(defaultEnd)
            .First();
    }

    #endregion

    #region Parameter Extraction

    public virtual void ExtractParameters(Dictionary<string, object> parameters, string sql)
    {
        // Not preceded by @ or a word character, so @@ROWCOUNT and the like aren't parameters.
        ExtractParameters(parameters, sql, @"(?<![@\w])@([a-zA-Z_][a-zA-Z0-9_]*)");
    }

    /// <summary>
    /// Extracts parameters from SQL using the specified pattern. Text in strings, quoted names and comments is left out (#240).
    /// </summary>
    /// <param name="parameters">The parameter dictionary to populate.</param>
    /// <param name="sql">The SQL statement to extract parameters from.</param>
    /// <param name="paramPattern">The regex pattern to match parameter names.</param>
    protected virtual void ExtractParameters(Dictionary<string, object> parameters, string sql, string paramPattern)
    {
        var code = SqlUtils.CodeOnly(sql, TextRules);
        var matches = Regex.Matches(code, paramPattern, RegexOptions.None, RegexDefaults.MatchTimeout);

        var paramNames = matches.Cast<Match>()
            .Select(match => match.Value)
            .Distinct();

        foreach (var paramName in paramNames)
        {
            // Initialize parameter with null value
            // User can set actual values later using SetParameterValue
            parameters[paramName] = null!;
        }
    }

    #endregion

    #region Helper Methods

    public virtual bool IsTopLevelKeyword(string sql, int position)
    {
        ArgumentNullException.ThrowIfNull(sql);

        // Not in a subquery, a string, a quoted name or a comment.
        var code = SqlUtils.CodeOnly(sql, TextRules);
        return code[position] == sql[position]
            && code.Take(position).Count(c => c == '(') == code.Take(position).Count(c => c == ')');
    }

    #endregion
}
