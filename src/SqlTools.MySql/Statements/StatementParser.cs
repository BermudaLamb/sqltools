using System.Text;
using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Utilities;
using SqlClauses = SqlTools.SqlBreakdown.Classes.SqlClauses;
using SqlServerStatementParser = SqlTools.Statements.SqlServer.StatementParser;
using TokenType = SqlTools.SqlBreakdown.Enums.SQL.TokenType;

namespace SqlTools.Statements.MySql;

/// <summary>
/// Provides MySQL-specific SQL parsing utilities (#178), for MySQL 8.0 and later. Extends
/// <see cref="SqlTools.Statements.SqlServer.StatementParser"/> and reads MySQL's own text: backtick names,
/// strings in single or double quotes with backslash escapes, <c>#</c> and <c>-- </c> comments, <c>?</c> and
/// <c>@name</c> parameters, and <c>LIMIT</c> paging, which needs no ORDER BY.
/// </summary>
public class StatementParser : SqlServerStatementParser
{
    /// <summary>MySQL's LIMIT keyword.</summary>
    public const string KeywordLimit = "LIMIT";

    /// <summary>
    /// The row count MySQL documents for an offset with no limit: <c>LIMIT 18446744073709551615 OFFSET n</c>.
    /// </summary>
    public const string AllRows = "18446744073709551615";

    /// <summary>A positional parameter.</summary>
    internal const string Placeholder = "?";

    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant;

    // LIMIT offset, count: the offset comes first.
    private static readonly Regex LimitWithComma = new(@"^LIMIT\s+(?<offset>[^,]+?)\s*,\s*(?<count>.+?)\s*$", Options, RegexDefaults.MatchTimeout);

    // LIMIT count [OFFSET offset]
    private static readonly Regex LimitWithOffset = new(@"^LIMIT\s+(?<count>.+?)(?:\s+OFFSET\s+(?<offset>.+?))?\s*$", Options, RegexDefaults.MatchTimeout);

    // CREATE [DEFINER = user] PROCEDURE and the other stored programs.
    private static readonly Regex StoredProgram = new(
        @"^\s*CREATE\s+(?:DEFINER\s*=\s*\S+\s+)?(?:AGGREGATE\s+)?(?:PROCEDURE|FUNCTION|TRIGGER|EVENT)\b", Options, RegexDefaults.MatchTimeout);

    /// <summary>
    /// Takes off the statements before the SELECT, such as SET. A stored program isn't one of them: a SELECT in its
    /// body isn't the query, so <c>CREATE PROCEDURE p() BEGIN SELECT 1; END</c> is left whole (#214).
    /// </summary>
    /// <param name="sql">The SQL.</param>
    /// <param name="setupClauses">Where the setup statements go.</param>
    /// <returns>The SQL from its SELECT on.</returns>
    public override string ExtractSetupClauses(string sql, List<string> setupClauses)
        => StoredProgram.IsMatch(sql) ? sql : base.ExtractSetupClauses(sql, setupClauses);

    /// <summary>
    /// Removes MySQL's comments: <c>#</c>, <c>-- </c> and <c>/* */</c>. A <c>/*! ... */</c> version comment is
    /// code to MySQL, so it stays, as does anything in a string or backtick name.
    /// </summary>
    /// <param name="sql">The SQL statement containing comments.</param>
    /// <returns>The SQL statement with comments removed.</returns>
    public override string RemoveSqlComments(string sql) => StripComments(sql, null);

    /// <summary>
    /// Removes MySQL's comments as <see cref="RemoveSqlComments"/> does, and gives them in <paramref name="comments"/>.
    /// </summary>
    /// <param name="sql">The SQL text.</param>
    /// <param name="comments">The comments, in order.</param>
    /// <returns>The SQL text without its comments.</returns>
    public override string ExtractSqlComments(string sql, out List<string> comments)
    {
        comments = [];
        return StripComments(sql, comments);
    }

    /// <summary>
    /// Reads a SELECT's clauses. The statement may start with comments of any MySQL kind before WITH or SELECT.
    /// </summary>
    /// <param name="sql">The SELECT statement, or its main query after WITH.</param>
    /// <param name="clauses">The clauses, when it's read.</param>
    /// <param name="errorMessage">Why it isn't read.</param>
    /// <returns>True when the statement is read.</returns>
    public override bool TryParseSelectStatement(string sql, out SqlClauses? clauses, out string errorMessage)
    {
        ArgumentNullException.ThrowIfNull(sql);
        clauses = null;
        errorMessage = null!;
        if (MySqlText.FirstWord(sql) is not ("SELECT" or "WITH"))
        {
            errorMessage = "SQL statement must start with WITH or SELECT.";
            return false;
        }

        var positions = FindClausePositions(sql);
        if (!positions.ContainsKey(KeywordSelect))
        {
            errorMessage = "No SELECT clause found.";
            return false;
        }

        clauses = ExtractAllClauses(sql, positions);
        return true;
    }

