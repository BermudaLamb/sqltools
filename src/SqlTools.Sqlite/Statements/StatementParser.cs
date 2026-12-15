using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Utilities;
using SqlServerStatementParser = SqlTools.Statements.SqlServer.StatementParser;
using TokenType = SqlTools.SqlBreakdown.Enums.SQL.TokenType;

namespace SqlTools.Statements.Sqlite;

/// <summary>
/// Provides SQLite-specific SQL parsing utilities (#180). Extends <see cref="SqlTools.Statements.SqlServer.StatementParser"/>
/// for names in double quotes, brackets or backticks, SQLite's parameters, and <c>LIMIT n OFFSET m</c> or
/// <c>LIMIT m, n</c> paging, which needs no ORDER BY.
/// </summary>
public class StatementParser : SqlServerStatementParser
{
    public const string KeywordLimit = "LIMIT";

    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant;

    // ?, ?1, :name, @name or $name.
    private static readonly Regex Parameter = new(
        @"\?\d*|(?<![\w:@$])[:@$][A-Za-z_]\w*", RegexOptions.None, RegexDefaults.MatchTimeout);

    // A string, quoted name or comment, kept as it is; or the white space between words or inside GROUP BY and ORDER BY.
    private static readonly Regex Spacing = new(
        @"(?<keep>'[^']*'|""[^""]*""|\[[^\]]*\]|`[^`]*`|--[^\n]*|/\*.*?\*/)|(?<=\b(?:GROUP|ORDER))\s+(?=BY\b)|[ \t]+",
        Options,
        RegexDefaults.MatchTimeout);

    // A negative limit means no limit.
    private static readonly Regex NoLimit = new(@"^-\s*\d+$", Options, RegexDefaults.MatchTimeout);