    /// <summary>
    /// Extracts MySQL's parameters, <c>?</c> and <c>@name</c>. Text in strings, backtick names and comments is
    /// left out, and <c>@@name</c> is a system variable, not a parameter.
    /// </summary>
    /// <param name="parameters">The parameter dictionary to populate.</param>
    /// <param name="sql">The SQL statement to extract parameters from.</param>
    public override void ExtractParameters(Dictionary<string, object> parameters, string sql)
    {
        if (parameters is null || string.IsNullOrEmpty(sql)) return;

        foreach (var name in FindParameters(sql))
        {
            parameters.TryAdd(name, null!);
        }
    }

    /// <summary>The parameters of <paramref name="sql"/> as they come, each <c>?</c> as often as it's there.</summary>
    internal static List<string> FindParameters(string sql)
    {
        var names = new List<string>();
        var i = 0;
        while (i < sql.Length)
        {
            var skipped = MySqlText.Skip(sql, i);
            i = skipped > i ? skipped : ReadParameter(sql, i, names);
        }

        return names;
    }

    /// <summary>
    /// Reads MySQL's tokens for the clause keywords: words outside strings, backtick names and comments, and brackets.
    /// </summary>
    /// <param name="sql">The SQL statement to tokenize.</param>
    /// <returns>The words and brackets, with where they start.</returns>
    protected override List<(TokenType type, string value, int position)> TokenizeSql(string sql)
        => MySqlText.Tokenize(sql)
            .Where(token => token.Kind is MySqlTokenKind.Word or MySqlTokenKind.Open or MySqlTokenKind.Close)
            .Select(token => (type: TypeOf(token.Kind), value: token.Text, position: token.Start))
            .ToList();

    /// <summary>
    /// Finds LIMIT too. It's a reserved word in MySQL, so one outside brackets is always the paging.
    /// </summary>
    /// <returns>The keywords to find.</returns>
    protected override string[] GetKeywordsToFind() => [.. base.GetKeywordsToFind(), KeywordLimit];

    /// <summary>
    /// MySQL appends LIMIT, and the OFFSET in it, to ORDER BY, where the paging is split off into its own clauses.
    /// </summary>
    /// <returns>LIMIT.</returns>
    protected override string[] GetKeywordsAppendedToOrderBy() => [KeywordLimit];

    /// <summary>
    /// Appends the LIMIT to ORDER BY as <c>LIMIT count OFFSET offset</c>, for
    /// <see cref="SqlTools.Statements.SqlServer.StatementParser.SplitPaging"/> to split into the FETCH and OFFSET
    /// clauses. <c>LIMIT offset, count</c> is turned round, and a count of <see cref="AllRows"/> means no limit.
    /// </summary>
    /// <param name="clauses">The extracted clauses to post-process.</param>
    /// <param name="sql">The original SQL statement.</param>
    /// <param name="clausePositions">Dictionary of keyword positions.</param>
    protected override void PostProcessClauses(SqlClauses clauses, string sql, Dictionary<string, int> clausePositions)
    {
        ArgumentNullException.ThrowIfNull(sql);
        ArgumentNullException.ThrowIfNull(clausePositions);
        if (clausePositions.TryGetValue(KeywordLimit, out var limit))
        {
            AppendToOrderBy(clauses, StandardLimit(sql[limit..]));
        }
    }

    // LIMIT count [OFFSET offset], or the text as it is when it isn't a LIMIT MySQL reads.
    private static string StandardLimit(string text)
    {
        var paging = LimitWithComma.Match(text);
        if (!paging.Success) paging = LimitWithOffset.Match(text);
        if (!paging.Success) return text;

        var count = paging.Groups["count"].Value;
        var offset = paging.Groups["offset"];
        var limit = string.Equals(count, AllRows, StringComparison.Ordinal) ? "LIMIT ALL" : $"LIMIT {count}";
        return offset.Success ? $"{limit} OFFSET {offset.Value}" : limit;
    }

    // A ? or @name at i, added to names; where reading goes on.
    private static int ReadParameter(string sql, int i, List<string> names)
    {
        if (sql[i] == '?')
        {
            names.Add(Placeholder);
            return i + 1;
        }

        if (sql[i] != '@') return i + 1;

        var start = i;
        while (start < sql.Length && sql[start] == '@') start++;
        var end = MySqlText.WordEnd(sql, start);
        if (start == i + 1 && end > start) names.Add(sql[i..end]);
        return end;
    }

    /// <summary>Whether a <c>/*M! ... */</c> comment is code, as it is to MariaDB (#179).</summary>
    internal virtual bool ReadsMariaDbComments => false;

    // The text outside comments, adding each comment to comments when it's given.
    private string StripComments(string sql, List<string>? comments)
    {
        ArgumentNullException.ThrowIfNull(sql);
        var text = new StringBuilder();
        var i = 0;
        while (i < sql.Length)
        {
            var end = MySqlText.CommentEnd(sql, i, ReadsMariaDbComments);
            if (end > i)
            {
                comments?.Add(sql[i..end]);
            }
            else
            {
                // A string, name or version comment whole, or else one character.
                end = Math.Max(MySqlText.Skip(sql, i), i + 1);
                text.Append(sql, i, end - i);
            }

            i = end;
        }

        return text.ToString();
    }

    private static TokenType TypeOf(MySqlTokenKind kind) => kind switch
    {
        MySqlTokenKind.Open => TokenType.LeftParenthesis,
        MySqlTokenKind.Close => TokenType.RightParenthesis,
        _ => TokenType.String,
    };
}