    /// <summary>
    /// Normalizes white space between words, leaving strings, quoted names and comments as they are.
    /// </summary>
    /// <param name="sql">The SQL statement to normalize.</param>
    /// <returns>The normalized SQL statement.</returns>
    public override string NormalizeSqlPreservingComments(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);
        return Spacing.Replace(sql, match => match.Groups["keep"].Success ? match.Value : " ").Trim();
    }

    /// <summary>
    /// Gets the keywords that start a clause, LIMIT included. OFFSET isn't one: it only comes in LIMIT's text.
    /// </summary>
    /// <returns>The keywords.</returns>
    protected override string[] GetKeywordsToFind() => [.. base.GetKeywordsToFind(), KeywordLimit];

    /// <summary>
    /// The clause before LIMIT stops where LIMIT starts.
    /// </summary>
    /// <returns>LIMIT.</returns>
    protected override string[] GetKeywordsAppendedToOrderBy() => [KeywordLimit];

    /// <summary>
    /// Tokenizes the SQL outside strings, quoted names and comments, and without parameters and qualified names,
    /// so a keyword in <c>`from`</c>, <c>:limit</c> or <c>t.offset</c> starts no clause. Positions are the SQL's own.
    /// </summary>
    /// <param name="sql">The SQL statement to tokenize.</param>
    /// <returns>List of tokens with type, value, and position.</returns>
    protected override List<(TokenType type, string value, int position)> TokenizeSql(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);
        return base.TokenizeSql(CodeOnly(sql))
            .FindAll(token => token.position == 0 || sql[token.position - 1] is not (':' or '@' or '$' or '.'));
    }

    /// <summary>
    /// Reads LIMIT into the FETCH and OFFSET clauses: <c>LIMIT n</c>, <c>LIMIT n OFFSET m</c>, and
    /// <c>LIMIT m, n</c>, whose first number is the offset. A negative limit is none.
    /// </summary>
    /// <param name="clauses">The extracted clauses to post-process.</param>
    /// <param name="sql">The original SQL statement.</param>
    /// <param name="clausePositions">Dictionary of keyword positions.</param>
    protected override void PostProcessClauses(SqlClauses clauses, string sql, Dictionary<string, int> clausePositions)
    {
        ArgumentNullException.ThrowIfNull(clauses);
        ArgumentNullException.ThrowIfNull(sql);
        ArgumentNullException.ThrowIfNull(clausePositions);
        if (!clausePositions.TryGetValue(KeywordLimit, out var start)) return;

        // Nothing comes after LIMIT in a SELECT.
        var text = ExtractSqlComments(sql[(start + KeywordLimit.Length)..], out var comments);
        var comment = comments.Count > 0 ? string.Join(' ', comments) : null;
        var (take, skip, _) = SplitLimit(text);
        if (!NoLimit.IsMatch(take))
        {
            clauses.FetchClause = new SqlClause { Clause = take, Comment = comment };
            comment = null;
        }

        if (skip is not null) clauses.OffsetClause = new SqlClause { Clause = skip, Comment = comment };
    }

    /// <summary>
    /// Extracts SQLite's parameters, as written: <c>?1</c>, <c>:name</c>, <c>@name</c> and <c>$name</c>. A bare
    /// <c>?</c> has no name, so it's listed by the number SQLite gives it: one more than the highest before it.
    /// Text in strings, quoted names and comments is left out.
    /// </summary>
    /// <param name="parameters">The parameter dictionary to populate.</param>
    /// <param name="sql">The SQL statement to extract parameters from.</param>
    public override void ExtractParameters(Dictionary<string, object> parameters, string sql)
    {
        if (parameters is null || string.IsNullOrEmpty(sql)) return;
        foreach (var (_, name) in ReadParameters(sql))
        {
            parameters.TryAdd(name, null!);
        }
    }

    /// <summary>
    /// <paramref name="sql"/> with the bare <c>?</c>s of <c>LIMIT ?, ?</c> numbered, as <c>LIMIT ?1, ?2</c>. It's
    /// written back with the offset last, so without their numbers the two values would change places.
    /// </summary>
    internal static string NumberSwappedLimit(string sql)
    {
        var tokens = SqliteText.Tokenize(sql);
        var limit = SqliteText.IndexOfWord(tokens, KeywordLimit, 0, sql.Length);
        if (limit < 0 || !SplitLimit(sql[tokens[limit].End..]).OffsetFirst) return sql;

        var numbered = new StringBuilder(sql);

        // From the last, so the positions before it stay right.
        foreach (var (match, name) in ReadParameters(sql).Where(read => read.Match.Index > tokens[limit].Start).Reverse())
        {
            numbered.Remove(match.Index, match.Length).Insert(match.Index, name);
        }

        return numbered.ToString();
    }

    // LIMIT's row count, and its offset if it has one. OffsetFirst for LIMIT m, n.
    private static (string Take, string? Skip, bool OffsetFirst) SplitLimit(string text)
    {
        var tokens = SqliteText.Tokenize(text);
        var offset = SqliteText.IndexOfWord(tokens, "OFFSET", 0, text.Length);
        if (offset >= 0)
        {
            return (text[..tokens[offset].Start].Trim(), text[tokens[offset].End..].Trim(), false);
        }

        var parts = TopLevelSql.Split(text, ',');
        if (parts.Count == 2) return (parts[1], parts[0], true);
        return (text.Trim(), null, false);
    }

    // Each parameter with its name: as written, or ?N for a bare ?. SQLite numbers a name too, where it's first used.
    private static List<(Match Match, string Name)> ReadParameters(string sql)
    {
        var read = new List<(Match Match, string Name)>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        var highest = 0;
        foreach (Match match in Parameter.Matches(CodeOnly(sql)))
        {
            var name = match.Value == "?" ? $"?{(highest + 1).ToString(CultureInfo.InvariantCulture)}" : match.Value;
            var isNew = names.Add(name);
            if (name[0] == '?' && int.TryParse(name.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            {
                highest = Math.Max(highest, number);
            }
            else if (isNew)
            {
                highest++;
            }

            read.Add((match, name));
        }

        return read;
    }

    // The SQL with its strings, quoted names and comments blanked out, so every position stays where it was.
    private static string CodeOnly(string sql)
    {
        var code = sql.ToCharArray();
        var i = 0;
        while (i < sql.Length)
        {
            var end = SqliteText.SkipQuotedOrComment(sql, i);
            Array.Fill(code, ' ', i, end - i);
            i = Math.Max(end, i + 1);
        }

        return new string(code);
    }
}
